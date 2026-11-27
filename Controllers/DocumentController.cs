using DocAskAPI.Services;
using DocAskAPI.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.SemanticKernel.Services;
using System.Text.Json;
using static DocAskAPI.Models.RagModel;

namespace DocAskAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DocumentsController : ControllerBase
    {
        public record AskDocumentRequest(string Question);
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly IDocumentService documentService;
        private readonly ILogger<DocumentsController> logger;
        public DocumentsController(
            IDocumentService documentService,
            ILogger<DocumentsController> logger)
        {
            this.documentService = documentService;
            this.logger = logger;
        }

        /// <summary>Upload a PDF — extract, chunk, embed and store it</summary>
        [HttpPost("Upload")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(20 * 1024 * 1024)]   // 20 MB
        public async Task<IActionResult> Upload([FromForm] IFormFile file, CancellationToken ct)
        {
            logger.LogInformation("Document upload request received for {FileName}.", file?.FileName);
            if (file is null || file.Length == 0)
            {
                logger.LogWarning("Document upload rejected because the file was empty or missing.");
                return BadRequest("Please upload a PDF file.");
            }
            if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("Document upload rejected because {FileName} is not a PDF.", file.FileName);
                return BadRequest("Only PDF files are supported.");
            }

            // PdfPig needs a seekable stream, so copy the upload into memory
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            ms.Position = 0;

            try
            {
                var info = await documentService.IngestPdfAsync(file.FileName, ms, ct);
                logger.LogInformation("Document {DocumentId} uploaded successfully with {ChunkCount} chunks.", info.Id, info.Chunks);
                return Ok(info);
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Document upload failed validation for {FileName}.", file.FileName);
                return BadRequest(ex.Message);
            }
        }
       
        /// <summary>List indexed document chunks from Azure AI Search</summary>
        [HttpGet("ListDocuments")]
        public async Task<IActionResult> ListIndexed(CancellationToken ct)
        {
            logger.LogInformation("Indexed document list requested.");
            var documents = await documentService.GetIndexedDocumentsAsync(ct);
            return Ok(documents);
        }

        /// <summary>Delete a document and its vectors</summary>
        [HttpDelete("{id}/Delete")]
        public async Task<IActionResult> Delete(string id) =>
            await DeleteDocumentAsync(id);

        private async Task<IActionResult> DeleteDocumentAsync(string id)
        {
            logger.LogInformation("Document deletion requested for {DocumentId}.", id);
            var deleted = await documentService.DeleteAsync(id);
            logger.LogInformation("Document deletion for {DocumentId} returned {Deleted}.", id, deleted);
            return deleted ? NoContent() : NotFound();
        }

        /// <summary>Ask a question about one document — streamed answer with page citations</summary>
        [HttpPost("{id}/askDocument/stream")]
        public async Task AskDocumenStream(string id, [FromBody] AskDocumentRequest request, CancellationToken ct)
        {
            logger.LogInformation("Document answer stream requested for {DocumentId}.", id);
            //if (documentService.GetDocument(id) is null) { Response.StatusCode = 404; return; }
            if (string.IsNullOrWhiteSpace(request.Question)) { Response.StatusCode = 400; return; }

            Response.ContentType = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["X-Accel-Buffering"] = "no";

            // 1. Find the best chunks inside this PDF
            var sources = await documentService.SearchAsync(id, request.Question, ct: ct);
            logger.LogInformation("Document search returned {SourceCount} sources for {DocumentId}.", sources.Count, id);

            // 2. Send the sources FIRST, so React can show the page chips
            var sourcesEvent = new
            {
                type = "sources",
                items = sources
                    .OrderBy(s => s.Page)
                    .Select(s => new
                    {
                        page = s.Page,
                        snippet = s.Text.Length > 160 ? s.Text[..160] + "…" : s.Text,
                        score = Math.Round(s.Score, 3)
                    })
            };
            await Response.WriteAsync($"data: {JsonSerializer.Serialize(sourcesEvent, Json)}\n\n", ct);
            await Response.Body.FlushAsync(ct);
            logger.LogInformation("Document answer stream completed for {DocumentId}.", id);

            // 3. Stream the answer token by token
            await foreach (var token in documentService.StreamAnswerAsync(request.Question, sources, ct))
            {
            logger.LogInformation("Cross-document RAG stream requested.");
                var tokenEvent = new { type = "token", text = token };
                await Response.WriteAsync($"data: {JsonSerializer.Serialize(tokenEvent, Json)}\n\n", ct);
                await Response.Body.FlushAsync(ct);

            logger.LogInformation("Cross-document RAG stream completed.");
            }

            await Response.WriteAsync("data: [DONE]\n\n", ct);
            await Response.Body.FlushAsync(ct);
        }

        /// <summary>Ask a grounded question across all uploaded PDFs with streaming output</summary>
        [HttpPost("AskQuestion/ragStream")]
        public async Task<IActionResult> AskQuestionRagStream(
            [FromBody] AskRequest request,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Question))
                return BadRequest("Question is required.");

            Response.ContentType = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["X-Accel-Buffering"] = "no";

            await foreach (var item in documentService.SearchAllAsyncRagStream(
                request.Question,
                ct: ct))
            {
                string payload;
                if (item.Type == "sources")
                {
                    payload = JsonSerializer.Serialize(new
                    {
                        type = item.Type,
                        items = item.Sources!.Select((source, index) => new
                        {
                            source = index + 1,
                            fileName = source.FileName,
                            page = source.Page,
                            score = Math.Round(source.Score, 3),
                            snippet = source.Text.Length > 160
                                ? source.Text[..160] + "…"
                                : source.Text
                        })
                    }, Json);
                }
                else
                {
                    payload = JsonSerializer.Serialize(new
                    {
                        type = item.Type,
                        text = item.Text
                    }, Json);
                }

                await Response.WriteAsync(
                    $"data: {payload}\n\n",
                    ct);
                await Response.Body.FlushAsync(ct);
            }

            await Response.WriteAsync("data: [DONE]\n\n", ct);
            await Response.Body.FlushAsync(ct);

            return new EmptyResult();
        }

        /// <summary>Ask a question — Searches across ONLY your documents</summary>
        /// 
        [HttpPost("AskQuestion/rag")]
        public async Task<IActionResult> AskQuestionRag([FromBody] AskRequest request)
        {
            logger.LogInformation("Cross-document RAG question requested.");
            try
            {
                var (answer, sources) = await documentService.AskAsyncRag(request.Question);
                logger.LogInformation("Cross-document RAG question completed with {SourceCount} sources.", sources.Length);
                return Ok(new AskResponse(answer, sources));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { Error = ex.Message });
            }
        }
    }
}
