using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public enum UserRole
{
    Employee = 0,
    TeamLeader = 1,
    Manager = 2,
    HR = 3,
    SuperAdmin = 4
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

    public bool IsActive { get; set; } = true;

    public int? EmployeeId { get; set; }

    public int? DepartmentId { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutUntilUtc { get; set; }

    public DateTime? LastLoginAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class OtpRecord
{
    [BsonId]
    public string Email { get; set; } = string.Empty;

    public string OtpHash { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    public int AttemptCount { get; set; }

    public DateTime ExpiresAtUtc { get; set; }
}

public class SignupRequest
{
    [Required, StringLength(80)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), StringLength(100)]
    public string Password { get; set; } = string.Empty;

    // Captures any unexpected fields (e.g., client-supplied role/roleId/permissions)
    // so the controller can explicitly reject privilege-escalation attempts.
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

public class LoginRequest
{
    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    // Optional for backward compatibility; validated against the user's actual stored role if provided.
    public UserRole? Role { get; set; }
}

public class VerifyOtpRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(6, MinimumLength = 6)]
    public string Otp { get; set; } = string.Empty;

    public UserRole? Role { get; set; }
}

public class ResendOtpRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    public UserRole? Role { get; set; }
}

public class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

public class LogoutRequest
{
    public string? RefreshToken { get; set; }
    public bool RevokeAllSessions { get; set; }
}

public class UserProfileViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string RoleDisplayName { get; set; } = string.Empty;
    public int? EmployeeId { get; set; }
    public int? DepartmentId { get; set; }
    public bool IsActive { get; set; } = true;
    public List<string> Permissions { get; set; } = [];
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
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiresAtUtc { get; set; }
    public DateTime RefreshTokenExpiresAtUtc { get; set; }
    public UserProfileViewModel User { get; set; } = new();
}
