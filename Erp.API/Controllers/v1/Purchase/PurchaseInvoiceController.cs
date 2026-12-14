using Erp.Domain.DTO.ProductionAndLogistics.Purchase;
using Erp.Domain.Model;
using Erp.Repository.Implementation.Purchase;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Erp.API.Controllers.v1.Purchase
{
    [Route("api/v1/purchase/[controller]")]
    [ApiController]
    [Authorize]
    public class PurchaseInvoiceController(PurchaseInvoiceRepository repository, ILogger<PurchaseInvoiceController> logger) : ControllerBase
    {
        [HttpGet("generateNumber")]
        public async Task<IActionResult> GenerateNumber() => await Run(async () =>
            Ok(ApiResponse<object>.SuccessResponse(await repository.GenerateNumber(), "Purchase invoice number generated.")));

        [HttpGet]
        public async Task<IActionResult> List() => await Run(async () =>
            Ok(ApiResponse<object>.SuccessResponse(await repository.List(), "Purchase invoices fetched.")));

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id) => await Run(async () => {
            var result = await repository.Get(id);
            return result == null ? NotFound(ApiResponse<string>.ErrorResponse(null, "Purchase invoice not found."))
                : Ok(ApiResponse<object>.SuccessResponse(result, "Purchase invoice fetched."));
        });

        [HttpPost]
        public async Task<IActionResult> Post([FromBody] PurchaseInvoiceViewModel model) => await Run(async () =>
            Ok(ApiResponse<object>.SuccessResponse(await repository.Save(model, User.Identity?.Name
                ?? throw new ArgumentException("User is required."), false), "Purchase invoice saved.")));

        [HttpPut]
        public async Task<IActionResult> Put([FromBody] PurchaseInvoiceViewModel model) => await Run(async () =>
            Ok(ApiResponse<object>.SuccessResponse(await repository.Save(model, User.Identity?.Name
                ?? throw new ArgumentException("User is required."), true), "Purchase invoice updated.")));

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id) => await Run(async () =>
            await repository.Delete(id, User.Identity?.Name ?? throw new ArgumentException("User is required."))
                ? Ok(ApiResponse<object>.SuccessResponse(true, "Purchase invoice deleted."))
                : NotFound(ApiResponse<string>.ErrorResponse(null, "Purchase invoice not found.")));

        private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try { return await action(); }
            catch (KeyNotFoundException ex) { return NotFound(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
            catch (ArgumentException ex) { return BadRequest(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
            catch (Exception ex) {
                logger.LogError(ex, "Purchase invoice request failed.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Purchase invoice request failed."));
            }
        }
    }
}
