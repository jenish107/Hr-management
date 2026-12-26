using HrManagement.Backend.Models;
using HrManagement.Backend.Services;
using Microsoft.Extensions.Options;
using Xunit;

namespace HrManagement.Tests.Security;

public class TokenServiceTests
{
    private static TokenService CreateService(string key = "unit-test-signing-key-at-least-32-characters-long!!")
    {
        return new TokenService(Options.Create(new AuthSettings
        {
            SigningKey = key,
            AccessTokenExpirationMinutes = 15,
            RefreshTokenExpirationDays = 14,
            Issuer = "PeoplePulseHR",
            Audience = "PeoplePulseHR.Client"
        }));
    }

    private static AppUser CreateUser(int id = 42, UserRole role = UserRole.Employee) => new()
    {
        Id = id,
        FullName = "Test User",
        Email = "test@example.com",
        Role = role,
        EmployeeId = 100,
        DepartmentId = 2,
        IsActive = true
    };

    [Fact]
    public void CreateAndValidateToken_RoundTripsValidClaims()
    {
        var service = CreateService();
        var (token, exp) = service.CreateAccessToken(CreateUser(7, UserRole.Manager));

        var payload = service.ValidateToken(token);

        Assert.NotNull(payload);
        Assert.Equal(7, payload.UserId);
        Assert.Equal("test@example.com", payload.Email);
        Assert.Equal("Manager", payload.Role);
        Assert.Equal(100, payload.EmployeeId);
        Assert.Equal(2, payload.DepartmentId);
        Assert.True(exp > DateTime.UtcNow);
    }

    [Fact]
    public void ValidateToken_RejectsTamperedSignature()
    {
        var service = CreateService();
        var (token, _) = service.CreateAccessToken(CreateUser());
        var tampered = token[..^2] + (token.EndsWith("AA") ? "BB" : "AA");

        Assert.Null(service.ValidateToken(tampered));
    }

    [Fact]
    public void ValidateToken_RejectsWrongSigningKey()
    {
        var issuer = CreateService("first-signing-key-with-more-than-32-characters!!");
        var verifier = CreateService("second-signing-key-with-more-than-32-characters!!");
        var (token, _) = issuer.CreateAccessToken(CreateUser());

        Assert.Null(verifier.ValidateToken(token));
    }

    [Fact]
    public void ValidateToken_RejectsMalformedToken()
    {
        var service = CreateService();
        Assert.Null(service.ValidateToken("not-a-jwt"));
        Assert.Null(service.ValidateToken("a.b.c"));
    }

    [Fact]
    public void CreateRefreshToken_ReturnsUniqueHashedTokens()
    {
        var service = CreateService();
        var first = service.CreateRefreshToken();
        var second = service.CreateRefreshToken();

        Assert.NotEqual(first.RawToken, second.RawToken);
        Assert.NotEqual(first.TokenHash, second.TokenHash);
        Assert.Equal(first.TokenHash, TokenService.HashRefreshToken(first.RawToken));
    }
}

