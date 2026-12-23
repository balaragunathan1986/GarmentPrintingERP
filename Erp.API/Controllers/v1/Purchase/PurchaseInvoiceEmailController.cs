using Erp.API.Services;
using Erp.Domain.Model;
using Erp.Repository.Data;
using Erp.Repository.Implementation.Purchase;
using Erp.Services.Interfaces.Purchase;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Erp.API.Controllers.v1.Purchase;

[Route("api/v1/purchase/PurchaseInvoice")]
[ApiController]
[Authorize]
public class PurchaseInvoiceEmailController(
    AppDBContext db,
    PurchaseInvoiceRepository repository,
    IPurchasePdfService pdfService,
    IConfiguredEmailSender emailSender,
    ILogger<PurchaseInvoiceEmailController> logger) : ControllerBase
{
    [HttpGet("{id:guid}/email/history")]
    public async Task<IActionResult> History(Guid id)
    {
        try
        {
            var invoice = await db.PurchaseInvoiceMaster.AsNoTracking()
                .Where(item => item.PurchaseInvoice_Id == id && item.DeletedDate == null)
                .Select(item => new { item.Company_Id }).FirstOrDefaultAsync();
            if (invoice == null) return NotFound(ApiResponse<string>.ErrorResponse(null, "Purchase invoice not found."));
            if (!invoice.Company_Id.HasValue)
                return Conflict(ApiResponse<string>.ErrorResponse(null, "The invoice company is unavailable."));
            var history = await DocumentEmailSupport.GetHistory(db, invoice.Company_Id.Value, "Purchase Invoice", id);
            return Ok(ApiResponse<object>.SuccessResponse(history, "Email history fetched successfully."));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load email history for purchase invoice {InvoiceId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to load purchase invoice email history."));
        }
    }

    [HttpPost("{id:guid}/email")]
    public async Task<IActionResult> Send(Guid id, [FromBody] PurchaseEmailRequest request)
    {
        var validation = DocumentEmailSupport.ValidateRequest(request);
        if (validation != null) return BadRequest(ApiResponse<string>.ErrorResponse(null, validation));
        var userName = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(userName)) return Unauthorized();
        if (userName.Length > 100)
            return BadRequest(ApiResponse<string>.ErrorResponse(null, "The user name exceeds the email log limit."));
        try
        {
            var invoice = await repository.Get(id);
            var master = invoice?.Master;
            if (invoice == null || master == null)
                return NotFound(ApiResponse<string>.ErrorResponse(null, "Purchase invoice not found."));
            var company = await db.Company.AsNoTracking().FirstOrDefaultAsync(item => item.Id == master.Company_Id);
            if (company == null)
                return Conflict(ApiResponse<string>.ErrorResponse(null, "The invoice company is unavailable."));
            var supplier = await db.Supplier.AsNoTracking().FirstOrDefaultAsync(item => item.Supplier_Id == master.Supplier_ID);
            var itemIds = invoice.Details.Select(detail => detail.Item_ID).Distinct().ToArray();
            var unitIds = invoice.Details.Select(detail => detail.Uom_ID).Distinct().ToArray();
            var chargeIds = invoice.Charges.Select(charge => charge.Charge_Id).Distinct().ToArray();
            var receiptDetailIds = invoice.Details.Where(detail => detail.PurchaseReceipt_Detail_Id.HasValue)
                .Select(detail => detail.PurchaseReceipt_Detail_Id!.Value).Distinct().ToArray();
            var items = await db.Item.AsNoTracking().Where(item => itemIds.Contains(item.Item_Id)).ToListAsync();
            var units = await db.Uom.AsNoTracking().Where(unit => unitIds.Contains(unit.Uom_Id)).ToListAsync();
            var charges = await db.Charge.AsNoTracking().Where(charge => chargeIds.Contains(charge.Charge_Id)).ToListAsync();
            var references = await (
                from receiptDetail in db.PurchaseReceiptDetails.AsNoTracking()
                join receipt in db.PurchaseReceiptMaster.AsNoTracking() on receiptDetail.PurchaseReceipt_Id equals receipt.PurchaseReceipt_Id
                join purchaseDetail in db.PurchaseDetails.AsNoTracking() on receiptDetail.Purchase_Detail_Id equals purchaseDetail.Purchase_Detail_Id
                join purchase in db.PurchaseMaster.AsNoTracking() on purchaseDetail.Purchase_Id equals purchase.Purchase_Id
                where receiptDetailIds.Contains(receiptDetail.PurchaseReceipt_Detail_Id)
                select new { receiptDetail.PurchaseReceipt_Detail_Id, receipt.Receipt_No, purchase.Purchase_No }
            ).ToDictionaryAsync(row => row.PurchaseReceipt_Detail_Id, row => row.Receipt_No + " / " + row.Purchase_No);
            var pdf = pdfService.GenerateInvoicePdf(invoice, company, supplier, items, units, charges, references);
            var fileName = $"{DocumentEmailSupport.SafeFileName(master.PurchaseInvoiceNo, "Purchase-Invoice")}.pdf";
            await emailSender.SendAsync(
                new EmailDocumentReference(company.Id, "Purchase Invoice", master.PurchaseInvoice_Id, master.PurchaseInvoiceNo, userName),
                request.ToEmail.Trim(), DocumentEmailSupport.ParseCc(request.Cc), request.Subject.Trim(), request.Body.Trim(), pdf, fileName);
            return Ok(ApiResponse<object>.SuccessResponse(new { fileName }, $"Purchase invoice sent to {request.ToEmail.Trim()}."));
        }
        catch (EmailAccountConfigurationException ex)
        {
            return StatusCode(503, ApiResponse<string>.ErrorResponse(null, ex.Message));
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "SMTP delivery failed for purchase invoice {InvoiceId}.", id);
            return StatusCode(502, ApiResponse<string>.ErrorResponse(null, "Email delivery could not be confirmed. Check the email log and mail server before retrying."));
        }
        catch (EmailLogException ex)
        {
            logger.LogError(ex, "Unable to update email log for purchase invoice {InvoiceId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to deliver email for purchase invoice {InvoiceId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to send the purchase invoice email."));
        }
    }
}
