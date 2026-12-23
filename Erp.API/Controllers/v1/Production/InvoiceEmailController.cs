using Erp.API.Controllers.v1.Purchase;
using Erp.API.Services;
using Erp.Domain.DTO;
using Erp.Domain.DTO.ProductionAndLogistics;
using Erp.Domain.Model;
using Erp.Repository.Data;
using Erp.Services.Implementation.Production;
using Erp.Services.Interfaces.Production;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Erp.API.Controllers.v1.Production;

[Route("api/v1/production/Invoice")]
[ApiController]
[Authorize]
public class InvoiceEmailController(
    AppDBContext db,
    IInvoiceService invoiceService,
    InvoicePdfService pdfService,
    IConfiguredEmailSender emailSender,
    ILogger<InvoiceEmailController> logger) : ControllerBase
{
    private sealed class EmailContextException(string message) : Exception(message);
    private sealed record EmailContext(InvoiceMasterDTO Invoice, CompanyDTO Company, SupplierDTO Supplier);

    [HttpGet("{id:guid}/email/context")]
    public async Task<IActionResult> Context(Guid id)
    {
        try
        {
            var context = await ResolveContext(id);
            var history = await DocumentEmailSupport.GetHistory(db, context.Company.Id, "Invoice", id);
            return Ok(ApiResponse<object>.SuccessResponse(new {
                companyName = context.Company.Company_Name ?? "",
                recipientName = context.Supplier.Supplier_Name ?? "",
                recipientEmail = context.Supplier.Email ?? "",
                history
            }, "Invoice email details fetched successfully."));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailContextException ex) { return Conflict(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load email details for invoice {InvoiceId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to load invoice email details."));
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
            var context = await ResolveContext(id);
            var invoice = await invoiceService.GetInvoice(id)
                ?? throw new KeyNotFoundException("Invoice not found.");
            if (invoice.Company_Id != context.Invoice.Company_Id || invoice.Supplier_ID != context.Supplier.Supplier_Id)
                throw new EmailContextException("The invoice company or recipient changed. Refresh and try again.");
            var type = invoice.InvoiceType?.Trim().ToUpperInvariant();
            invoice.InvoiceType = type is "O" or "G" or "Q" ? type
                : string.Equals(invoice.Invoice_Source, "GoodReceipt", StringComparison.OrdinalIgnoreCase) ? "G"
                : string.Equals(invoice.Invoice_Source, "Quotation", StringComparison.OrdinalIgnoreCase) ? "Q" : "O";
            var expectedDetails = await db.InvoiceDetails.AsNoTracking().CountAsync(detail => detail.Invoice_Id == id && detail.DeletedAt == null);
            var expectedCharges = await db.InvoiceCharges.AsNoTracking().CountAsync(charge => charge.Invoice_Id == id && charge.DeletedAt == null);
            if (invoice.Details.Count != expectedDetails || invoice.Charges.Count != expectedCharges)
                throw new EmailContextException("Some invoice details or charges could not be loaded.");
            var itemIds = invoice.Details.Select(detail => detail.Item_ID).Distinct().ToArray();
            var items = await db.Item.AsNoTracking().Where(item => itemIds.Contains(item.Item_Id)).ToListAsync();
            var unitIds = items.Where(item => item.Uom_Id.HasValue).Select(item => item.Uom_Id!.Value).Distinct().ToArray();
            var units = await db.Uom.AsNoTracking().Where(unit => unitIds.Contains(unit.Uom_Id)).ToListAsync();
            var clientDcNumbers = await GetClientDcNumbers(invoice);
            var allocated = await (
                from detail in db.PaymentDetails.AsNoTracking()
                join payment in db.PaymentMaster.AsNoTracking() on detail.Payment_Id equals payment.Payment_Id
                where detail.Invoice_Id == id && detail.DeletedAt == null && (detail.DeletedBy == null || detail.DeletedBy == "")
                    && payment.DeletedDate == null && (!payment.DeletedBy.HasValue || payment.DeletedBy == 0)
                    && (payment.ApprovalStatus ?? "").ToLower() != "rejected"
                    && (payment.ApprovalStatus ?? "").ToLower() != "cancelled"
                    && (payment.PaymentStatus ?? "").ToLower() != "cancelled"
                select (decimal?)detail.PaidAmount).SumAsync() ?? 0;
            var paid = Math.Min(Math.Max(0, invoice.NetAmount), Math.Max(0, allocated));
            var pdf = pdfService.GeneratePdf(invoice, context.Company, context.Supplier, items, units, clientDcNumbers, paid);
            var fileName = $"{DocumentEmailSupport.SafeFileName(invoice.InvoiceNo, "Invoice")}.pdf";
            await emailSender.SendAsync(
                new EmailDocumentReference(context.Company.Id, "Invoice", id, invoice.InvoiceNo, userName),
                request.ToEmail.Trim(), DocumentEmailSupport.ParseCc(request.Cc),
                request.Subject.Trim(), request.Body.Trim(), pdf, fileName);
            return Ok(ApiResponse<object>.SuccessResponse(new { fileName }, $"Invoice sent to {request.ToEmail.Trim()}."));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailContextException ex) { return Conflict(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailAccountConfigurationException ex) { return StatusCode(503, ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "SMTP delivery failed for invoice {InvoiceId}.", id);
            return StatusCode(502, ApiResponse<string>.ErrorResponse(null, "Email delivery could not be confirmed. Check the email log and mail server before retrying."));
        }
        catch (EmailLogException ex)
        {
            logger.LogError(ex, "Unable to update email log for invoice {InvoiceId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to deliver email for invoice {InvoiceId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to send the invoice email."));
        }
    }

    private async Task<EmailContext> ResolveContext(Guid id)
    {
        var invoice = await db.InvoiceMaster.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Invoice_Id == id && item.DeletedDate == null)
            ?? throw new KeyNotFoundException("Invoice not found.");
        var companyId = invoice.Company_Id;
        if (!companyId.HasValue)
        {
            var companyIds = await db.Company.AsNoTracking().Select(company => company.Id).Take(2).ToListAsync();
            if (companyIds.Count != 1) throw new EmailContextException("The invoice company cannot be determined.");
            companyId = companyIds[0];
        }
        var company = await db.Company.AsNoTracking().FirstOrDefaultAsync(item => item.Id == companyId.Value)
            ?? throw new EmailContextException("The invoice company is unavailable.");
        var supplier = await db.Supplier.AsNoTracking().FirstOrDefaultAsync(item => item.Supplier_Id == invoice.Supplier_ID)
            ?? throw new EmailContextException("The invoice recipient is unavailable.");
        return new EmailContext(invoice, company, supplier);
    }

    private async Task<List<string>> GetClientDcNumbers(InvoiceMasterDTO invoice)
    {
        if (!string.Equals(invoice.InvoiceType, "O", StringComparison.OrdinalIgnoreCase)) return [];
        var lines = invoice.Details.Where(detail => detail.Outward_ID.HasValue && detail.Outward_ID != Guid.Empty).ToList();
        var outwardIds = lines.Select(detail => detail.Outward_ID!.Value).Distinct().ToArray();
        var outwards = await db.Outward.AsNoTracking().Where(item => outwardIds.Contains(item.Outward_Id) && item.DeletedAt == null)
            .ToDictionaryAsync(item => item.Outward_Id);
        var detailIds = lines.Where(detail => detail.OutwardDetail_Id.HasValue && detail.OutwardDetail_Id != Guid.Empty)
            .Select(detail => detail.OutwardDetail_Id!.Value).Distinct().ToArray();
        var details = await db.OutwardDetails.AsNoTracking()
            .Where(item => detailIds.Contains(item.OutwardDetail_Id) && item.DeletedAt == null)
            .ToDictionaryAsync(item => item.OutwardDetail_Id);
        var inwardIds = new HashSet<Guid>();
        foreach (var line in lines)
        {
            if (!outwards.TryGetValue(line.Outward_ID!.Value, out var outward))
                throw new EmailContextException("An outward linked to this invoice could not be loaded.");
            if (line.OutwardDetail_Id.HasValue && line.OutwardDetail_Id != Guid.Empty)
            {
                if (!details.TryGetValue(line.OutwardDetail_Id.Value, out var detail) || detail.Outward_Id != outward.Outward_Id)
                    throw new EmailContextException("An outward line linked to this invoice could not be loaded.");
                inwardIds.Add(detail.Inward_ID);
            }
            else inwardIds.Add(outward.Inward_Id);
        }
        var inwards = await db.InwardMaster.AsNoTracking().Where(item => inwardIds.Contains(item.Inward_Id)).ToListAsync();
        if (inwards.Count != inwardIds.Count) throw new EmailContextException("An inward linked to this invoice could not be loaded.");
        return inwards.Select(item => item.Supplier_Dc_Number?.Trim()).Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
