using Azure.AI.OpenAI;
using Microsoft.AspNetCore.Mvc;
using OpenAI.Chat;
using System.Text.Json;
using static DocAskAPI.Models.PromptModel;
using ChatResponseFormat = OpenAI.Chat.ChatResponseFormat;

namespace DocAskAPI.Controllers
{
    // In PromptController, we demonstrate advanced prompt engineering techniques for code review, bug classification, and test generation. Each endpoint illustrates a different pattern of prompt design, including role definition, context injection, constraints, few-shot learning, chain-of-thought reasoning, and strict JSON output formatting.
    // We force the model to follow specific rules and output formats, ensuring that the responses are structured and actionable. This is crucial for integrating AI into software development workflows, where clarity and precision are paramount.
    // Example: A client can send a code snippet for review, and the controller will return a structured response indicating whether the code is approved, needs work, or is rejected, along with specific issues and suggestions.
    // example message: Review this C# code snippet for potential issues and improvements: "public int Add(int first, int second) { return first + second; }"
    // example message: Classify the severity of this bug report: "Payment fails for Visa 4111 cards"
    // example message: Generate xUnit tests for the following C# code: "public int Divide(int numerator, int denominator) { if (denominator == 0) throw new DivideByZeroException(); return numerator / denominator; }"
    // example message: Summarize the following C# code for a developer who has not seen it before: "public int Add(int first, int second) { return first + second; }"
    // example message: Analyze the following C# code and return a structured JSON response indicating whether the code is approved, needs work, or is rejected, along with specific issues and suggestions: "public int Add(int first, int second) { return first + second; }"

    [Route("api/[controller]")]
    [ApiController]
    public class PromptController : ControllerBase
    {
        private readonly AzureOpenAIClient _azureClient;
        private readonly IConfiguration _config;

        public PromptController(AzureOpenAIClient azureClient, IConfiguration config)
        {
            _azureClient = azureClient;
            _config = config;
        }

        // Helper — gets the ChatClient
        private ChatClient GetChatClient()
        {
            return _azureClient.GetChatClient(
                _config["AzureOpenAI:DeploymentName"]!);
        }

        // test - code = "public int Add(int first, int second) { return first + second; }"

        [HttpPost("Review")]
        public async Task<ActionResult<CodeReviewResponse>> Review([FromBody] CodeReviewRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.code))
                return BadRequest("Code cannot be empty.");

            // Pattern 1 — Role + Constraints
            // ❌ Weak:  "You are a helpful assistant."
            // ✅ Strong: role + rules + exact format
            var systemPrompt = """
                                You are a senior .NET code reviewer with 10 years experience.
                                Rules you MUST follow:
                                - Never use "Great question!" or "Certainly!".
                                - Acceptable code → respond with exactly: APPROVED
                                - Each issue on a new line: ISSUE: [description]
                                - Each fix on a new line:   SUGGEST: [description]
                                - Max response: 200 words. Tone: direct, technical.
                                """;

            // Pattern 2 — Dynamic Context Injection at runtime
            var userContext = $"""
                                Review this {request.language} code.
                                Review date: {DateTime.UtcNow:yyyy-MM-dd}
                                (Adjust feedback depth to match developer level.)

                                Code:
                                {request.code}
                                """;

            var messages = new List<OpenAI.Chat.ChatMessage>
            {
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(userContext)
            };

            var chatClient = GetChatClient();
            var result = await chatClient.CompleteChatAsync(messages);
            var responseText = result.Value.Content[0].Text;

            // Parse the response into CodeReviewResponse
            return Ok(new CodeReviewResponse(
                Verdict: "APPROVED",
                Issues: Array.Empty<string>(),
                Suggestions: new[] { responseText },
                ComplexityScore: 5,
                Summary: responseText));
        }

        /// <summary>Pattern 3: few-shot + Pattern 4: chain of thought</summary>

        /// Test code = "public int Divide(int numerator, int denominator) { if (denominator == 0) throw new DivideByZeroException(); return numerator / denominator; }
        [HttpPost("Classify")]
        public async Task<ActionResult<CodeReviewResponse>> Classify([FromBody] BugReportRequest request)
        {
            // Pattern 3 — Few-Shot: examples teach format, not descriptions
            var prompt = $"""
                        Classify the severity of this bug report.
                        Respond with ONLY: LOW, MEDIUM, HIGH, or CRITICAL.

                        Examples:
                        Bug: Button text misaligned by 2px → LOW
                        Bug: Dashboard slow with 1000+ records → MEDIUM
                        Bug: Payment fails for Visa 4111 cards → HIGH
                        Bug: All users logged out, cannot log in → CRITICAL

                        // Pattern 4 — Chain of Thought before answering
                        Think through:
                        1. Does this affect security or data integrity?
                        2. How many users are impacted?
                        3. Is there a workaround?
                        Final answer on the last line only.

                        Bug: {request.description}
                        """;

            var chatClient = GetChatClient();
            var result = await chatClient.CompleteChatAsync(prompt);
            var responseText = result.Value.Content[0].Text;

            // Parse the response into CodeReviewResponse
            return Ok(new CodeReviewResponse(
                Verdict: "APPROVED",
                Issues: Array.Empty<string>(),
                Suggestions: new[] { responseText },
                ComplexityScore: 5,
                Summary: responseText));
        }

        /// <summary>Pattern 5: strict JSON — no markdown, no fences</summary>
        /// test code = "public int Add(int first, int second) { return first + second; }"
        [HttpPost("Analyze")]
        public async Task<ActionResult<CodeReviewResponse>> Analyze([FromBody] CodeReviewRequest request)
        {
            // Describe the exact JSON schema in the prompt (plain raw string — no interpolation)
            var schemaPart = """
                            You are a .NET code reviewer. Analyse the following code.

                            Return a JSON object with EXACTLY these fields:
                            {  
                              "verdict": "APPROVED" | "NEEDS_WORK" | "REJECTED",
                              "issues": ["string", ...],
                              "suggestions": ["string", ...],
                              "complexityScore": 1-10 integer,
                              "summary": "one sentence max"
                            }

                            Rules:
                            - Return ONLY the JSON. No markdown. No preamble.
                            - issues and suggestions must be arrays, even if empty.
                            - complexityScore must be an integer, not a string.
                            """;

            // Append interpolated parts (language and code) to avoid brace/escape problems
            var prompt = schemaPart
                + "\n"
                + $"{request.language} code:\n"
                + request.code;

            // API-level constraint — model CANNOT return invalid JSON
            var options = new ChatCompletionOptions
            {
                ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
            };

            var result = await GetChatClient()
                .CompleteChatAsync([new UserChatMessage(prompt)], options);

            var review = JsonSerializer.Deserialize<CodeReviewResponse>(
                result.Value.Content[0].Text,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return review is null
                ? StatusCode(500, "Failed to parse review result.")
                : Ok(review);
        }

        //Role → Context → Constraints → Examples → Format

        // Test code = "public int Add(int first, int second) { return first + second; }"
        [HttpPost("Summarize")]
        public async Task<ActionResult<string>> Summarize([FromBody] CodeReviewRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.code))
                return BadRequest("Text cannot be empty.");

            var systemPrompt = """
                               You are a technical documentation specialist.
                               Summarize the supplied source code for a developer who has not seen it before.
                               Rules:
                               - Explain the purpose, main responsibilities, inputs, outputs, and important dependencies.
                               - Mention risks or unclear behavior only when supported by the code.
                               - Use plain technical language.
                               - Limit the response to 150 words.
                               - Use the headings Purpose, Flow, and Risks.
                               """;

            var userPrompt = $"""
                             Language: {request.language}

                             Source code:
                             {request.code}
                             """;

            var result = await GetChatClient().CompleteChatAsync([
                new SystemChatMessage(systemPrompt),
                new UserChatMessage(userPrompt)]);

            return Ok(result.Value.Content[0].Text);
        }

        // Test code = "public int Divide(int numerator, int denominator) { if (denominator == 0) throw new DivideByZeroException(); return numerator / denominator; }"
        [HttpPost("GenerateTests")]
        public async Task<ActionResult<string>> GenerateTests([FromBody] CodeReviewRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.code))
                return BadRequest("Code cannot be empty.");

            var prompt = $"""
                         You are a senior .NET test engineer.
                         Generate xUnit tests for the supplied {request.language} code.

                         Requirements:
                         - Cover the normal path, boundary values, invalid input, and important failure paths.
                         - Use descriptive test names in the form Method_Scenario_ExpectedResult.
                         - Prefer isolated unit tests and mock external dependencies.
                         - Do not invent public methods or dependencies that are not present in the code.
                         - Return only compilable test code with no Markdown fences.

                         Example test name:
                         Calculate_InvalidAmount_ThrowsArgumentOutOfRangeException

                         Source code:
                         {request.code}
                         """;

            var result = await GetChatClient().CompleteChatAsync(prompt);

            return Ok(result.Value.Content[0].Text);
        }

    }
}