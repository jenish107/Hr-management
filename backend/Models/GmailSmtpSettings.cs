namespace HrManagement.Backend.Models;

public class GmailSmtpSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public string SenderEmail { get; set; } = string.Empty;
    public string AppPassword { get; set; } = string.Empty;
    public string SenderName { get; set; } = "PeoplePulse HR";
}

public class AuthSettings
{
    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "PeoplePulseHR";
    public string Audience { get; set; } = "PeoplePulseHR.Client";
    public int AccessTokenExpirationMinutes { get; set; } = 60;
    public int RefreshTokenExpirationDays { get; set; } = 14;
    // Backward compatibility with older config files
    public int TokenExpirationHours { get; set; } = 12;
}
