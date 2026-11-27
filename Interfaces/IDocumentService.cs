using DocAskAPI.Services;

namespace DocAskAPI.Interfaces;

public interface IDocumentService
{
    Task<DocumentInfo> IngestPdfAsync(
        string fileName,
        Stream pdfStream,
        CancellationToken ct = default);
    Task<List<SourceChunk>> SearchAsync(
        string documentId,
        string question,
        int top = 5,
        CancellationToken ct = default);
    IAsyncEnumerable<string> StreamAnswerAsync(
        string question,
        List<SourceChunk> sources,
        CancellationToken ct = default);
    Task<bool> DeleteAsync(string documentId, CancellationToken ct = default);
    Task<List<DocHit>> SearchAllAsync(
        string question,
        string? fileName = null,
        int top = 5,
        CancellationToken ct = default);
    Task<List<IndexedDocumentSummary>> GetIndexedDocumentsAsync(
        CancellationToken ct = default);
    IAsyncEnumerable<RagStreamEvent> SearchAllAsyncRagStream(
        string question,
        int top = 5,
        CancellationToken ct = default);
    Task<(string Answer, string[] Sources)> AskAsyncRag(string question);
}
