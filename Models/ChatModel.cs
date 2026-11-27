namespace DocAskAPI.Models
{
    public class ChatModel
    {
        public record ChatRequest(string Message);
        public record ChatResponse(string Reply, string Provider);
    }
}
