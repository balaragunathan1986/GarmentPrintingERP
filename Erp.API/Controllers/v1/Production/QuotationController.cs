using Erp.Domain.Model;
using Erp.Domain.Model.Production;
using Erp.Services.Interfaces.Production;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Erp.API.Controllers.v1.Production
{
    [Route("api/v1/production/[controller]")]
    [ApiController]
    [Authorize]
    public class QuotationController : ControllerBase
    {
        private const long MaxQuotationImageSize = 10 * 1024 * 1024;
        private const long MaxQuotationImageRequestSize = MaxQuotationImageSize + 64 * 1024;
        private readonly IWebHostEnvironment _environment;
        private readonly IQuotationService _quotationService;
        private readonly ILogger<QuotationController> _logger;

        public QuotationController(
            IQuotationService quotationService,
            IWebHostEnvironment environment,
            ILogger<QuotationController> logger)
        {
            _quotationService = quotationService;
            _environment = environment;
            _logger = logger;
        }

        [HttpGet("GenerateDocumentNumber")]
        public async Task<IActionResult> GenerateDocumentNumber()
        {
            try
            {
                var quotationNumber = await _quotationService.GenerateDocumentNumber();
                return Ok(ApiResponse<object>.SuccessResponse(
                    quotationNumber,
                    "Quotation Number generated successfully..!"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating quotation number.");
                return BadRequest(ApiResponse<string>.ErrorResponse(
                    ex.Message,
                    "Failed to generate quotation number."));
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetList()
        {
            try
            {
                var quotations = await _quotationService.GetQuotations();
                return Ok(ApiResponse<object>.SuccessResponse(quotations, "Quotation list fetched successfully..!"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching quotation list.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to fetch quotation list."));
            }
        }

        [HttpGet("{Quotation_Id:guid}")]
        public async Task<IActionResult> Get(Guid Quotation_Id)
        {
            try
            {
                var quotation = await _quotationService.GetQuotation(Quotation_Id);
                return quotation.Id == 0
                    ? NotFound(ApiResponse<string>.ErrorResponse(null, "Quotation not found."))
                    : Ok(ApiResponse<object>.SuccessResponse(quotation, "Quotation fetched successfully..!"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching quotation {QuotationId}.", Quotation_Id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to fetch quotation."));
            }
        }

        [HttpPost]
        public async Task<IActionResult> Post([FromBody] QuotationModel model)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "Invalid request data."));
            }

            var validationError = ValidateValidity(model);
            if (validationError != null)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, validationError));
            }

            try
            {
                var quotation = await _quotationService.Save(model);
                return Ok(ApiResponse<object>.SuccessResponse(quotation, "Quotation saved successfully..!"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving quotation.");
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to save quotation."));
            }
        }

        [HttpPut]
        public async Task<IActionResult> Put([FromBody] QuotationModel model)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "Invalid request data."));
            }

            var validationError = ValidateValidity(model);
            if (validationError != null)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, validationError));
            }

            try
            {
                var quotation = await _quotationService.Update(model);
                return Ok(ApiResponse<object>.SuccessResponse(quotation, "Quotation updated successfully..!"));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<string>.ErrorResponse(ex.Message, "Quotation not found."));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating quotation {QuotationId}.", model.Quotation_Id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to update quotation."));
            }
        }

        [HttpPost("{Quotation_Id:guid}/image")]
        [RequestSizeLimit(MaxQuotationImageRequestSize)]
        public async Task<IActionResult> UploadImage(Guid Quotation_Id, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "An image file is required."));
            }

            if (file.Length > MaxQuotationImageSize)
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "Quotation images cannot exceed 10 MB."));
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!IsSupportedImage(extension) || !await HasValidImageSignature(file, extension))
            {
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "Upload a valid JPG, PNG, GIF, or WEBP image."));
            }

            var fileName = $"{Guid.NewGuid():N}{extension}";
            var fullPath = Path.Combine(GetQuotationImageDirectory(), fileName);
            var imagePath = $"/uploads/quotations/{fileName}";

            try
            {
                Directory.CreateDirectory(GetQuotationImageDirectory());
                await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    await file.CopyToAsync(stream);
                }

                var previousPath = await _quotationService.UpdateImagePath(Quotation_Id, imagePath);
                TryDeleteStoredImage(previousPath);
                return Ok(ApiResponse<object>.SuccessResponse(
                    new { quotationImagePath = imagePath },
                    "Quotation image uploaded successfully."));
            }
            catch (KeyNotFoundException ex)
            {
                TryDeleteStoredImage(imagePath);
                return NotFound(ApiResponse<string>.ErrorResponse(ex.Message, "Quotation not found."));
            }
            catch (Exception ex)
            {
                TryDeleteStoredImage(imagePath);
                _logger.LogError(ex, "Error uploading image for quotation {QuotationId}.", Quotation_Id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to upload quotation image."));
            }
        }

        [HttpDelete("{Quotation_Id:guid}/image")]
        public async Task<IActionResult> DeleteImage(Guid Quotation_Id)
        {
            try
            {
                var previousPath = await _quotationService.UpdateImagePath(Quotation_Id, null);
                TryDeleteStoredImage(previousPath);
                return Ok(ApiResponse<object>.SuccessResponse(true, "Quotation image deleted successfully."));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ApiResponse<string>.ErrorResponse(ex.Message, "Quotation not found."));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting image for quotation {QuotationId}.", Quotation_Id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to delete quotation image."));
            }
        }

        [HttpDelete("{Quotation_Id:guid}")]
        public async Task<IActionResult> Delete(Guid Quotation_Id, [FromQuery] string? DeletedBy)
        {
            try
            {
                var quotation = await _quotationService.GetQuotation(Quotation_Id);
                var deleted = await _quotationService.Delete(Quotation_Id, DeletedBy);
                if (deleted)
                {
                    TryDeleteStoredImage(quotation.QuotationImagePath);
                }

                return deleted
                    ? Ok(ApiResponse<object>.SuccessResponse(true, "Quotation deleted successfully..!"))
                    : NotFound(ApiResponse<string>.ErrorResponse(null, "Quotation not found."));
            }
            catch (ConversionConflictException ex)
            {
                return Conflict(ApiResponse<string>.ErrorResponse(null, ex.Message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting quotation {QuotationId}.", Quotation_Id);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Failed to delete quotation."));
            }
        }

        private string GetQuotationImageDirectory()
        {
            var webRootPath = _environment.WebRootPath
                ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
            return Path.Combine(webRootPath, "uploads", "quotations");
        }

        private void TryDeleteStoredImage(string? imagePath)
        {
            const string imagePathPrefix = "/uploads/quotations/";
            if (string.IsNullOrWhiteSpace(imagePath) ||
                !imagePath.StartsWith(imagePathPrefix, StringComparison.Ordinal))
            {
                return;
            }

            var fileName = imagePath.Substring(imagePathPrefix.Length);
            if (string.IsNullOrWhiteSpace(fileName) ||
                !string.Equals(fileName, Path.GetFileName(fileName), StringComparison.Ordinal))
            {
                return;
            }

            var fullPath = Path.Combine(GetQuotationImageDirectory(), fileName);
            try
            {
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Unable to remove quotation image {ImagePath}.", imagePath);
            }
        }

        private static bool IsSupportedImage(string extension)
            => extension is ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp";

        private static async Task<bool> HasValidImageSignature(IFormFile file, string extension)
        {
            var signature = new byte[12];
            await using var stream = file.OpenReadStream();
            var bytesRead = await stream.ReadAsync(signature.AsMemory());

            return extension switch
            {
                ".jpg" or ".jpeg" => bytesRead >= 3 &&
                                     signature[0] == 0xFF && signature[1] == 0xD8 && signature[2] == 0xFF,
                ".png" => bytesRead >= 8 &&
                          signature.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
                ".gif" => bytesRead >= 6 &&
                          (System.Text.Encoding.ASCII.GetString(signature, 0, 6) is "GIF87a" or "GIF89a"),
                ".webp" => bytesRead >= 12 &&
                           System.Text.Encoding.ASCII.GetString(signature, 0, 4) == "RIFF" &&
                           System.Text.Encoding.ASCII.GetString(signature, 8, 4) == "WEBP",
                _ => false
            };
        }

        private static string? ValidateValidity(QuotationModel model)
        {
            if (model.Validity_Days < 0 ||
                (model.Quotation_Date.HasValue &&
                 model.Validity_Days > (DateTime.MaxValue.Date - model.Quotation_Date.Value.Date).TotalDays))
            {
                return "Validity_Days must be non-negative and produce a valid date.";
            }
            return null;
        }
    }
}