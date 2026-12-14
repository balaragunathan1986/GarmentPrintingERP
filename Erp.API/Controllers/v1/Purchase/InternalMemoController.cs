using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Domain.Model;
using Erp.Services.Interfaces.Purchase;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Erp.API.Controllers.v1.Purchase
{
    [Route("api/v1/purchase/[controller]")]
    [ApiController]
    [Authorize]
    public class InternalMemoController(IInternalMemoService service, ILogger<InternalMemoController> logger) : ControllerBase
    {
        [HttpGet("generateNumber")]
        public async Task<IActionResult> GenerateNumber()
        {
            try
            {
                var number = await service.GenerateNumber();
                return Ok(ApiResponse<object>.SuccessResponse(number, "Internal memo number generated successfully."));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error generating internal memo number.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to generate internal memo number."));
            }
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            try
            {
                return Ok(ApiResponse<object>.SuccessResponse(await service.GetMemos(), "Internal memos fetched successfully."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching internal memos.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to fetch internal memos."));
            }
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id)
        {
            try
            {
                var memo = await service.GetMemo(id);
                return memo == null
                    ? NotFound(ApiResponse<string>.ErrorResponse(null, "Internal memo not found."))
                    : Ok(ApiResponse<object>.SuccessResponse(memo, "Internal memo fetched successfully."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching internal memo {MemoId}.", id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to fetch internal memo."));
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] InternalMemoModel model)
        {
            var error = Validate(model);
            if (error != null) return BadRequest(ApiResponse<string>.ErrorResponse(null, error));
            var username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username)) return Unauthorized();
            if (username.Length > 100) return BadRequest(ApiResponse<string>.ErrorResponse(null, "Username cannot exceed 100 characters."));
            try
            {
                var memo = await service.Save(model, username);
                return Ok(ApiResponse<object>.SuccessResponse(memo, "Internal memo saved successfully."));
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error saving internal memo.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to save internal memo."));
            }
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] InternalMemoModel model)
        {
            var error = Validate(model);
            if (error != null) return BadRequest(ApiResponse<string>.ErrorResponse(null, error));
            var username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username)) return Unauthorized();
            if (username.Length > 100) return BadRequest(ApiResponse<string>.ErrorResponse(null, "Username cannot exceed 100 characters."));
            try
            {
                var updated = await service.Update(id, model, username);
                return updated
                    ? Ok(ApiResponse<object>.SuccessResponse(true, "Internal memo updated successfully."))
                    : NotFound(ApiResponse<string>.ErrorResponse(null, "Internal memo not found."));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating internal memo {MemoId}.", id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to update internal memo."));
            }
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username)) return Unauthorized();
            if (username.Length > 100) return BadRequest(ApiResponse<string>.ErrorResponse(null, "Username cannot exceed 100 characters."));
            try
            {
                var deleted = await service.Delete(id, username);
                return deleted
                    ? Ok(ApiResponse<object>.SuccessResponse(true, "Internal memo deleted successfully."))
                    : NotFound(ApiResponse<string>.ErrorResponse(null, "Internal memo not found."));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error deleting internal memo {MemoId}.", id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to delete internal memo."));
            }
        }

        private static string? Validate(InternalMemoModel model)
        {
            if (model.Master == null || model.Details == null) return "Master and details are required.";
            if (string.IsNullOrWhiteSpace(model.Master.Reference_Number)) return "Reference number is required.";
            if (model.Master.Unit_Or_Other is not ("U" or "O")) return "Unit / Other must be U or O.";
            if (model.Master.Return_Or_No is not (null or "Y" or "N")) return "Return must be Y or N.";
            if (model.Details.Count == 0) return "At least one memo item is required.";
            if (model.Details.Any(x => x == null ||
                x.Item_Id == null || x.Item_Id == Guid.Empty ||
                x.UOM_Id == null || x.UOM_Id == Guid.Empty ||
                x.Color_Id == null || x.Color_Id == Guid.Empty ||
                x.Size_Id == null || x.Size_Id == Guid.Empty))
                return "Item, UOM, color and size are required for every memo item.";
            if (model.Details.Any(x => !x.Quantity.HasValue || x.Quantity <= 0 || x.Quantity >= 1000000000000000m ||
                decimal.Round(x.Quantity.Value, 3) != x.Quantity.Value))
                return "Quantity must be greater than zero with at most three decimal places.";
            if (model.Details.GroupBy(x => new { x.Item_Id, x.Color_Id, x.Size_Id }).Any(group => group.Count() > 1))
                return "An item, color and size combination cannot be repeated.";
            return null;
        }
    }
}
