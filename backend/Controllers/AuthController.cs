using System.Security.Claims;
using System.Security.Cryptography;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using HrManagement.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(
    HrDataStore store,
    EmailOtpService emailOtpService,
    TokenService tokenService,
    ILogger<AuthController> logger) : ControllerBase
{
    private const int MaxOtpAttempts = 5;
    private static readonly string[] ForbiddenSignupFields = ["role", "roleid", "permissions", "permission", "isactive", "isverified"];

    [HttpPost("signup")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<IActionResult> Signup([FromBody] SignupRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        // Explicitly reject any client-supplied role/roleId/permission fields on public signup.
        if (request.AdditionalProperties is not null)
        {
            var blocked = request.AdditionalProperties.Keys
                .FirstOrDefault(k => ForbiddenSignupFields.Contains(k, StringComparer.OrdinalIgnoreCase));
            if (blocked is not null)
            {
                store.LogAudit(
                    null,
                    request.Email,
                    "Anonymous",
                    "auth.signup.rejected_privilege_field",
                    "Auth",
                    "User",
                    null,
                    null,
                    new { field = blocked },
                    GetClientIp(),
                    GetUserAgent(),
                    "Blocked public signup attempt containing restricted role/permission field.");

                return BadRequest(new
                {
                    code = "FORBIDDEN_SIGNUP_FIELD",
                    message = $"Field '{blocked}' is not allowed during public registration. All public accounts are assigned the Employee role."
                });
            }
        }

        var existing = store.FindUserByEmail(request.Email);
        if (existing is not null)
        {
            return Conflict(new
            {
                code = "USER_EXISTS",
                message = "An account with this email already exists. Please sign in instead."
            });
        }

        var passwordHash = PasswordHasher.Hash(request.Password);
        // Always assign Employee role on public registration.
        var user = store.CreateUser(request.FullName, request.Email, passwordHash, UserRole.Employee);

        store.LogAudit(
            user.Id,
            user.Email,
            user.Role.ToString(),
            "auth.signup",
            "Auth",
            "User",
            user.Id.ToString(),
            null,
            new { user.Id, user.FullName, user.Email, Role = user.Role.ToString() },
            GetClientIp(),
            GetUserAgent(),
            "Public user registered with Employee role.");

        var otpCode = GenerateOtpCode();
        store.SaveOtp(user.Email, user.Role, PasswordHasher.Hash(otpCode), DateTime.UtcNow.AddMinutes(10));

        try
        {
            await emailOtpService.SendOtpAsync(user.Email, user.FullName, otpCode, user.Role);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send signup OTP email to {Email}", user.Email);
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                code = "SMTP_ERROR",
                message = "Unable to send verification email right now. Please try again later."
            });
        }

        return Ok(new OtpChallengeResponse
        {
            RequiresOtp = true,
            Email = user.Email,
            Role = user.Role,
            Message = $"Verification OTP sent to {user.Email} via Gmail SMTP."
        });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var user = store.FindUserByEmail(request.Email);
        if (user is null)
        {
            store.LogAudit(
                null,
                request.Email,
                "Anonymous",
                "auth.login.failed",
                "Auth",
                "User",
                null,
                null,
                null,
                GetClientIp(),
                GetUserAgent(),
                "Account not found.");

            return NotFound(new
            {
                code = "USER_NOT_FOUND",
                message = "No account found with this email in the database. Please sign up first."
            });
        }

        if (!user.IsActive)
        {
            store.LogAudit(
                user.Id,
                user.Email,
                user.Role.ToString(),
                "auth.login.blocked_inactive",
                "Auth",
                "User",
                user.Id.ToString(),
                null,
                null,
                GetClientIp(),
                GetUserAgent(),
                "Inactive account attempted login.");

            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                code = "ACCOUNT_DEACTIVATED",
                message = "This account has been deactivated. Contact an administrator."
            });
        }

        if (user.LockoutUntilUtc.HasValue && user.LockoutUntilUtc.Value > DateTime.UtcNow)
        {
            var minutesLeft = Math.Max(1, (int)Math.Ceiling((user.LockoutUntilUtc.Value - DateTime.UtcNow).TotalMinutes));
            return StatusCode(StatusCodes.Status429TooManyRequests, new
            {
                code = "ACCOUNT_LOCKED",
                message = $"Account temporarily locked due to repeated failed attempts. Try again in {minutesLeft} minute(s)."
            });
        }

        if (request.Role.HasValue && user.Role != request.Role.Value)
        {
            return BadRequest(new
            {
                code = "ROLE_MISMATCH",
                message = $"This email is registered as {store.GetRoleDisplayName(user.Role)}. Select the correct role to sign in."
            });
        }

        if (!PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            store.RecordFailedLogin(user.Id);
            store.LogAudit(
                user.Id,
                user.Email,
                user.Role.ToString(),
                "auth.login.failed",
                "Auth",
                "User",
                user.Id.ToString(),
                null,
                null,
                GetClientIp(),
                GetUserAgent(),
                "Invalid password.");

            return Unauthorized(new
            {
                code = "INVALID_CREDENTIALS",
                message = "Incorrect email or password."
            });
        }

        store.ResetFailedLogins(user.Id);

        var otpCode = GenerateOtpCode();
        store.SaveOtp(user.Email, user.Role, PasswordHasher.Hash(otpCode), DateTime.UtcNow.AddMinutes(10));

        try
        {
            await emailOtpService.SendOtpAsync(user.Email, user.FullName, otpCode, user.Role);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send login OTP email to {Email}", user.Email);
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                code = "SMTP_ERROR",
                message = "Unable to send verification email right now. Please try again later."
            });
        }

        return Ok(new OtpChallengeResponse
        {
            RequiresOtp = true,
            Email = user.Email,
            Role = user.Role,
            Message = $"A 6-digit OTP has been sent to {user.Email}."
        });
    }

    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public IActionResult VerifyOtp([FromBody] VerifyOtpRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var user = store.FindUserByEmail(request.Email);
        if (user is null)
        {
            return NotFound(new { code = "USER_NOT_FOUND", message = "User not found." });
        }

        if (!user.IsActive)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                code = "ACCOUNT_DEACTIVATED",
                message = "This account has been deactivated."
            });
        }

        var otpRecord = store.GetOtp(request.Email);
        if (otpRecord is null || otpRecord.ExpiresAtUtc < DateTime.UtcNow)
        {
            return BadRequest(new { code = "OTP_EXPIRED", message = "OTP has expired. Please request a new code." });
        }

        if (otpRecord.AttemptCount >= MaxOtpAttempts)
        {
            store.DeleteOtp(request.Email);
            return StatusCode(StatusCodes.Status429TooManyRequests, new
            {
                code = "OTP_MAX_ATTEMPTS",
                message = "Too many invalid OTP attempts. Please request a new verification code."
            });
        }

        if (!PasswordHasher.Verify(request.Otp.Trim(), otpRecord.OtpHash))
        {
            var attempts = store.IncrementOtpAttempts(request.Email);
            if (attempts >= MaxOtpAttempts)
            {
                store.DeleteOtp(request.Email);
                return StatusCode(StatusCodes.Status429TooManyRequests, new
                {
                    code = "OTP_MAX_ATTEMPTS",
                    message = "Too many invalid OTP attempts. Please request a new verification code."
                });
            }

            return Unauthorized(new { code = "INVALID_OTP", message = "Invalid OTP code. Please check your email and try again." });
        }

        store.MarkUserVerified(user.Id);
        store.DeleteOtp(user.Email);

        var (accessToken, accessExp) = tokenService.CreateAccessToken(user);
        var (rawRefresh, refreshHash, refreshExp) = tokenService.CreateRefreshToken();
        store.CreateRefreshToken(user.Id, refreshHash, refreshExp, ipAddress: GetClientIp(), userAgent: GetUserAgent());

        store.LogAudit(
            user.Id,
            user.Email,
            user.Role.ToString(),
            "auth.login.success",
            "Auth",
            "User",
            user.Id.ToString(),
            null,
            null,
            GetClientIp(),
            GetUserAgent(),
            "User verified OTP and started session.");

        return Ok(new AuthSessionResponse
        {
            Token = accessToken,
            RefreshToken = rawRefresh,
            AccessTokenExpiresAtUtc = accessExp,
            RefreshTokenExpiresAtUtc = refreshExp,
            User = store.BuildUserProfile(user)
        });
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public IActionResult Refresh([FromBody] RefreshTokenRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var incomingHash = TokenService.HashRefreshToken(request.RefreshToken);
        var record = store.GetRefreshTokenByHash(incomingHash);
        if (record is null)
        {
            return Unauthorized(new { code = "INVALID_REFRESH_TOKEN", message = "Refresh token is invalid." });
        }

        // Reuse detection: if an already-revoked token is replayed, revoke the whole token family.
        if (record.RevokedAtUtc.HasValue)
        {
            store.RevokeTokenFamily(record.FamilyId);
            store.LogAudit(
                record.UserId,
                "unknown",
                "unknown",
                "auth.token.reuse_detected",
                "Auth",
                "RefreshToken",
                record.Id.ToString(),
                null,
                new { record.FamilyId },
                GetClientIp(),
                GetUserAgent(),
                "Revoked refresh token reused; entire token family revoked.");

            return Unauthorized(new { code = "REFRESH_TOKEN_REUSED", message = "Session revoked for security. Please sign in again." });
        }

        if (record.ExpiresAtUtc < DateTime.UtcNow)
        {
            store.RevokeRefreshToken(incomingHash);
            return Unauthorized(new { code = "REFRESH_TOKEN_EXPIRED", message = "Refresh token expired. Please sign in again." });
        }

        var user = store.FindUserById(record.UserId);
        if (user is null || !user.IsActive)
        {
            store.RevokeTokenFamily(record.FamilyId);
            return Unauthorized(new { code = "ACCOUNT_DEACTIVATED", message = "Account is inactive. Please contact an administrator." });
        }

        var (newRawRefresh, newRefreshHash, newRefreshExp) = tokenService.CreateRefreshToken();
        var rotated = store.RevokeRefreshToken(incomingHash, newRefreshHash);
        if (!rotated)
        {
            store.RevokeTokenFamily(record.FamilyId);
            return Unauthorized(new { code = "REFRESH_CONFLICT", message = "Session token could not be rotated. Please sign in again." });
        }

        store.CreateRefreshToken(user.Id, newRefreshHash, newRefreshExp, record.FamilyId, GetClientIp(), GetUserAgent());
        var (newAccessToken, newAccessExp) = tokenService.CreateAccessToken(user);

        return Ok(new AuthSessionResponse
        {
            Token = newAccessToken,
            RefreshToken = newRawRefresh,
            AccessTokenExpiresAtUtc = newAccessExp,
            RefreshTokenExpiresAtUtc = newRefreshExp,
            User = store.BuildUserProfile(user)
        });
    }

    [HttpPost("logout")]
    [Authorize]
    public IActionResult Logout([FromBody] LogoutRequest? request)
    {
        var userId = GetCurrentUserId();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "unknown";
        var role = User.FindFirstValue(ClaimTypes.Role) ?? "unknown";

        if (request?.RevokeAllSessions == true && userId.HasValue)
        {
            store.RevokeAllUserRefreshTokens(userId.Value);
        }
        else if (!string.IsNullOrWhiteSpace(request?.RefreshToken))
        {
            var hash = TokenService.HashRefreshToken(request.RefreshToken);
            store.RevokeRefreshToken(hash);
        }

        store.LogAudit(
            userId,
            email,
            role,
            "auth.logout",
            "Auth",
            "User",
            userId?.ToString(),
            null,
            new { revokeAll = request?.RevokeAllSessions == true },
            GetClientIp(),
            GetUserAgent(),
            "User logged out.");

        return Ok(new { message = "Signed out successfully." });
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var user = store.FindUserByEmail(request.Email);
        if (user is null)
        {
            return NotFound(new { code = "USER_NOT_FOUND", message = "No account found with this email." });
        }

        if (!user.IsActive)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                code = "ACCOUNT_DEACTIVATED",
                message = "This account has been deactivated."
            });
        }

        var otpCode = GenerateOtpCode();
        store.SaveOtp(user.Email, user.Role, PasswordHasher.Hash(otpCode), DateTime.UtcNow.AddMinutes(10));

        try
        {
            await emailOtpService.SendOtpAsync(user.Email, user.FullName, otpCode, user.Role);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to resend OTP email to {Email}", user.Email);
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                code = "SMTP_ERROR",
                message = "Unable to resend verification email right now. Please try again later."
            });
        }

        return Ok(new OtpChallengeResponse
        {
            RequiresOtp = true,
            Email = user.Email,
            Role = user.Role,
            Message = $"A new 6-digit OTP was sent to {user.Email}."
        });
    }

    [HttpGet("me")]
    [Authorize]
    public ActionResult<UserProfileViewModel> Me()
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue) return Unauthorized();

        var user = store.FindUserById(userId.Value);
        if (user is null || !user.IsActive) return Unauthorized();

        return Ok(store.BuildUserProfile(user));
    }

    private int? GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : null;
    }

    private string? GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? GetUserAgent() => Request.Headers.UserAgent.ToString();

    private static string GenerateOtpCode()
    {
        return RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();
    }
}
