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

[Route("api/v1/production/Outward")]
[ApiController]
[Authorize]
public class OutwardEmailController(
    AppDBContext db,
    IOutwardService outwardService,
    OutwardPdfService pdfService,
    IConfiguredEmailSender emailSender,
    ILogger<OutwardEmailController> logger) : ControllerBase
{
    private sealed class EmailContextException(string message) : Exception(message);
    private sealed record EmailContext(OutwardDTO Outward, InwardMasterDTO Inward, CompanyDTO Company, SupplierDTO Supplier);

    [HttpGet("{id:guid}/email/context")]
    public async Task<IActionResult> Context(Guid id)
    {
        try
        {
            var context = await ResolveContext(id);
            var history = await DocumentEmailSupport.GetHistory(db, context.Company.Id, "Outward", id);
            return Ok(ApiResponse<object>.SuccessResponse(new {
                companyName = context.Company.Company_Name ?? "",
                recipientName = context.Supplier.Supplier_Name ?? "",
                recipientEmail = context.Supplier.Email ?? "",
                history
            }, "Outward email details fetched successfully."));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailContextException ex) { return Conflict(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to load email details for outward {OutwardId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to load outward email details."));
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
            var outward = await outwardService.GetOutward(id);
            if (outward.OutwardID == 0) return NotFound(ApiResponse<string>.ErrorResponse(null, "Outward not found."));
            var expectedCount = await db.OutwardDetails.AsNoTracking()
                .CountAsync(detail => detail.Outward_Id == id && detail.DeletedAt == null);
            if (outward.Details.Count != expectedCount)
                return Conflict(ApiResponse<string>.ErrorResponse(null, "Some outward item details could not be loaded."));
            var pdf = pdfService.GeneratePdf(outward, context.Inward, context.Company, context.Supplier);
            var fileName = $"{DocumentEmailSupport.SafeFileName(outward.OutwardNo, "Outward")}.pdf";
            await emailSender.SendAsync(
                new EmailDocumentReference(context.Company.Id, "Outward", id, outward.OutwardNo, userName),
                request.ToEmail.Trim(), DocumentEmailSupport.ParseCc(request.Cc),
                request.Subject.Trim(), request.Body.Trim(), pdf, fileName);
            return Ok(ApiResponse<object>.SuccessResponse(new { fileName }, $"Outward document sent to {request.ToEmail.Trim()}."));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailContextException ex) { return Conflict(ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailAccountConfigurationException ex) { return StatusCode(503, ApiResponse<string>.ErrorResponse(null, ex.Message)); }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "SMTP delivery failed for outward {OutwardId}.", id);
            return StatusCode(502, ApiResponse<string>.ErrorResponse(null, "Email delivery could not be confirmed. Check the email log and mail server before retrying."));
        }
        catch (EmailLogException ex)
        {
            logger.LogError(ex, "Unable to update email log for outward {OutwardId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to deliver email for outward {OutwardId}.", id);
            return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to send the outward email."));
        }
    }

    private async Task<EmailContext> ResolveContext(Guid id)
    {
        var outward = await db.Outward.AsNoTracking().FirstOrDefaultAsync(item => item.Outward_Id == id && item.DeletedAt == null)
            ?? throw new KeyNotFoundException("Outward not found.");
        var linkedIds = await db.OutwardDetails.AsNoTracking()
            .Where(item => item.Outward_Id == id && item.DeletedAt == null).Select(item => item.Inward_ID).Distinct().ToListAsync();
        if (!linkedIds.Contains(outward.Inward_Id)) linkedIds.Add(outward.Inward_Id);
        var inwards = await db.InwardMaster.AsNoTracking().Where(item => linkedIds.Contains(item.Inward_Id)).ToListAsync();
        var inward = inwards.FirstOrDefault(item => item.Inward_Id == outward.Inward_Id)
            ?? throw new EmailContextException("The outward's inward entry is unavailable.");
        if (inwards.Count != linkedIds.Count || inwards.Any(item => item.Supplier_Id == Guid.Empty || item.Supplier_Id != inward.Supplier_Id))
            throw new EmailContextException("The outward's linked inwards do not have one verified recipient.");
        var supplier = await db.Supplier.AsNoTracking().FirstOrDefaultAsync(item => item.Supplier_Id == inward.Supplier_Id)
            ?? throw new EmailContextException("The outward recipient is unavailable.");

        var numbers = inwards.Select(item => item.JobOrder_Number?.Trim().ToLowerInvariant())
            .Where(number => !string.IsNullOrWhiteSpace(number)).Distinct().ToList();
        var orders = await db.JobOrderMaster.AsNoTracking()
            .Where(item => item.DeletedAt == null && numbers.Contains(item.JobOrder_Number.Trim().ToLower()))
            .Select(item => new { item.JobOrder_Number, item.Company_Id }).ToListAsync();
        var orderCompanies = new List<int>();
        foreach (var number in numbers)
        {
            var matches = orders.Where(item => string.Equals(item.JobOrder_Number.Trim(), number, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count != 1) throw new EmailContextException("The outward's job order company cannot be verified.");
            orderCompanies.Add(matches[0].Company_Id);
        }
        if (orderCompanies.Distinct().Count() > 1 || (outward.Company_Id.HasValue && orderCompanies.Any(id => id != outward.Company_Id.Value)))
            throw new EmailContextException("The outward and linked job orders have different companies.");
        var companyId = outward.Company_Id ?? orderCompanies.Cast<int?>().FirstOrDefault();
        if (!companyId.HasValue)
        {
            var companyIds = await db.Company.AsNoTracking().Select(company => company.Id).Take(2).ToListAsync();
            if (companyIds.Count != 1) throw new EmailContextException("The outward company cannot be determined.");
            companyId = companyIds[0];
        }
        var company = await db.Company.AsNoTracking().FirstOrDefaultAsync(item => item.Id == companyId.Value)
            ?? throw new EmailContextException("The outward company is unavailable.");
        return new EmailContext(outward, inward, company, supplier);
    }
}
