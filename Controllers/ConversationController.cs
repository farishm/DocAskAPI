using DocAskAPI.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using static DocAskAPI.Models.ConversationModel;

namespace DocAskAPI.Controllers
{
    // maintaining conversation history, remembering previous messages, and providing a summary of the conversation history for a given session.
    // Three main features of this controller: Maintaining conversation context across multiple turns, streaming responses token by token, and providing a summary of the conversation history for a given session.
    // This controller handles chat requests and interacts with the ConversationService to process messages and maintain conversation history across multiple turns.
    // It provides an endpoint for clients to send chat messages and receive responses, while preserving the context of the conversation based on a unique session ID.
    // example: A client can send a message asking for help with a coding problem, and the controller will use the ConversationService to generate a response while remembering previous messages in the same session.
    // example message: What is the best way to implement a singleton pattern in C#?
    // we can also ask questions like What is the Repository Design Pattern? and the AI will remember the context of the conversation based on the session ID.

/*
 * In Conversation Post end point
"sessionId": "001",
"message": "my name faris and i am developing an AI Agent"

send again and check turn count

Now ask 

"sessionId": "001",
"message": "my name faris and i am developing an AI Agent"

In Conversation Get end point
Give sessionId and Send

try different sessionIds
 */

[Route("api/[controller]")]
[ApiController]
public class ConversationController : ControllerBase
{
    private readonly IConversationService conversationService;

    public ConversationController(IConversationService conversationService)
    {
        this.conversationService = conversationService;
    }

    /// <summary>Send a message — same SessionId = AI remembers</summary>
    /// 
    [HttpPost("Chat")]
    public async Task<IActionResult> Chat([FromBody] ConversationRequest request)
    {
        var response = await conversationService.ChatAsync(request.SessionId, request.Message);
        return Ok(response);
    }

    /// <summary>Get conversation summary for a session</summary>
    /// 
    [HttpGet("{sessionId}")]
    public async Task<IActionResult> GetConversationSummary(string sessionId)
    {
        var summary = conversationService.GetConversationSummary(sessionId);
        if (summary == null)
        {
            return NotFound();
        }
        return Ok(summary);
    }


    /// <summary>Stream a reply token by token — same SessionId = AI remembers</summary>
    [HttpPost("stream")]
    public async Task Stream([FromBody] ConversationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.SessionId) || string.IsNullOrWhiteSpace(request.Message))
        {
            Response.StatusCode = 400;
            return;
        }

        Response.ContentType = "text/event-stream";
        Response.Headers["Cache-Control"] = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        await foreach (var token in conversationService.ChatStreamAsync(request.SessionId, request.Message, ct))
        {
            await Response.WriteAsync($"data: {JsonSerializer.Serialize(token)}\n\n", ct);
            await Response.Body.FlushAsync(ct);
        }

        await Response.WriteAsync("data: [DONE]\n\n", ct);
        await Response.Body.FlushAsync(ct);
    }

    /// <summary>Start a new chat — forget this session</summary>
    [HttpDelete("{sessionId}")]
    public IActionResult Clear(string sessionId)
    {
        conversationService.ClearConversationHistory(sessionId);
        return NoContent();
    }


}
}
