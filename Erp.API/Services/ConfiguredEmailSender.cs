using System.Security.Cryptography;
using Erp.Domain.Model.Account;
using Erp.Repository.Data;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace Erp.API.Services;

public static class EmailSettingsProtection
{
    public const string Purpose = "GarmentPrintingERP.EmailSettings.v1";
}

public sealed class EmailAccountConfigurationException(string message) : Exception(message)
{
}

public sealed class EmailDeliveryException(string message, Exception innerException)
    : Exception(message, innerException)
{
}

public sealed class EmailLogException(string message, Exception innerException)
    : Exception(message, innerException)
{
}

public sealed record EmailDocumentReference(int CompanyId, string DocumentType, Guid DocumentId, string DocumentNumber, string CreatedBy);

public interface IConfiguredEmailSender
{
    Task SendAsync(
        EmailDocumentReference document,
        string toEmail,
        IReadOnlyCollection<string> ccEmails,
        string subject,
        string body,
        byte[] pdf,
        string fileName);
}

public sealed class ConfiguredEmailSender(
    AppDBContext db,
    IDataProtectionProvider protectionProvider,
    ILogger<ConfiguredEmailSender> logger) : IConfiguredEmailSender
{
    private readonly IDataProtector _protector =
        protectionProvider.CreateProtector(EmailSettingsProtection.Purpose);

    public async Task SendAsync(
        EmailDocumentReference document,
        string toEmail,
        IReadOnlyCollection<string> ccEmails,
        string subject,
        string body,
        byte[] pdf,
        string fileName)
    {
        var accounts = await db.EmailSettings.AsNoTracking()
            .Where(settings => settings.Company_Id == document.CompanyId
                && settings.IsActive
                && settings.DeletedAt == null
                && settings.EnableOutgoingEmail)
            .ToListAsync();
        var defaults = accounts.Where(settings => settings.IsDefault).ToList();
        var account = defaults.Count == 1
            ? defaults[0]
            : defaults.Count == 0 && accounts.Count == 1
                ? accounts[0]
                : null;

        if (account == null)
            throw new EmailAccountConfigurationException(
                accounts.Count == 0
                    ? "Configure an active outgoing email account in Email Configuration."
                    : "Set one active outgoing email account as the default in Email Configuration.");

        var log = new EmailLog
        {
            Email_Id = Guid.NewGuid(),
            Company_Id = document.CompanyId,
            Document_Type = document.DocumentType,
            Document_Id = document.DocumentId,
            Document_Number = document.DocumentNumber,
            From_Email = account.From_Email,
            To_Email = toEmail,
            CC_Email = ccEmails.Count == 0 ? null : string.Join(",", ccEmails),
            Subject = subject,
            Email_Body = body,
            IsBodyHtml = false,
            Attachment_Name = fileName,
            Email_Status = "Pending",
            CreatedBy = document.CreatedBy,
            CreatedAt = DateTime.UtcNow
        };
        db.EmailLogs.Add(log);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to create email log for {DocumentType} {DocumentId}.",
                document.DocumentType, document.DocumentId);
            throw new EmailLogException("Unable to save the email log. The email was not sent.", ex);
        }

        try
        {
            await DeliverAsync(account, toEmail, ccEmails, subject, body, pdf, fileName);
        }
        catch (Exception ex)
        {
            log.Email_Status = "Failed";
            log.Error_Message = ex is EmailAccountConfigurationException ? ex.Message : "Email delivery could not be confirmed.";
            log.UpdatedBy = document.CreatedBy;
            log.UpdatedAt = DateTime.UtcNow;
            try
            {
                await db.SaveChangesAsync();
            }
            catch (Exception logError)
            {
                logger.LogError(logError, "Unable to update failed email log {EmailId}; delivery also failed: {ErrorType}.",
                    log.Email_Id, ex.GetType().Name);
                throw new EmailLogException("Email delivery and email log update failed. Check the email log before retrying.", logError);
            }
            throw;
        }

        log.Email_Status = "Sent";
        log.SentAt = DateTime.UtcNow;
        log.UpdatedBy = document.CreatedBy;
        log.UpdatedAt = log.SentAt;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Email {EmailId} was accepted by SMTP but its log could not be updated.", log.Email_Id);
            throw new EmailLogException("Email was accepted by the mail server, but its log could not be updated. Do not send it again.", ex);
        }
    }

    private async Task DeliverAsync(EmailSettings account, string toEmail, IReadOnlyCollection<string> ccEmails,
        string subject, string body, byte[] pdf, string fileName)
    {
        string password;
        try
        {
            password = _protector.Unprotect(account.SMTP_Password);
        }
        catch (CryptographicException)
        {
            throw new EmailAccountConfigurationException(
                "The saved SMTP password cannot be decrypted. Re-enter it in Email Configuration.");
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(account.From_Name, account.From_Email));
        message.To.Add(MailboxAddress.Parse(toEmail));
        foreach (var address in ccEmails)
            message.Cc.Add(MailboxAddress.Parse(address));
        if (!string.IsNullOrWhiteSpace(account.ReplyTo_Email))
            message.ReplyTo.Add(new MailboxAddress(account.ReplyTo_Name ?? string.Empty, account.ReplyTo_Email));
        message.Subject = subject;

        var bodyBuilder = new BodyBuilder { TextBody = body };
        bodyBuilder.Attachments.Add(fileName, pdf, ContentType.Parse("application/pdf"));
        message.Body = bodyBuilder.ToMessageBody();


        var secureSocketOptions = GetSecureSocketOptions(
            account.SMTP_Encryption,
            account.SMTP_Port);

        using var smtp = new SmtpClient
        {
            Timeout = 30000
        };

        try
        {
            await smtp.ConnectAsync(
                account.SMTP_Host,
                account.SMTP_Port,
                secureSocketOptions);

            await smtp.AuthenticateAsync(
                account.SMTP_Username,
                password);

            await smtp.SendAsync(message);
        }
        catch (Exception ex)
        {
            throw new EmailDeliveryException(
                "SMTP delivery failed.",
                ex);
        }

        try
        {
            await smtp.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMTP disconnect failed after the message was accepted.");
        }
    }

    private static SecureSocketOptions GetSecureSocketOptions(
        string? encryption,
        int port)
    {
        var mode = encryption?.Trim().ToUpperInvariant();

        return mode switch
        {
            // Port 465 - Implicit SSL/TLS
            "SSL" or "SSL/TLS" or "SSLONCONNECT"
                => SecureSocketOptions.SslOnConnect,

            // Port 587 - STARTTLS
            "TLS" or "STARTTLS"
                => SecureSocketOptions.StartTls,

            // Optional STARTTLS
            "STARTTLSWHENAVAILABLE"
                => SecureSocketOptions.StartTlsWhenAvailable,

            // No encryption
            "NONE"
                => SecureSocketOptions.None,

            _ => throw new EmailAccountConfigurationException(
                $"Invalid SMTP encryption '{encryption}'. " +
                "Supported values: SSL, STARTTLS, NONE.")
        };
    }

}
