using DocAskAPI.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static DocAskAPI.Models.RagModel;

namespace DocAskAPI.Controllers
{
    // This controller handles chat requests and interacts with the RagService to process messages and invoke tools as needed.
    // It provides an endpoint for clients to send chat messages and receive responses, potentially utilizing various tools defined in the RagService.
    // example: A client can send a message asking for a document to be ingested, and the controller will use the appropriate service to process and store that document.
    // then the client can ask questions related to the ingested documents, and the controller will use the RagService to fetch and return that information.
    // example message: Ingest the document named "Project Plan" with the content "This is the project plan for the new software development project."
    // then ask a question related to the ingested documents like "What are the main objectives of the project plan?"
    [Route("api/[controller]")]
    [ApiController]
    public class RagController : ControllerBase
    {
        private readonly IRagService ragService;

        public RagController(IRagService ragService)
        {
            this.ragService = ragService;
        }

        /// <summary>Ingest doc → chunk → embed → store in Azure AI Search</summary>
        [HttpPost("Ingest")]
        public async Task<IActionResult> IngestDocument([FromBody] IngestRequest request)
        {
            try
            {
                int ingestedCount = await ragService.IngestDocumentAsync(request.DocumentName, request.Content);
                return Ok(new { Message = $"Successfully ingested {ingestedCount} chunks for document '{request.DocumentName}'." });
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { Error = ex.Message });
            }
        }

        /// <summary>Ask a question — AI uses ONLY your documents</summary>
        /// 
        [HttpPost("AskQuestion")]
        public async Task<IActionResult> AskQuestion([FromBody] AskRequest request)
        {
            try
            {
                var (answer, sources) = await ragService.AskAsync(request.Question);
                return Ok(new AskResponse(answer, sources));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { Error = ex.Message });
            }
        }

    }
}
