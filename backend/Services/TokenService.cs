using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace HrManagement.Backend.Services;

public class JwtHeader
{
    [JsonPropertyName("alg")]
    public string Alg { get; set; } = "HS256";

    [JsonPropertyName("typ")]
    public string Typ { get; set; } = "JWT";
}

public class TokenPayload
{
    [JsonPropertyName("sub")]
    public string Sub { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("empId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EmployeeId { get; set; }

    [JsonPropertyName("deptId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DepartmentId { get; set; }

    [JsonPropertyName("jti")]
    public string Jti { get; set; } = string.Empty;

    [JsonPropertyName("iss")]
    public string Issuer { get; set; } = string.Empty;

    [JsonPropertyName("aud")]
    public string Audience { get; set; } = string.Empty;

    [JsonPropertyName("iat")]
    public long IssuedAtUnix { get; set; }

    [JsonPropertyName("exp")]
    public long ExpUtcUnix { get; set; }

    [JsonIgnore]
    public int UserId => int.TryParse(Sub, out var id) ? id : 0;
}

public class TokenService(IOptions<AuthSettings> options)
{
    private readonly AuthSettings _settings = options.Value;
    private static readonly string HeaderPart = Base64UrlEncode(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new JwtHeader()))
    );

    public (string AccessToken, DateTime ExpiresAtUtc) CreateAccessToken(AppUser user)
    {
        var now = DateTimeOffset.UtcNow;
        var minutes =
            _settings.AccessTokenExpirationMinutes > 0
                ? _settings.AccessTokenExpirationMinutes
                : Math.Max(15, _settings.TokenExpirationHours * 60);
        var expiresAt = now.AddMinutes(minutes);

        var payload = new TokenPayload
        {
            Sub = user.Id.ToString(),
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role.ToString(),
            EmployeeId = user.EmployeeId,
            DepartmentId = user.DepartmentId,
            Jti = Guid.NewGuid().ToString("N"),
            Issuer = string.IsNullOrWhiteSpace(_settings.Issuer)
                ? "PeoplePulseHR"
                : _settings.Issuer,
            Audience = string.IsNullOrWhiteSpace(_settings.Audience)
                ? "PeoplePulseHR.Client"
                : _settings.Audience,
            IssuedAtUnix = now.ToUnixTimeSeconds(),
            ExpUtcUnix = expiresAt.ToUnixTimeSeconds(),
        };

        var payloadBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        var payloadPart = Base64UrlEncode(payloadBytes);
        var signingInput = $"{HeaderPart}.{payloadPart}";
        var signaturePart = ComputeSignature(signingInput);
        return ($"{signingInput}.{signaturePart}", expiresAt.UtcDateTime);
    }

    public (string RawToken, string TokenHash, DateTime ExpiresAtUtc) CreateRefreshToken()
    {
        var rawBytes = RandomNumberGenerator.GetBytes(64);
        var rawToken = Base64UrlEncode(rawBytes);
        var tokenHash = HashRefreshToken(rawToken);
        var days =
            _settings.RefreshTokenExpirationDays > 0 ? _settings.RefreshTokenExpirationDays : 14;
        var expiresAtUtc = DateTime.UtcNow.AddDays(days);
        return (rawToken, tokenHash, expiresAtUtc);
    }

    public static string HashRefreshToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(bytes);
    }

    public TokenPayload? ValidateToken(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3)
            return null;

        try
        {
            var headerJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[0]));
            var header = JsonSerializer.Deserialize<JwtHeader>(headerJson);
            if (header is null || !string.Equals(header.Alg, "HS256", StringComparison.Ordinal))
            {
                return null;
            }

            var signingInput = $"{parts[0]}.{parts[1]}";
            var expectedSignature = ComputeSignature(signingInput);
            var actualBytes = Encoding.UTF8.GetBytes(parts[2]);
            var expectedBytes = Encoding.UTF8.GetBytes(expectedSignature);

            if (!CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes))
            {
                return null;
            }

            var json = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
            var payload = JsonSerializer.Deserialize<TokenPayload>(json);
            if (payload is null || payload.UserId <= 0)
                return null;

            var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (payload.ExpUtcUnix < nowUnix)
            {
                return null;
            }

            var expectedIssuer = string.IsNullOrWhiteSpace(_settings.Issuer)
                ? "PeoplePulseHR"
                : _settings.Issuer;
            var expectedAudience = string.IsNullOrWhiteSpace(_settings.Audience)
                ? "PeoplePulseHR.Client"
                : _settings.Audience;
            if (
                !string.IsNullOrWhiteSpace(payload.Issuer)
                && !string.Equals(payload.Issuer, expectedIssuer, StringComparison.Ordinal)
            )
            {
                return null;
            }
            if (
                !string.IsNullOrWhiteSpace(payload.Audience)
                && !string.Equals(payload.Audience, expectedAudience, StringComparison.Ordinal)
            )
            {
                return null;
            }

            return payload;
        }
        catch
        {
            return null;
        }
    }

    private string ComputeSignature(string data)
    {
        if (string.IsNullOrWhiteSpace(_settings.SigningKey) || _settings.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Auth:SigningKey must be configured and at least 32 characters long."
            );
        }

        var keyBytes = Encoding.UTF8.GetBytes(_settings.SigningKey);
        using var hmac = new HMACSHA256(keyBytes);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Base64UrlEncode(hash);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2:
                padded += "==";
                break;
            case 3:
                padded += "=";
                break;
        }
        return Convert.FromBase64String(padded);
    }
}

public class BearerTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    TokenService tokenService,
    HrDataStore store
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "HrBearer";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var header = headerValues.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var token = header["Bearer ".Length..].Trim();
        var payload = tokenService.ValidateToken(token);
        if (payload is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid or expired access token."));
        }

        // Verify user still exists and is active so deactivated accounts lose access immediately.
        var user = store.FindUserById(payload.UserId);
        if (user is null || !user.IsActive)
        {
            return Task.FromResult(
                AuthenticateResult.Fail("Account is inactive or no longer exists.")
            );
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("jti", payload.Jti),
        };

        if (user.EmployeeId.HasValue)
        {
            claims.Add(new Claim("empId", user.EmployeeId.Value.ToString()));
        }
        if (user.DepartmentId.HasValue)
        {
            claims.Add(new Claim("deptId", user.DepartmentId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
