using Erp.Domain.Model;
using Erp.Repository.Implementation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Erp.API.Controllers.v1
{
    [Route("api/v1/print-attempts")]
    [ApiController]
    [Authorize]
    public class DocumentPrintController : ControllerBase
    {
        private readonly DocumentPrintRepository _repository;
        private readonly ILogger<DocumentPrintController> _logger;

        public DocumentPrintController(DocumentPrintRepository repository, ILogger<DocumentPrintController> logger)
        {
            _repository = repository;
            _logger = logger;
        }

        [HttpPost("{type}/{id:guid}")]
        public async Task<IActionResult> Record(string type, Guid id)
        {
            try
            {
                var attempts = await _repository.RecordAttempt(type, id);
                return attempts.HasValue
                    ? Ok(ApiResponse<object>.SuccessResponse(new { isOriginal = attempts == 1 }, "Print attempt recorded."))
                    : NotFound(ApiResponse<string>.ErrorResponse(null, "Document not found."));
            }
            catch (ArgumentException)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "Unsupported document type."));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error recording print attempt for {Type} {Id}.", type, id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to record print attempt."));
            }
        }
    }
}
