namespace DocAskAPI.Interfaces;

public record DocumentInfo(string Id, string FileName, int Pages, int Chunks, DateTime UploadedAt);
public record PageText(int Page, string Text);
public record SourceChunk(int Page, string Text, float Score);
public record DocHit(string FileName, int Page, string Text, float Score);
public record IndexedDocumentSummary(string DocumentId, string FileName);
public record RagStreamEvent(
    string Type,
    string? Text = null,
    IReadOnlyList<DocHit>? Sources = null);
