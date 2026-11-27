using Azure;
using Azure.AI.OpenAI;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;
using OpenAI;
using OpenAI.Chat;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using DocAskAPI.Interfaces;
namespace DocAskAPI.Services
{
    public class DocumentService : IDocumentService
    {
        private readonly OpenAIClient _openAIClient;
        private readonly IConfiguration _config;
        private readonly SearchClient _searchClient;
        private readonly SearchIndexClient _searchIndexClient;
        private const ulong VectorSize = 1536;   // text-embedding-ada-002
        private const int ChunkChars = 1000;     
        private const int OverlapChars = 200;    // repeated text so sentences aren't cut in half
        private static string EscapeODataString(string value) => value.Replace("'", "''");

        public DocumentService(AzureOpenAIClient azureClient, IConfiguration config)
        {
            _openAIClient = azureClient;
            _config = config;

            // Initialize the SearchIndexClient and SearchClient
            string searchServiceEndpoint = _config["AzureSearch:Endpoint"];
            string searchServiceApiKey = _config["AzureSearch:ApiKey"];
            // Use the same index that EnsureCollectionAsync creates and maintains.
            // Using the legacy IndexName here sends documents to an index whose
            // schema does not contain documentId.
            string indexName = _config["AzureSearch:IndexName_Upload"];


            Uri serviceEndpoint = new Uri(searchServiceEndpoint);
            AzureKeyCredential credential = new AzureKeyCredential(searchServiceApiKey);
            _searchIndexClient = new SearchIndexClient(serviceEndpoint, credential);
            _searchClient = new SearchClient(serviceEndpoint, indexName, credential);
        }
        
        // Extract text from PDF pages
        // The text is extracted in reading order, with each page's text kept together.
        // The page number is preserved for citations later.
        // UglyToad.PdfPig is used for text extraction because it is more accurate than iText7.
        // 
        public static (List<PageText> Pages, int TotalPages) ExtractPages(Stream pdfStream)
        {
            var pages = new List<PageText>();
            using var pdf = PdfDocument.Open(pdfStream);

            foreach (var page in pdf.GetPages())
            {
                // ContentOrderTextExtractor keeps words and lines in reading order
                var text = ContentOrderTextExtractor.GetText(page);
                if (!string.IsNullOrWhiteSpace(text))
                    pages.Add(new PageText(page.Number, text));
            }
            return (pages, pdf.NumberOfPages);
        }
        
        // Chunk each page into smaller passages
        // Each chunk is ~1000 characters, with 200 characters of overlap between chunks.
        // This overlap helps avoid cutting sentences in half and improves retrieval quality.
        // The chunking algorithm prefers to end a chunk at the end of a sentence, otherwise at a space.
        // The chunking is done in memory, so it can handle large PDFs without writing to disk.
        // The chunks are later embedded and stored in Azure AI Search for retrieval.
        // The PageText class preserves the page number for citations later.
        // The ChunkPages method is static so it can be unit tested independently.
        // The chunking algorithm is designed to be simple and fast, while still producing high-quality chunks.

        public static List<PageText> ChunkPages(List<PageText> pages)
        {
            var chunks = new List<PageText>();

            foreach (var page in pages)
            {
                var text = Regex.Replace(page.Text, @"\s+", " ").Trim();
                int start = 0;

                while (start < text.Length)
                {
                    int length = Math.Min(ChunkChars, text.Length - start);

                    // Prefer to end on a sentence, otherwise on a space
                    if (start + length < text.Length)
                    {
                        int cut = text.LastIndexOfAny(['.', '!', '?'], start + length - 1, length);
                        if (cut <= start + ChunkChars / 2)
                            cut = text.LastIndexOf(' ', start + length - 1, length);
                        if (cut > start)
                            length = cut - start + 1;
                    }

                    chunks.Add(new PageText(page.Page, text.Substring(start, length).Trim()));

                    if (start + length >= text.Length) break;
                    start += Math.Max(1, length - OverlapChars);
                }
            }
            return chunks;
        }
        
        // Ingest PDF, extract text, chunk, embed, and store in Azure AI Search
        // The IngestPdfAsync method is the main entry point for uploading a PDF.
        // It extracts the text, chunks it, generates embeddings, and stores the chunks in Azure AI Search.
        // The documentId is generated as a GUID and used to group the chunks together.
        // The fileName is stored for display in search results.
        // The totalPages and chunkCount are stored for display in the document info.
        // The method returns a DocumentInfo object with the documentId, fileName, totalPages, chunkCount, and upload time.
        // The method throws an exception if the PDF has no text or if the chunking fails.
        // The method ensures the Azure AI Search index exists, creating it if necessary.
        public async Task<DocumentInfo> IngestPdfAsync(string fileName, Stream pdfStream, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            ArgumentNullException.ThrowIfNull(pdfStream);

            if (pdfStream.CanSeek)
                pdfStream.Position = 0;

            var (pages, totalPages) = ExtractPages(pdfStream);
            if (pages.Count == 0)
                throw new InvalidOperationException(
                    "No text found in this PDF. Scanned (image-only) PDFs need OCR first.");

            var chunks = ChunkPages(pages);
            if (chunks.Count == 0)
                throw new InvalidOperationException("The PDF did not contain any indexable text.");

            await EnsureCollectionAsync();

            var documentId = Guid.NewGuid().ToString("N")[..8];
            var embClient = _openAIClient.GetEmbeddingClient(_config["AzureOpenAI:EmbeddingDeployment"]!);

            var searchDocuments = new List<SearchDocument>(chunks.Count);
            for (var index = 0; index < chunks.Count; index++)
            {
                ct.ThrowIfCancellationRequested();

                var chunk = chunks[index];
                var embedding = await embClient.GenerateEmbeddingAsync(
                    chunk.Text,
                    cancellationToken: ct);

                searchDocuments.Add(new SearchDocument
                {
                    ["id"] = $"{documentId}-chunk-{index}",
                    ["documentId"] = documentId,
                    ["fileName"] = fileName,
                    ["page"] = chunk.Page,
                    ["content"] = chunk.Text,
                    ["contentVector"] = embedding.Value.ToFloats().ToArray()
                });
            }

            await _searchClient.UploadDocumentsAsync(searchDocuments, cancellationToken: ct);

            var info = new DocumentInfo(documentId, fileName, totalPages, chunks.Count, DateTime.UtcNow);
            return info;
        }

        // Ensure the Azure AI Search index exists, creating it if necessary
        // The index schema includes a vector field for embeddings, a filterable documentId, and a filterable fileName.
        // The index is created with a vector search profile using the HNSW algorithm.
        // The EnsureCollectionAsync method is called before ingesting a PDF to ensure the index is ready.
        // The method throws an exception if the index name is not configured in appsettings.json.
        private async Task EnsureCollectionAsync()
        {
            var indexName = _config["AzureSearch:IndexName_Upload"];
            if (string.IsNullOrWhiteSpace(indexName))
                throw new InvalidOperationException("AzureSearch:IndexName is not configured.");

            var fields = new SearchField[]
            {
                new SimpleField("id", SearchFieldDataType.String)
                {
                    IsKey = true
                },
                new SimpleField("documentId", SearchFieldDataType.String)
                {
                    IsFilterable = true
                },
                new SearchableField("fileName")
                {
                    IsFilterable = true
                },
                new SimpleField("page", SearchFieldDataType.Int32)
                {
                    IsFilterable = true
                },
                new SearchableField("content"),
                new VectorSearchField(
                    "contentVector",
                    (int)VectorSize,
                    "document-vector-profile")
            };

            var vectorSearch = new VectorSearch();
            vectorSearch.Algorithms.Add(
                new HnswAlgorithmConfiguration("document-hnsw-config"));
            vectorSearch.Profiles.Add(
                new VectorSearchProfile(
                    "document-vector-profile",
                    "document-hnsw-config"));

            var index = new SearchIndex(indexName, fields)
            {
                VectorSearch = vectorSearch
            };

            await _searchIndexClient.CreateOrUpdateIndexAsync(index);
        }

        // Search for relevant chunks in a single PDF
        // The SearchAsync method is called by the DocumentController to find relevant chunks for a question.
        // It generates an embedding for the question, performs a vector search against Azure AI Search, and returns the top matching chunks.
        // The method filters the search by documentId to only return chunks from the specified PDF.
        // The method returns a list of SourceChunk objects, which include the page number, text, and relevance score.
        // The method throws an exception if the documentId or question is null or whitespace.
        // The method clamps the top parameter to a maximum of 50 results.
        public async Task<List<SourceChunk>> SearchAsync(string documentId, string question, int top = 5, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
            ArgumentException.ThrowIfNullOrWhiteSpace(question);

            top = Math.Clamp(top, 1, 50);
            var embClient = _openAIClient.GetEmbeddingClient(_config["AzureOpenAI:EmbeddingDeployment"]!);
            var q = await embClient.GenerateEmbeddingAsync(question, cancellationToken: ct);
            var vector = q.Value.ToFloats().ToArray();

            var vectorQuery = new VectorizedQuery(vector)
            {
                KNearestNeighborsCount = top,
                Fields = { "contentVector" }
            };

            var options = new SearchOptions
            {
                Size = top,
                Filter = $"documentId eq '{EscapeODataString(documentId)}'"
            };
            options.VectorSearch ??= new VectorSearchOptions();
            options.VectorSearch.Queries.Add(vectorQuery);

            var results = await _searchClient.SearchAsync<SearchDocument>(
                searchText: null,
                options,
                ct);

            var matches = new List<SourceChunk>();
            await foreach (var result in results.Value.GetResultsAsync().WithCancellation(ct))
            {
                if (!result.Document.TryGetValue("page", out var pageValue) ||
                    !result.Document.TryGetValue("content", out var contentValue))
                    continue;

                matches.Add(new SourceChunk(
                    Convert.ToInt32(pageValue),
                    contentValue?.ToString() ?? string.Empty,
                    (float)(result.Score ?? 0)));
            }

            return matches;
        }

        // Stream the answer to a question with citations from a single PDF
        // The StreamAnswerAsync method is called by the DocumentController to stream the answer to a question with citations from a single PDF.
        // It builds a prompt that includes the question and the relevant chunks, then calls Azure OpenAI to generate the answer.
        // The method streams the answer back to the client as it is generated, allowing for a more responsive user experience.
        // The method yields each token of the answer as it is generated, allowing the client to display the answer in real time.
        // The method throws an exception if the question or sources are null or empty.
        public async IAsyncEnumerable<string> StreamAnswerAsync(
            string question,
            List<SourceChunk> sources,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            var context = string.Join("\n\n", sources.Select(s => $"[Page {s.Page}]\n{s.Text}"));

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("""
                    You answer questions about ONE uploaded PDF document.
                    Use ONLY the sources provided. Each source starts with its page number.
                    After every fact, cite the page like this: [p. 3].
                    If the answer is not in the sources, reply exactly:
                    "I couldn't find that in this document."
                    Never use outside knowledge.
                    """),
                new UserChatMessage($"Sources:\n{context}\n\nQuestion: {question}")
            };

            var chatClient = _openAIClient.GetChatClient(_config["AzureOpenAI:DeploymentName"]!);

            await foreach (var update in chatClient.CompleteChatStreamingAsync(messages, cancellationToken: ct))
                foreach (var part in update.ContentUpdate)
                    if (!string.IsNullOrEmpty(part.Text))
                        yield return part.Text;
        }

        // Delete all chunks for a given documentId
        public async Task<bool> DeleteAsync(string documentId, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(documentId);

            var options = new SearchOptions
            {
                Filter = $"documentId eq '{EscapeODataString(documentId)}'",
                Size = 1000
            };
            options.Select.Add("id");

            var results = await _searchClient.SearchAsync<SearchDocument>(
                searchText: null,
                options,
                ct);

            var ids = new List<string>();
            await foreach (var result in results.Value.GetResultsAsync().WithCancellation(ct))
            {
                if (result.Document.TryGetValue("id", out var id) && id is not null)
                    ids.Add(id.ToString()!);
            }

            if (ids.Count > 0)
                await _searchClient.DeleteDocumentsAsync("id", ids, cancellationToken: ct);

            return true;
        }


        // ── AGENT: search every uploaded PDF, or just one by (part of) its file name ──
        // This is used by the AgentService to implement the search_documents tool.
        // It returns the most relevant passages with file name and page number.
        // The AgentService then formats the results for the model to answer the user's question.
        /*
         *  •	Creates an embedding for the question.
            •	Performs vector search against Azure AI Search.
            •	Optionally filters by fileName.
            •	Returns matching document passages, including File name, Page number, Text, Relevance score
            •	Does not call the chat completion model.         
         */
        public async Task<List<DocHit>> SearchAllAsync(string question, string? fileName = null, int top = 5, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(question);

            top = Math.Clamp(top, 1, 50);
            var embClient = _openAIClient.GetEmbeddingClient(_config["AzureOpenAI:EmbeddingDeployment"]!);
            var embedding = await embClient.GenerateEmbeddingAsync(question, cancellationToken: ct);

            var vectorQuery = new VectorizedQuery(embedding.Value.ToFloats().ToArray())
            {
                KNearestNeighborsCount = top,
                Fields = { "contentVector" }
            };

            var options = new SearchOptions
            {
                Size = top,
                Filter = string.IsNullOrWhiteSpace(fileName)
                    ? null
                    : $"fileName eq '{EscapeODataString(fileName)}'"
            };
            options.VectorSearch ??= new VectorSearchOptions();
            options.VectorSearch.Queries.Add(vectorQuery);

            var results = await _searchClient.SearchAsync<SearchDocument>(
                searchText: null,
                options,
                ct);

            var hits = new List<DocHit>();
            await foreach (var result in results.Value.GetResultsAsync().WithCancellation(ct))
            {
                if (!result.Document.TryGetValue("fileName", out var nameValue) ||
                    !result.Document.TryGetValue("page", out var pageValue) ||
                    !result.Document.TryGetValue("content", out var contentValue))
                    continue;

                hits.Add(new DocHit(
                    nameValue?.ToString() ?? string.Empty,
                    Convert.ToInt32(pageValue),
                    contentValue?.ToString() ?? string.Empty,
                    (float)(result.Score ?? 0)));
            }

            return hits;
        }

        // List indexed document chunks from Azure AI Search
        // The GetIndexedDocumentsAsync method is called by the DocumentController to list all indexed documents.
        // It queries Azure AI Search for unique documentId and fileName pairs, returning a list of IndexedDocumentSummary objects.
        // The method returns up to 1000 documents, which is sufficient for most use cases.
        public async Task<List<IndexedDocumentSummary>> GetIndexedDocumentsAsync(
            CancellationToken ct = default)
        {
            var options = new SearchOptions
            {
                Size = 1000
            };
            options.Select.Add("documentId");
            options.Select.Add("fileName");

            var results = await _searchClient.SearchAsync<SearchDocument>(
                searchText: null,
                options,
                ct);

            var documents = new HashSet<IndexedDocumentSummary>();
            await foreach (var result in results.Value.GetResultsAsync().WithCancellation(ct))
            {
                if (!result.Document.TryGetValue("documentId", out var documentIdValue) ||
                    !result.Document.TryGetValue("fileName", out var fileNameValue))
                    continue;

                documents.Add(new IndexedDocumentSummary(
                    documentIdValue?.ToString() ?? string.Empty,
                    fileNameValue?.ToString() ?? string.Empty));
            }

            return documents.ToList();
        }

        // Complete streaming RAG flow across all uploaded PDFs. This method
        // performs retrieval directly and does not call SearchAllAsync.
        // It streams the sources first, then streams the answer with citations.
        // This is used by the DocumentController for the /AskQuestion/ragStream endpoint.
        /*
            •	Creates an embedding for the question.
            •	Performs vector search.
            •	Emits a sources event first.
            •	Builds a grounded prompt from the retrieved chunks.
            •	Calls Azure OpenAI.
            •	Streams the generated answer through token events.
            •	Emits the final [DONE] event through the controller.         
         */
        public async IAsyncEnumerable<RagStreamEvent> SearchAllAsyncRagStream(
            string question,
            int top = 5,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(question);

            top = Math.Clamp(top, 1, 50);
            var embClient = _openAIClient.GetEmbeddingClient(
                _config["AzureOpenAI:EmbeddingDeployment"]!);
            var embedding = await embClient.GenerateEmbeddingAsync(
                question,
                cancellationToken: ct);

            var vectorQuery = new VectorizedQuery(embedding.Value.ToFloats().ToArray())
            {
                KNearestNeighborsCount = top,
                Fields = { "contentVector" }
            };

            var options = new SearchOptions
            {
                Size = top
            };
            options.VectorSearch ??= new VectorSearchOptions();
            options.VectorSearch.Queries.Add(vectorQuery);

            var results = await _searchClient.SearchAsync<SearchDocument>(
                searchText: null,
                options,
                ct);

            var hits = new List<DocHit>();
            await foreach (var result in results.Value.GetResultsAsync().WithCancellation(ct))
            {
                if (!result.Document.TryGetValue("fileName", out var nameValue) ||
                    !result.Document.TryGetValue("page", out var pageValue) ||
                    !result.Document.TryGetValue("content", out var contentValue))
                    continue;

                hits.Add(new DocHit(
                    nameValue?.ToString() ?? string.Empty,
                    Convert.ToInt32(pageValue),
                    contentValue?.ToString() ?? string.Empty,
                    (float)(result.Score ?? 0)));
            }

            yield return new RagStreamEvent("sources", Sources: hits);

            if (hits.Count == 0)
            {
                yield return new RagStreamEvent(
                    "token",
                    "I don't have enough information in the provided documents.");
                yield break;
            }

            var context = string.Join(
                "\n\n",
                hits.Select((hit, index) =>
                    $"[Source {index + 1} | File: {hit.FileName} | Page: {hit.Page}]\n{hit.Text}"));

            var prompt = $"""
                You answer questions using only the document sources below.
                Do not use outside knowledge or invent details.
                If the answer is not contained in the sources, reply exactly:
                "I don't have enough information in the provided documents."
                Cite supporting information using [Source N].

                DOCUMENT SOURCES:
                {context}

                QUESTION:
                {question}
                """;

            var chatClient = _openAIClient.GetChatClient(
                _config["AzureOpenAI:DeploymentName"]!);

            await foreach (var update in chatClient.CompleteChatStreamingAsync(
                [new UserChatMessage(prompt)],
                cancellationToken: ct))
            {
                foreach (var part in update.ContentUpdate)
                    if (!string.IsNullOrEmpty(part.Text))
                        yield return new RagStreamEvent("token", part.Text);
            }
        }

        public async Task<(string Answer, string[] Sources)> AskAsyncRag(string question)
        {
            var embClient = _openAIClient.GetEmbeddingClient(
                _config["AzureOpenAI:EmbeddingDeployment"]!);

            // 1. Embed the question — same model used for document chunks
            var qEmbedding = await embClient.GenerateEmbeddingAsync(question);
            var vector = qEmbedding.Value.ToFloats().ToArray();

            // 2. Vector search → top 3 relevant chunks
            var vQuery = new VectorizedQuery(vector)
            {
                KNearestNeighborsCount = 3,
                Fields = { "contentVector" }
            };
            var options = new SearchOptions { Size = 3 };
            options.VectorSearch ??= new VectorSearchOptions();
            options.VectorSearch.Queries.Add(vQuery);

            var results = await _searchClient
                 .SearchAsync<SearchDocument>(options);
            var chunks = new List<string>();
            await foreach (var r in results.Value.GetResultsAsync())
                if (r.Document.TryGetValue("content", out var c))
                    chunks.Add(c?.ToString() ?? "");

            // 3. Build context prompt — AI uses ONLY document content
            var context = string.Join("\n\n", chunks);
            var prompt = $"""
            Answer using ONLY the document context below.
            If the answer is not in the context, say:
            "I don't have enough information in the provided documents."
            Do not use outside knowledge.

            Context: {context}
            Question: {question}
            """;

            // 4. GPT-4.1 generates the grounded answer
            var chatClient = _openAIClient.GetChatClient(
                _config["AzureOpenAI:DeploymentName"]!);
            var result = await chatClient
                .CompleteChatAsync([new UserChatMessage(prompt)]);

            return (result.Value.Content[0].Text,
                    chunks.Take(3).Select((_, i) =>
                        $"Chunk {i + 1}").ToArray());
        }
    }
}
