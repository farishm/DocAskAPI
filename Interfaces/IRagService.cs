namespace DocAskAPI.Interfaces;

public interface IRagService
{
    Task EnsureIndexExistsAsync();
    Task<int> IngestDocumentAsync(string docName, string content);
    Task<(string Answer, string[] Sources)> AskAsync(string question);
}
