using System.Security.Claims;
using System.Security.Cryptography;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using HrManagement.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(
    HrDataStore store,
    EmailOtpService emailOtpService,
    TokenService tokenService) : ControllerBase
{
    [HttpPost("signup")]
    [AllowAnonymous]
    public async Task<IActionResult> Signup([FromBody] SignupRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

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
        var user = store.CreateUser(request.FullName, request.Email, passwordHash, request.Role);

        var otpCode = GenerateOtpCode();
        store.SaveOtp(user.Email, user.Role, PasswordHasher.Hash(otpCode), DateTime.UtcNow.AddMinutes(10));

        try
        {
            await emailOtpService.SendOtpAsync(user.Email, user.FullName, otpCode, user.Role);
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                code = "SMTP_ERROR",
                message = ex.Message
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
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var user = store.FindUserByEmail(request.Email);
        if (user is null)
        {
            return NotFound(new
            {
                code = "USER_NOT_FOUND",
                message = "No account found with this email in the database. Please sign up first."
            });
        }

        if (user.Role != request.Role)
        {
            return BadRequest(new
            {
                code = "ROLE_MISMATCH",
                message = $"This email is registered as {user.Role}. Switch role to {user.Role} to sign in."
            });
        }

        if (!PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Unauthorized(new
            {
                code = "INVALID_CREDENTIALS",
                message = "Incorrect email or password."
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
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                code = "SMTP_ERROR",
                message = ex.Message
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
    public IActionResult VerifyOtp([FromBody] VerifyOtpRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var user = store.FindUserByEmail(request.Email);
        if (user is null)
        {
            return NotFound(new { code = "USER_NOT_FOUND", message = "User not found." });
        }

        var otpRecord = store.GetOtp(request.Email);
        if (otpRecord is null || otpRecord.ExpiresAtUtc < DateTime.UtcNow)
        {
            return BadRequest(new { code = "OTP_EXPIRED", message = "OTP has expired. Please request a new code." });
        }

        if (!PasswordHasher.Verify(request.Otp.Trim(), otpRecord.OtpHash))
        {
            return Unauthorized(new { code = "INVALID_OTP", message = "Invalid OTP code. Please check your email and try again." });
        }

        store.MarkUserVerified(user.Id);
        store.DeleteOtp(user.Email);

        var token = tokenService.CreateToken(user);
        return Ok(new AuthSessionResponse
        {
            Token = token,
            User = new UserProfileViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role
            }
        });
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var user = store.FindUserByEmail(request.Email);
        if (user is null)
        {
            return NotFound(new { code = "USER_NOT_FOUND", message = "No account found with this email." });
        }

        var otpCode = GenerateOtpCode();
        store.SaveOtp(user.Email, user.Role, PasswordHasher.Hash(otpCode), DateTime.UtcNow.AddMinutes(10));

        try
        {
            await emailOtpService.SendOtpAsync(user.Email, user.FullName, otpCode, user.Role);
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                code = "SMTP_ERROR",
                message = ex.Message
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
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var fullName = User.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
        var email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        var roleStr = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);

        Enum.TryParse<UserRole>(roleStr, out var role);
        _ = int.TryParse(idStr, out var id);

        return Ok(new UserProfileViewModel
        {
            Id = id,
            FullName = fullName,
            Email = email,
            Role = role
        });
    }

    private static string GenerateOtpCode()
    {
        return RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();
    }
}

