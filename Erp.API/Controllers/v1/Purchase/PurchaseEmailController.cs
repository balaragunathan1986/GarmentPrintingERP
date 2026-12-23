using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Erp.API.Services;
using Erp.Domain.Model;
using Erp.Repository.Data;
using Erp.Services.Interfaces.Purchase;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Erp.API.Controllers.v1.Purchase
{
    [Route("api/v1/purchase/Purchase")]
    [ApiController]
    [Authorize]
    public class PurchaseEmailController(
        AppDBContext db,
        IPurchaseService purchaseService,
        IPurchasePdfService pdfService,
        IConfiguredEmailSender emailSender,
        ILogger<PurchaseEmailController> logger) : ControllerBase
    {
        [HttpGet("{purchaseId:guid}/email/history")]
        public async Task<IActionResult> History(Guid purchaseId)
        {
            try
            {
                var companyId = await (
                    from purchase in db.PurchaseMaster.AsNoTracking()
                    join company in db.Company.AsNoTracking() on purchase.Company_Id equals company.Company_Id
                    where purchase.Purchase_Id == purchaseId && purchase.DeletedAt == null
                    select (int?)company.Id
                ).FirstOrDefaultAsync();
                if (!companyId.HasValue)
                    return NotFound(ApiResponse<string>.ErrorResponse(null, "Purchase not found."));

                var result = await DocumentEmailSupport.GetHistory(db, companyId.Value, "Purchase Order", purchaseId);
                return Ok(ApiResponse<object>.SuccessResponse(result, "Email history fetched successfully."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unable to load email history for purchase {PurchaseId}.", purchaseId);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to load purchase email history."));
            }
        }

        [HttpPost("{purchaseId:guid}/email")]
        public async Task<IActionResult> Send(Guid purchaseId, [FromBody] PurchaseEmailRequest request)
        {
            var validation = DocumentEmailSupport.ValidateRequest(request);
            if (validation != null)
                return BadRequest(ApiResponse<string>.ErrorResponse(null, validation));
            var userName = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userName)) return Unauthorized();
            if (userName.Length > 100)
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "The user name exceeds the email log limit."));

            try
            {
                var purchase = await purchaseService.GetPurchase(purchaseId);
                var master = purchase?.Purchase_Master;
                if (purchase == null || master == null)
                    return NotFound(ApiResponse<string>.ErrorResponse(null, "Purchase not found."));
                if (!master.IsApproved)
                    return Conflict(ApiResponse<string>.ErrorResponse(null, "Purchase approval is required before emailing the printout."));

                var company = await db.Company.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Company_Id == master.Company_Id);
                if (company == null)
                    return Conflict(ApiResponse<string>.ErrorResponse(null, "The purchase company is unavailable."));
                var supplier = await db.Supplier.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Supplier_Id == master.Supplier_Id);
                var itemIds = purchase.Purchase_Details.Select(detail => detail.Item_Id).Distinct().ToArray();
                var items = await db.Item.AsNoTracking().Where(item => itemIds.Contains(item.Item_Id)).ToListAsync();
                var unitIds = purchase.Purchase_Details.Select(detail => detail.UOM_Id)
                    .Concat(items.Select(item => item.Uom_Id)).Where(id => id.HasValue)
                    .Select(id => id!.Value).Distinct().ToArray();
                var units = await db.Uom.AsNoTracking().Where(unit => unitIds.Contains(unit.Uom_Id)).ToListAsync();
                var pdf = pdfService.GeneratePdf(purchase, company, supplier, items, units);
                var fileName = $"{DocumentEmailSupport.SafeFileName(master.Purchase_No)}.pdf";
                await emailSender.SendAsync(
                    new EmailDocumentReference(company.Id, "Purchase Order", master.Purchase_Id, master.Purchase_No, userName),
                    request.ToEmail.Trim(),
                    DocumentEmailSupport.ParseCc(request.Cc),
                    request.Subject.Trim(),
                    request.Body.Trim(),
                    pdf,
                    fileName);

                return Ok(ApiResponse<object>.SuccessResponse(
                    new { fileName },
                    $"Purchase document sent to {request.ToEmail.Trim()}."));
            }
            catch (EmailAccountConfigurationException ex)
            {
                return StatusCode(503, ApiResponse<string>.ErrorResponse(null, ex.Message));
            }
            catch (EmailDeliveryException ex)
            {
                logger.LogError(ex, "SMTP delivery failed for purchase {PurchaseId}.", purchaseId);
                return StatusCode(502, ApiResponse<string>.ErrorResponse(null, "Email delivery could not be confirmed. Check the email log and mail server before retrying."));
            }
            catch (EmailLogException ex)
            {
                logger.LogError(ex, "Unable to update the email log for purchase {PurchaseId}.", purchaseId);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, ex.Message));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unable to deliver email for purchase {PurchaseId}.", purchaseId);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to send the purchase email."));
            }
        }

    }

    internal static class DocumentEmailSupport
    {
        internal static async Task<object> GetHistory(AppDBContext db, int companyId, string documentType, Guid documentId)
        {
            var history = await db.EmailLogs.AsNoTracking()
                .Where(log => log.Company_Id == companyId && log.Document_Type == documentType && log.Document_Id == documentId)
                .OrderByDescending(log => log.CreatedAt).ThenByDescending(log => log.Id)
                .Select(log => new {
                    toEmail = log.To_Email, cc = log.CC_Email, subject = log.Subject,
                    attachmentName = log.Attachment_Name, status = log.Email_Status,
                    sentAt = log.SentAt, createdAt = log.CreatedAt
                }).ToListAsync();
            return history.Select(log => new {
                log.toEmail, log.cc, log.subject, log.attachmentName, log.status,
                sentAt = log.sentAt.HasValue ? DateTime.SpecifyKind(log.sentAt.Value, DateTimeKind.Utc) : (DateTime?)null,
                createdAt = DateTime.SpecifyKind(log.createdAt, DateTimeKind.Utc)
            }).ToArray();
        }

        internal static string? ValidateRequest(PurchaseEmailRequest request)
        {
            if (!new EmailAddressAttribute().IsValid(request.ToEmail))
                return "Enter a valid recipient email address.";
            if (string.IsNullOrWhiteSpace(request.Subject))
                return "Email subject is required.";
            if (string.IsNullOrWhiteSpace(request.Body))
                return "Email message is required.";
            var cc = ParseCc(request.Cc);
            if (cc.Count > 10 || cc.Any(address => !new EmailAddressAttribute().IsValid(address)))
                return "Enter up to 10 valid CC email addresses separated by commas.";
            if (string.Join(",", cc).Length > 250)
                return "CC email addresses cannot exceed 250 characters in total.";
            return null;
        }

        internal static List<string> ParseCc(string? value) =>
            string.IsNullOrWhiteSpace(value)
                ? new List<string>()
                : value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

        internal static string SafeFileName(string purchaseNumber, string fallback = "Purchase-Order")
        {
            var name = Regex.Replace(purchaseNumber, @"[^\w.-]", "_");
            return string.IsNullOrWhiteSpace(name) ? fallback : name;
        }
    }

    public class PurchaseEmailRequest
    {
        [Required, EmailAddress, StringLength(250)]
        public string ToEmail { get; set; } = string.Empty;

        [StringLength(2500)]
        public string? Cc { get; set; }

        [Required, StringLength(200)]
        public string Subject { get; set; } = string.Empty;

        [Required, StringLength(8000)]
        public string Body { get; set; } = string.Empty;
    }
}
