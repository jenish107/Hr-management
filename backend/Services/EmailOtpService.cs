using System.Net;
using System.Net.Mail;
using HrManagement.Backend.Models;
using Microsoft.Extensions.Options;

namespace HrManagement.Backend.Services;

public class EmailOtpService(IOptions<GmailSmtpSettings> options)
{
    private readonly GmailSmtpSettings _smtp = options.Value;

    public async Task SendOtpAsync(string recipientEmail, string recipientName, string otpCode, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(_smtp.SenderEmail) || string.IsNullOrWhiteSpace(_smtp.AppPassword))
        {
            throw new InvalidOperationException(
                "Gmail SMTP is not configured. Set GmailSmtp:SenderEmail and GmailSmtp:AppPassword in backend/appsettings.json.");
        }

        using var client = new SmtpClient(_smtp.Host, _smtp.Port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_smtp.SenderEmail.Trim(), _smtp.AppPassword.Replace(" ", string.Empty))
        };

        var fromAddress = new MailAddress(_smtp.SenderEmail.Trim(), _smtp.SenderName);
        var toAddress = new MailAddress(recipientEmail.Trim(), recipientName);

        using var message = new MailMessage(fromAddress, toAddress)
        {
            Subject = $"{otpCode} is your PeoplePulse HR verification code",
            IsBodyHtml = true,
            Body = $"""
                <div style="font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; padding: 24px; background: #0d1117; color: #c9d1d9; border-radius: 12px; border: 1px solid #2a313c;">
                  <h2 style="margin: 0 0 8px; color: #ffffff;">PeoplePulse HR Verification</h2>
                  <p style="margin: 0 0 18px; color: #8b949e; font-size: 14px;">
                    Hello {WebUtility.HtmlEncode(recipientName)}, use the one-time code below to sign in as <strong>{role}</strong>:
                  </p>
                  <div style="font-size: 28px; font-weight: 700; letter-spacing: 6px; text-align: center; padding: 14px; background: #161b22; border: 1px solid #2a313c; border-radius: 8px; color: #ffffff;">
                    {otpCode}
                  </div>
                  <p style="margin: 18px 0 0; color: #8b949e; font-size: 12px;">
                    This code expires in 10 minutes. If you did not request this code, you can safely ignore this email.
                  </p>
                </div>
                """
        };

        await client.SendMailAsync(message);
    }
}

