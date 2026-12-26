using HrManagement.Backend.Services;
using Xunit;

namespace HrManagement.Tests.Security;

public class PasswordHasherTests
{
    [Fact]
    public void HashAndVerify_AcceptsCorrectPassword_RejectsWrongPassword()
    {
        var hash = PasswordHasher.Hash("StrongP@ssword!123");

        Assert.True(PasswordHasher.Verify("StrongP@ssword!123", hash));
        Assert.False(PasswordHasher.Verify("WrongP@ssword!123", hash));
        Assert.False(PasswordHasher.Verify("", hash));
    }

    [Fact]
    public void Hash_UsesUniqueRandomSaltPerCall()
    {
        var hash1 = PasswordHasher.Hash("SamePassword123!");
        var hash2 = PasswordHasher.Hash("SamePassword123!");

        Assert.NotEqual(hash1, hash2);
        Assert.True(PasswordHasher.Verify("SamePassword123!", hash1));
        Assert.True(PasswordHasher.Verify("SamePassword123!", hash2));
    }
}

