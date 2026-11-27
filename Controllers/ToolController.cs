using DocAskAPI.Models;
using Azure.AI.OpenAI;
using Microsoft.AspNetCore.Mvc;
using OpenAI.Chat;
using System.Text.Json;
using static DocAskAPI.Models.ChatModel;
namespace DocAskAPI.Controllers
{
    // Function calling with Azure OpenAI SDK
    // Function calling with Azure OpenAI SDK is a powerful way to extend the capabilities of your applications. This controller demonstrates how to set up a simple API endpoint that can handle chat requests, invoke tools, and return responses. It provides a structured approach to managing tool calls and synthesizing results for the user.
    // This controller handles chat requests and interacts with the Azure OpenAI service to process messages and invoke tools as needed.
    // It provides an endpoint for clients to send chat messages and receive responses, potentially utilizing various tools defined in the controller.
    // This is similar to the KernelController, but it is designed to work with Azure OpenAI directly, rather than through the Semantic Kernel.
    // example: A client can send a message asking for the current weather in a city or the stock price of a ticker, and the controller will use the appropriate tool to fetch and return that information.
    // example messgae: What is the current weather in London? or What is the current stock price of MSFT (and what is the capital city of Sri Lanka)? 

    [Route("api/[controller]")]
    [ApiController]
    public class ToolController : ControllerBase
    {
        private readonly AzureOpenAIClient azureOpenAIClient;
        private readonly IConfiguration configuration;
        public ToolController(AzureOpenAIClient azureOpenAIClient, IConfiguration configuration)
        {
            this.azureOpenAIClient = azureOpenAIClient;
            this.configuration = configuration;
        }

        // ── TOOL DEFINITIONS (JSON schema — what SK built for you in EP08) ──
        private static readonly ChatTool GetWeatherTool =
            ChatTool.CreateFunctionTool(
                functionName: "GetWeather",
                functionDescription: "Gets the current weather for a given city",
                functionParameters: BinaryData.FromString("""
            {
                "type": "object",
                "properties": {
                    "city": {
                        "type": "string",
                        "description": "The city name, e.g. London"
                    }
                },
                "required": ["city"]
            }
            """));


        private static readonly ChatTool GetStockPriceTool =
        ChatTool.CreateFunctionTool(
            functionName: "GetStockPrice",
            functionDescription: "Gets the current stock price for a ticker",
            functionParameters: BinaryData.FromString("""
            {
                "type": "object",
                "properties": {
                    "ticker": {
                        "type": "string",
                        "description": "Stock ticker, e.g. MSFT"
                    }
                },
                "required": ["ticker"]
            }
            """));

        // ── POST /api/tool/run ──────────────────────────────────────────────
        [HttpPost("Run")]
        public async Task<ActionResult<ChatModel.ChatResponse>> RunTool([FromBody] ChatRequest request)
        {
            var message = new List<OpenAI.Chat.ChatMessage>
            {
                new SystemChatMessage("You are helpful with Get Weather + Get StockPrice"),
                new UserChatMessage(request.Message)
            };

            var options = new ChatCompletionOptions
            {
                Tools = { GetWeatherTool, GetStockPriceTool },
            };
            var chatClient = azureOpenAIClient.GetChatClient(configuration["AzureOpenAI:DeploymentName"]);
            // ── THE TOOL-CALL LOOP ───────────────────────────────────────────
            while (true)
            {
                var response = chatClient.CompleteChatAsync(message, options);
                message.Add(new AssistantChatMessage(response.Result.Value));

                if (response.Result.Value.FinishReason == OpenAI.Chat.ChatFinishReason.Stop)
                    return Ok(new ChatModel.ChatResponse(
                        response.Result.Value.Content[0].Text,
                        "Azure OpenAI Tool Calling"));

                if (response.Result.Value.FinishReason == OpenAI.Chat.ChatFinishReason.ToolCalls)
                {
                    foreach (var toolCall in response.Result.Value.ToolCalls)
                        message.Add(new ToolChatMessage(
                            toolCall.Id, ExecuteTool(toolCall)));
                }
            }
        }

        // ── ROUTE CALLS TO YOUR FUNCTIONS ───────────────────────────────────
        private static string ExecuteTool(ChatToolCall toolCall)
        {
            using var args = JsonDocument.Parse(toolCall.FunctionArguments);
            return toolCall.FunctionName switch
            {
                "GetWeather" => GetWeather(
                    args.RootElement.GetProperty("city").GetString()!),
                "GetStockPrice" => GetStockPrice(
                    args.RootElement.GetProperty("ticker").GetString()!),
                _ => $"Tool '{toolCall.FunctionName}' not found."
            };
        }

        // ── FUNCTION IMPLEMENTATIONS ─────────────────────────────────────────
        // Real app: replace with database calls, API calls, file reads etc.
        private static string GetWeather(string city) =>
            $"{city}: 18°C, partly cloudy. Wind 12 km/h.";

        private static string GetStockPrice(string ticker) =>
            $"{ticker}: $342.50 (+1.2% today). Market cap: $2.54T.";

    }
}
