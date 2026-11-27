using Microsoft.AspNetCore.Mvc;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using static DocAskAPI.Models.ChatModel;

namespace DocAskAPI.Controllers
{
    // This controller handles chat requests and interacts with the Semantic Kernel to process messages and invoke tools as needed.
    // It provides an endpoint for clients to send chat messages and receive responses, potentially utilizing various tools defined in the kernel.
    // example: A client can send a message asking for contact details of a department, and the controller will use the appropriate tool to fetch and return that information.    
    [Route("api/[controller]")]
    [ApiController]
    public class KernelController : ControllerBase
    {
        private readonly Kernel _kernel;
        public KernelController(Kernel kernel)
        {
            _kernel = kernel;
        }

        // Toos/ ProjectTools.GetVisualBasicToCSharpRefactoringSteps -The main steps involved when refactoring a legacy visual basic applivation to a c# application
        // Chat Example - What are the main steps involved when refactoring a legacy visual basic applivation to a c# application ?
        // Toos/ ProjectTools.GetProjectStatus - Take projectname as parameter and to retunn the Status example In Production, In QA, In Progress, Proposed and Approved
        // Chat Example - What is the status of the project named legacy billing?
        // Toos/ ProjectTools.GetProjectArchitecture - Take projectname as parameter and to retunn the Architecture details
        // Chat Example - What is the architecture details of the project named legacy billing?
        // Tools/ CompanyTools.GetDepartmentContact - Gets the contact details for a company department
        // Chat Example - What is the contact details of the information technology department?
        /// Tools/ CompanyTools.GetManagerContact - Gets the contact details for a company manager
        /// Chat Example - What is the contact details of the maager Alex Morgan?
        // Tools/ CompanyTools.GetCompanyInfo - Take companyname as parameter and to retunn the Company details
        // Chat Example - What is the company details of the company named northwind?
        /// Tools/ CompanyTools.GetCompanyProducts - Take companyname as parameter and to retunn the Company Products details
        /// Chat Example - What are the products offered by the company named northwind?
        /// Tools/ CompanyTools.GetCompanyServices - Take companyname as parameter and to retunn the Company Services details
        /// Chat Example - What are the services offered by the company named northwind?
        /// Tools/ CompanyTools.GetCompanyContactInfo - Take companyname as parameter and to retunn the Company Contact Info details
        /// chat Example - What is the contact info of the company named northwind?


        [HttpPost("Chat")]
        public async Task<ActionResult<ChatResponse>> Chat([FromBody] ChatRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
                return BadRequest("Message cannot be empty.");

            var settings = new OpenAIPromptExecutionSettings
            {
                // Auto = AI decides whether to call Tools or answer directly
                FunctionChoiceBehavior = FunctionChoiceBehavior.Auto()
            };

            var result = await _kernel.InvokePromptAsync(request.Message, new KernelArguments(settings));

            return Ok(new ChatResponse(result.ToString(), "Semantic Kernel"));
        }

    }
}
