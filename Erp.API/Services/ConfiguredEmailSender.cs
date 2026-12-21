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

public interface IConfiguredEmailSender
{
    Task SendAsync(
        int companyId,
        string toEmail,
        IReadOnlyCollection<string> ccEmails,
        string subject,
        string body,
        byte[] pdf,
        string fileName);
}

public sealed class ConfiguredEmailSender(
    AppDBContext db,
    IDataProtectionProvider protectionProvider) : IConfiguredEmailSender
{
    private readonly IDataProtector _protector =
        protectionProvider.CreateProtector(EmailSettingsProtection.Purpose);

    public async Task SendAsync(
        int companyId,
        string toEmail,
        IReadOnlyCollection<string> ccEmails,
        string subject,
        string body,
        byte[] pdf,
        string fileName)
    {
        var accounts = await db.EmailSettings.AsNoTracking()
            .Where(settings => settings.Company_Id == companyId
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

            await smtp.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            throw new EmailDeliveryException(
                "SMTP delivery failed.",
                ex);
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
