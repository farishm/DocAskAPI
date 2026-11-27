#pragma warning disable SKEXP01
using Azure.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using OpenAI.Chat;
using System.Numerics;
using static DocAskAPI.Models.ChatModel;

namespace DocAskAPI.Controllers;

// Calling more than one tool in a single request
// Calling more than one tool in a single request is a common scenario in real-world applications. This controller demonstrates how to set up a simple API endpoint that can handle chat requests, invoke multiple tools, and return responses. It provides a structured approach to managing tool calls and synthesizing results for the user.
// This controller handles chat requests and interacts with the Semantic Kernel to process messages and invoke tools as needed.
// It provides an endpoint for clients to send chat messages and receive responses, potentially utilizing various tools defined in the kernel.
// example: A client can send a message asking for contact details of a department, and the controller will use the appropriate tool to fetch and return that information.
// Example Give me a complete overview of the project named legacy billing and its current status, architecture details, and contact information for the IT department.
// When the user sends this request, the controller will use the appropriate tools to gather the project status, architecture details, and IT department contact information, and then synthesize all the results into a clear response for the user.
// Example Give me a complete overview of the project named customer portal and its current status, architecture details, and contact information for the HR department.
// Example Give me a complete health report of the project named inventory modernization and its current status, architecture details, and contact information for the Finance department.
// Example Give me a complete health report for sprint 42?

// You cal also ask llm questions like What is the Repository Design Pattern? 
// also you can mix
// Example: Get all the details available for the project legacy billing, company manager details for alex morgan and contact details for it department also can you explain what is Repository Design Pattern?
[ApiController]
[Route("api/[controller]")]
public class AgentController : ControllerBase
{
    private readonly Kernel _kernel;

    public AgentController(Kernel kernel)
    {
        this._kernel = kernel;
    }

    [HttpPost("Run")]
    public async Task<ActionResult<ChatResponse>> RunDetails([FromBody] ChatRequest chatRequest)
    {
        try
        {
            var agent = new ChatCompletionAgent
            {
                Name = "DotNetProjectAgent",
                Instructions = """
                You are a senior .NET project management assistant.
                You have tools for sprint data, bug counts,
                developer tasks and design pattern suggestions.
                Proactively call relevant tools before answering.
                Synthesise all results into a clear response.
                """,
                Kernel = _kernel,
                Arguments = new KernelArguments(
                new OpenAIPromptExecutionSettings
                {
                    FunctionChoiceBehavior =
                        FunctionChoiceBehavior.Auto()
                })
            };

#pragma warning disable SKEXP0110 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            var thread = new AgentGroupChat();
#pragma warning restore SKEXP0110 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            // Fix 3 — AuthorRole.User not ChatMessageContentRole.User
            var userMsg = new Microsoft.SemanticKernel.ChatMessageContent(
                AuthorRole.User, chatRequest.Message);
            thread.AddChatMessage(userMsg);

            var sb = new System.Text.StringBuilder();
            await foreach (var msg in thread.InvokeAsync(agent))
                if (msg.Role == AuthorRole.Assistant)
                    sb.Append(msg.Content);

            return Ok(new ChatResponse(sb.ToString(), "SK Agent"));

        }
        catch (Exception ex)
        {
            return StatusCode(500,
           new ChatResponse($"Agent error: {ex.Message}", "SK Agent"));
        }
    }

    // This method will use tools GetCompanyInfo, GetCompanyProducts, GetCompanyServices and GetCompanyContactInfo
    // and synthesize the results into a single response for the user.
    // Example: A client can send a message asking for a complete overview of the company named Contoso, and the controller will use the appropriate tools to gather the company information, products, services, and contact details, and then synthesize all the results into a clear response for the user.
    // Example Get all the details available for the comany northwind?
    // Example: Get all the details available for the project legacy billing, company manager details for alex morgan and contact details for it department also can you explain what is Repository Design Pattern?
    [HttpPost("RunCompanyDetails")]
    public async Task<ActionResult<ChatResponse>> RunCompanyDetails([FromBody] ChatRequest chatRequest)
    {
        try
        {
            var agent = new ChatCompletionAgent
            {
                Name = "CompanyDetailsAgent",
                Instructions = """
                You are a senior management assistant.
                You have tools for company information, products, services and contact details.
                Proactively call relevant tools before answering.
                Synthesise all results into a clear response.
                """,
                Kernel = _kernel,
                Arguments = new KernelArguments(
                new OpenAIPromptExecutionSettings
                {
                    FunctionChoiceBehavior =
                        FunctionChoiceBehavior.Auto()
                })
            };

#pragma warning disable SKEXP0110 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            var thread = new AgentGroupChat();
#pragma warning restore SKEXP0110 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            // Fix 3 — AuthorRole.User not ChatMessageContentRole.User
            var userMsg = new Microsoft.SemanticKernel.ChatMessageContent(
                AuthorRole.User, chatRequest.Message);
            thread.AddChatMessage(userMsg);

            var sb = new System.Text.StringBuilder();
            await foreach (var msg in thread.InvokeAsync(agent))
                if (msg.Role == AuthorRole.Assistant)
                    sb.Append(msg.Content);

            return Ok(new ChatResponse(sb.ToString(), "SK Agent"));

        }
        catch (Exception ex)
        {
            return StatusCode(500,
           new ChatResponse($"Agent error: {ex.Message}", "SK Agent"));
        }
    }

    // This method will use tools GetProjectStatus, GetProjectArchitecture, CompanyContactInfo and GetManagerContact
    // and synthesize the results into a single response for the user.
    // Example: A client can send a message asking for a complete overview of the project named legacy billing, and the controller will use the appropriate tools to gather the project status, architecture details, and contact information for the IT department, and then synthesize all the results into a clear response for the user.
    // Example Get all the details available for the project legacy billing, company manager details for alex morgan and contact details for it department?
    // 
    [HttpPost("RunProjectDetails")]
    public async Task<ActionResult<ChatResponse>> RunProjectDetails([FromBody] ChatRequest chatRequest)
    {
        try
        {
            var agent = new ChatCompletionAgent
            {
                Name = "ProjectDetailsAgent",
                Instructions = """
                you are a senior project management assistant.
                You have tools for project status, architecture details, company contact information and manager contact information.
                proactively call relevant tools before answering.
                synthesize all results into a clear response.
                """,
                Kernel = _kernel,
                Arguments = new KernelArguments(
                new OpenAIPromptExecutionSettings
                {
                    FunctionChoiceBehavior =
                        FunctionChoiceBehavior.Auto()
                })
            };

#pragma warning disable SKEXP0110 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            var thread = new AgentGroupChat();
#pragma warning restore SKEXP0110 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            // Fix 3 — AuthorRole.User not ChatMessageContentRole.User
            var userMsg = new Microsoft.SemanticKernel.ChatMessageContent(
                AuthorRole.User, chatRequest.Message);
            thread.AddChatMessage(userMsg);

            var sb = new System.Text.StringBuilder();
            await foreach (var msg in thread.InvokeAsync(agent))
                if (msg.Role == AuthorRole.Assistant)
                    sb.Append(msg.Content);

            return Ok(new ChatResponse(sb.ToString(), "SK Agent"));

        }
        catch (Exception ex)
        {
            return StatusCode(500,
           new ChatResponse($"Agent error: {ex.Message}", "SK Agent"));
        }
    }

}