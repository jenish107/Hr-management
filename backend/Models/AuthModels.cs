using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum UserRole
{
    Employee,
    HR
}

[BsonIgnoreExtraElements]
public class AppUser
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Employee;

    public bool IsVerified { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class OtpRecord
{
    [BsonId]
    public string Email { get; set; } = string.Empty;

    public string OtpHash { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
}

public class SignupRequest
{
    [Required, StringLength(80)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(6), StringLength(100)]
    public string Password { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Employee;
}

public class LoginRequest
{
    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Employee;
}

public class VerifyOtpRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(6, MinimumLength = 6)]
    public string Otp { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Employee;
}

public class ResendOtpRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Employee;
}

public class UserProfileViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
}

public class OtpChallengeResponse
{
    public bool RequiresOtp { get; set; } = true;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class AuthSessionResponse
{
    public string Token { get; set; } = string.Empty;
    public UserProfileViewModel User { get; set; } = new();
}

