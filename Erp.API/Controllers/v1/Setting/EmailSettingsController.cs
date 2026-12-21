using System.Data;
using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using Erp.API.Services;
using Erp.Domain.Model;
using Erp.Domain.Model.Account;
using Erp.Repository.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Erp.API.Controllers.v1.Setting
{
    [Route("api/v1/settings/[controller]")]
    [ApiController]
    [Authorize]
    public class EmailSettingsController(
        AppDBContext db,
        IDataProtectionProvider protectionProvider,
        ILogger<EmailSettingsController> logger) : ControllerBase
    {
        private readonly IDataProtector _protector = protectionProvider.CreateProtector(EmailSettingsProtection.Purpose);

        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] int companyId)
        {
            if (!await CanManageEmailSettings()) return Forbid();
            if (companyId <= 0) return BadRequest(ApiResponse<string>.ErrorResponse(null, "A valid company is required."));

            var settings = await db.EmailSettings.AsNoTracking()
                .Where(x => x.Company_Id == companyId && x.DeletedAt == null)
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.Email_Name)
                .ToListAsync();
            return Ok(ApiResponse<object>.SuccessResponse(settings.Select(ToResponse).ToList(), "Email settings fetched successfully."));
        }

        [HttpPost]
        public async Task<IActionResult> Post([FromBody] EmailSettingsRequest request)
        {
            if (!await CanManageEmailSettings()) return Forbid();
            var validation = Validate(request, isNew: true);
            if (validation != null) return BadRequest(ApiResponse<string>.ErrorResponse(null, validation));
            if (!await IsValidActiveCompany(request.CompanyId))
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "The selected company is unavailable."));

            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var entity = new EmailSettings();
                ApplyRequest(entity, request);
                entity.SMTP_Password = _protector.Protect(request.SmtpPassword!);
                entity.IMAP_Password = string.IsNullOrWhiteSpace(request.ImapPassword)
                    ? null
                    : _protector.Protect(request.ImapPassword);
                entity.CreatedBy = User.Identity!.Name!;
                entity.CreatedAt = DateTime.UtcNow;

                if (entity.IsDefault && entity.IsActive)
                    await ClearOtherDefaults(entity.Company_Id, null);

                db.EmailSettings.Add(entity);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                return Ok(ApiResponse<object>.SuccessResponse(ToResponse(entity), "Email settings created successfully."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unable to create email settings for company {CompanyId}.", request.CompanyId);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to create email settings."));
            }
        }

        [HttpPut("{emailSettingsId:guid}")]
        public async Task<IActionResult> Put(Guid emailSettingsId, [FromBody] EmailSettingsRequest request)
        {
            if (!await CanManageEmailSettings()) return Forbid();
            var validation = Validate(request, isNew: false);
            if (validation != null) return BadRequest(ApiResponse<string>.ErrorResponse(null, validation));
            if (!await IsValidActiveCompany(request.CompanyId))
                return BadRequest(ApiResponse<string>.ErrorResponse(null, "The selected company is unavailable."));

            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var entity = await db.EmailSettings.FirstOrDefaultAsync(x =>
                    x.EmailSettingsId == emailSettingsId
                    && x.Company_Id == request.CompanyId
                    && x.DeletedAt == null);
                if (entity == null)
                    return NotFound(ApiResponse<string>.ErrorResponse(null, "Email settings not found."));
                if (request.EnableIncomingEmail
                    && string.IsNullOrWhiteSpace(request.ImapPassword)
                    && string.IsNullOrWhiteSpace(entity.IMAP_Password))
                    return BadRequest(ApiResponse<string>.ErrorResponse(null, "An IMAP password is required when incoming email is enabled."));

                ApplyRequest(entity, request);
                if (!string.IsNullOrWhiteSpace(request.SmtpPassword))
                    entity.SMTP_Password = _protector.Protect(request.SmtpPassword);
                if (!string.IsNullOrWhiteSpace(request.ImapPassword))
                    entity.IMAP_Password = _protector.Protect(request.ImapPassword);
                entity.UpdatedBy = User.Identity!.Name!;
                entity.UpdatedAt = DateTime.UtcNow;

                if (entity.IsDefault && entity.IsActive)
                    await ClearOtherDefaults(entity.Company_Id, entity.EmailSettingsId);

                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                return Ok(ApiResponse<object>.SuccessResponse(ToResponse(entity), "Email settings updated successfully."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unable to update email settings {EmailSettingsId}.", emailSettingsId);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to update email settings."));
            }
        }

        [HttpDelete("{emailSettingsId:guid}")]
        public async Task<IActionResult> Delete(Guid emailSettingsId, [FromQuery] int companyId)
        {
            if (!await CanManageEmailSettings()) return Forbid();
            if (companyId <= 0) return BadRequest(ApiResponse<string>.ErrorResponse(null, "A valid company is required."));

            try
            {
                var entity = await db.EmailSettings.FirstOrDefaultAsync(x =>
                    x.EmailSettingsId == emailSettingsId && x.Company_Id == companyId && x.DeletedAt == null);
                if (entity == null)
                    return NotFound(ApiResponse<string>.ErrorResponse(null, "Email settings not found."));

                entity.IsDefault = false;
                entity.DeletedBy = User.Identity!.Name!;
                entity.DeletedAt = DateTime.UtcNow;
                entity.IsActive = false;
                await db.SaveChangesAsync();
                return Ok(ApiResponse<object>.SuccessResponse(ToResponse(entity), "Email settings deleted successfully."));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unable to delete email settings {EmailSettingsId}.", emailSettingsId);
                return StatusCode(500, ApiResponse<string>.ErrorResponse(null, "Unable to delete email settings."));
            }
        }

        private async Task<bool> CanManageEmailSettings()
        {
            var userName = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userName)) return false;
            return await (from user in db.Users.AsNoTracking()
                          join role in db.Roles.AsNoTracking() on user.Role_Id equals role.role_Id
                          where user.User_Name == userName && user.IsDeleted != true
                          select role.role_Name.ToLower() == "administrator"
                              || db.UserPermissions.Any(permission => permission.Role_Id == role.role_Id
                                  && permission.Menu_Name == "menuEmailConfiguration" && permission.isEnable))
                .AnyAsync(allowed => allowed);
        }

        private Task<bool> IsValidActiveCompany(int companyId) =>
            db.Company.AsNoTracking().AnyAsync(company =>
                company.Id == companyId && company.IsActive && !company.IsDeleted);

        private async Task ClearOtherDefaults(int companyId, Guid? exceptSettingsId)
        {
            var defaults = await db.EmailSettings.Where(x =>
                x.Company_Id == companyId
                && x.IsDefault
                && x.IsActive
                && x.DeletedAt == null
                && (exceptSettingsId == null || x.EmailSettingsId != exceptSettingsId))
                .ToListAsync();
            foreach (var existing in defaults)
            {
                existing.IsDefault = false;
                existing.UpdatedBy = User.Identity!.Name!;
                existing.UpdatedAt = DateTime.UtcNow;
            }
        }

        private static string? Validate(EmailSettingsRequest request, bool isNew)
        {
            if (request.CompanyId <= 0) return "A valid company is required.";
            if (string.IsNullOrWhiteSpace(request.EmailName)
                || string.IsNullOrWhiteSpace(request.FromName)
                || string.IsNullOrWhiteSpace(request.FromEmail)
                || string.IsNullOrWhiteSpace(request.SmtpHost)
                || string.IsNullOrWhiteSpace(request.SmtpUsername))
                return "Complete all required email and SMTP fields.";
            if (!IsValidEmail(request.FromEmail)
                || (!string.IsNullOrWhiteSpace(request.ReplyToEmail) && !IsValidEmail(request.ReplyToEmail)))
                return "Enter valid sender and reply-to email addresses.";
            if (request.SmtpPort is < 1 or > 65535)
                return "SMTP port must be between 1 and 65535.";
            if (isNew && string.IsNullOrWhiteSpace(request.SmtpPassword))
                return "An SMTP password is required.";
            if (request.IsDefault && !request.IsActive)
                return "Only active email settings can be the default.";
            if (!IsValidEncryption(request.SmtpEncryption))
                return "SMTP encryption must be SSL, TLS, or None.";
            if (request.EnableIncomingEmail)
            {
                if (string.IsNullOrWhiteSpace(request.ImapHost)
                    || string.IsNullOrWhiteSpace(request.ImapUsername)
                    || request.ImapPort is < 1 or > 65535)
                    return "Complete the required IMAP fields when incoming email is enabled.";
                if (isNew && string.IsNullOrWhiteSpace(request.ImapPassword))
                    return "An IMAP password is required when incoming email is enabled.";
                if (!IsValidEncryption(request.ImapEncryption))
                    return "IMAP encryption must be SSL, TLS, or None.";
            }
            return null;
        }

        private static bool IsValidEmail(string email)
        {
            try
            {
                return new MailAddress(email).Address == email.Trim();
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static bool IsValidEncryption(string? encryption) =>
            encryption is "SSL" or "TLS" or "None";

        private static void ApplyRequest(EmailSettings entity, EmailSettingsRequest request)
        {
            entity.Company_Id = request.CompanyId;
            entity.Email_Name = request.EmailName.Trim();
            entity.From_Name = request.FromName.Trim();
            entity.From_Email = request.FromEmail.Trim();
            entity.ReplyTo_Name = NullIfWhiteSpace(request.ReplyToName);
            entity.ReplyTo_Email = NullIfWhiteSpace(request.ReplyToEmail);
            entity.SMTP_Host = request.SmtpHost.Trim();
            entity.SMTP_Port = request.SmtpPort;
            entity.SMTP_Username = request.SmtpUsername.Trim();
            entity.SMTP_Encryption = request.SmtpEncryption;
            entity.IMAP_Host = NullIfWhiteSpace(request.ImapHost);
            entity.IMAP_Port = request.ImapPort;
            entity.IMAP_Username = NullIfWhiteSpace(request.ImapUsername);
            entity.IMAP_Encryption = request.EnableIncomingEmail ? request.ImapEncryption : null;
            entity.EnableOutgoingEmail = request.EnableOutgoingEmail;
            entity.EnableIncomingEmail = request.EnableIncomingEmail;
            entity.IsDefault = request.IsDefault;
            entity.IsActive = request.IsActive;
        }

        private static string? NullIfWhiteSpace(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static EmailSettingsResponse ToResponse(EmailSettings entity) => new()
        {
            Id = entity.Id,
            EmailSettingsId = entity.EmailSettingsId,
            CompanyId = entity.Company_Id,
            EmailName = entity.Email_Name,
            FromName = entity.From_Name,
            FromEmail = entity.From_Email,
            ReplyToName = entity.ReplyTo_Name,
            ReplyToEmail = entity.ReplyTo_Email,
            SmtpHost = entity.SMTP_Host,
            SmtpPort = entity.SMTP_Port,
            SmtpUsername = entity.SMTP_Username,
            HasSmtpPassword = !string.IsNullOrWhiteSpace(entity.SMTP_Password),
            SmtpEncryption = entity.SMTP_Encryption,
            ImapHost = entity.IMAP_Host,
            ImapPort = entity.IMAP_Port,
            ImapUsername = entity.IMAP_Username,
            HasImapPassword = !string.IsNullOrWhiteSpace(entity.IMAP_Password),
            ImapEncryption = entity.IMAP_Encryption,
            EnableOutgoingEmail = entity.EnableOutgoingEmail,
            EnableIncomingEmail = entity.EnableIncomingEmail,
            IsDefault = entity.IsDefault,
            IsActive = entity.IsActive,
            CreatedBy = entity.CreatedBy,
            CreatedAt = entity.CreatedAt,
            UpdatedBy = entity.UpdatedBy,
            UpdatedAt = entity.UpdatedAt
        };
    }

    public class EmailSettingsRequest
    {
        [Range(1, int.MaxValue)]
        public int CompanyId { get; set; }

        [Required, StringLength(100)]
        public string EmailName { get; set; } = string.Empty;

        [Required, StringLength(150)]
        public string FromName { get; set; } = string.Empty;

        [Required, EmailAddress, StringLength(250)]
        public string FromEmail { get; set; } = string.Empty;

        [StringLength(150)]
        public string? ReplyToName { get; set; }

        [EmailAddress, StringLength(250)]
        public string? ReplyToEmail { get; set; }

        [Required, StringLength(250)]
        public string SmtpHost { get; set; } = string.Empty;

        [Range(1, 65535)]
        public int SmtpPort { get; set; } = 465;

        [Required, StringLength(250)]
        public string SmtpUsername { get; set; } = string.Empty;

        public string? SmtpPassword { get; set; }

        [Required, StringLength(20)]
        public string SmtpEncryption { get; set; } = "SSL";

        [StringLength(250)]
        public string? ImapHost { get; set; }

        [Range(1, 65535)]
        public int? ImapPort { get; set; } = 993;

        [StringLength(250)]
        public string? ImapUsername { get; set; }

        public string? ImapPassword { get; set; }

        [StringLength(20)]
        public string? ImapEncryption { get; set; } = "SSL";
        public bool EnableOutgoingEmail { get; set; } = true;
        public bool EnableIncomingEmail { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class EmailSettingsResponse
    {
        public int Id { get; set; }
        public Guid EmailSettingsId { get; set; }
        public int CompanyId { get; set; }
        public string EmailName { get; set; } = string.Empty;
        public string FromName { get; set; } = string.Empty;
        public string FromEmail { get; set; } = string.Empty;
        public string? ReplyToName { get; set; }
        public string? ReplyToEmail { get; set; }
        public string SmtpHost { get; set; } = string.Empty;
        public int SmtpPort { get; set; }
        public string SmtpUsername { get; set; } = string.Empty;
        public bool HasSmtpPassword { get; set; }
        public string SmtpEncryption { get; set; } = string.Empty;
        public string? ImapHost { get; set; }
        public int? ImapPort { get; set; }
        public string? ImapUsername { get; set; }
        public bool HasImapPassword { get; set; }
        public string? ImapEncryption { get; set; }
        public bool EnableOutgoingEmail { get; set; }
        public bool EnableIncomingEmail { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public DateTime? CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
