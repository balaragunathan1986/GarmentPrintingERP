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
    public class InternalMemoReturnController(IInternalMemoReturnService service, ILogger<InternalMemoReturnController> logger) : ControllerBase
    {
        [HttpGet("generateNumber")]
        public async Task<IActionResult> GenerateNumber()
        {
            try { return Ok(ApiResponse<object>.SuccessResponse(await service.GenerateNumber(), "Return number generated.")); }
            catch (ArgumentException ex) { return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error generating internal memo return number.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to generate return number."));
            }
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            try { return Ok(ApiResponse<object>.SuccessResponse(await service.List(), "Returns fetched.")); }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching internal memo returns.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to fetch returns."));
            }
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id)
        {
            try
            {
                var result = await service.Get(id);
                return result == null ? NotFound(ApiResponse<string>.ErrorResponse(null, "Return not found."))
                    : Ok(ApiResponse<object>.SuccessResponse(result, "Return fetched."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error fetching internal memo return {ReturnId}.", id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to fetch return."));
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] InternalMemoReturnModel model)
        {
            var error = Validate(model);
            if (error != null) return BadRequest(ApiResponse<string>.ErrorResponse(null, error));
            var username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username)) return Unauthorized();
            if (username.Length > 100) return BadRequest(ApiResponse<string>.ErrorResponse(null, "Username cannot exceed 100 characters."));
            try { return Ok(ApiResponse<object>.SuccessResponse(await service.Create(model, username), "Return saved.")); }
            catch (UnauthorizedAccessException) { return Unauthorized(); }
            catch (ArgumentException ex) { return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error saving internal memo return.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to save return."));
            }
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] InternalMemoReturnModel model)
        {
            var error = Validate(model);
            if (error != null) return BadRequest(ApiResponse<string>.ErrorResponse(null, error));
            var username = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(username)) return Unauthorized();
            if (username.Length > 100) return BadRequest(ApiResponse<string>.ErrorResponse(null, "Username cannot exceed 100 characters."));
            try
            {
                return await service.Update(id, model, username)
                    ? Ok(ApiResponse<object>.SuccessResponse(true, "Return updated."))
                    : NotFound(ApiResponse<string>.ErrorResponse(null, "Return not found."));
            }
            catch (ArgumentException ex) { return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating internal memo return {ReturnId}.", id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to update return."));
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
                return await service.Delete(id)
                    ? Ok(ApiResponse<object>.SuccessResponse(true, "Return deleted."))
                    : NotFound(ApiResponse<string>.ErrorResponse(null, "Return not found."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error deleting internal memo return {ReturnId}.", id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to delete return."));
            }
        }

        private static string? Validate(InternalMemoReturnModel model)
        {
            if (model.Master == null || model.Details == null) return "Master and details are required.";
            if (model.Master.Supplier_Id == null || model.Master.Supplier_Id == Guid.Empty) return "Supplier is required.";
            if (string.IsNullOrWhiteSpace(model.Master.Reference_Number)) return "Reference number is required.";
            if (model.Master.Unit_Or_Other is not ("U" or "O")) return "Unit / Other must be U or O.";
            if (model.Details.Count == 0) return "At least one return item is required.";
            if (model.Details.Any(x => x == null || x.Item_Id == null || x.Item_Id == Guid.Empty ||
                x.UOM_Id == null || x.UOM_Id == Guid.Empty || x.Color_Id == null || x.Color_Id == Guid.Empty ||
                x.Size_Id == null || x.Size_Id == Guid.Empty))
                return "Item, UOM, color and size are required for every return item.";
            if (model.Details.Any(x => x.Quantity <= 0 || x.Quantity >= 1000000000000000m ||
                decimal.Round(x.Quantity, 3) != x.Quantity))
                return "Quantity must be greater than zero with at most three decimal places.";
            if (model.Details.Any(x => x.Closed is not (null or "Y" or "N"))) return "Closed must be Y or N.";
            if (model.Details.GroupBy(x => new { x.Item_Id, x.Color_Id, x.Size_Id }).Any(group => group.Count() > 1))
                return "An item, color and size combination cannot be repeated.";
            return null;
        }
    }
}
