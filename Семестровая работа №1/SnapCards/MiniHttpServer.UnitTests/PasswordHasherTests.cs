using MiniHttpServer.Services.Authentication;

namespace MiniHttpServer.UnitTests;

[TestClass]
public class PasswordHasherTests
{
    [TestMethod]
    public void HashPassword_CreatesValidHash()
    {
        string hash = PasswordHasher.HashPassword("Admin123!");
        
        Assert.StartsWith("PBKDF2$100000$", hash);
        Assert.IsTrue(PasswordHasher.VerifyPassword("Admin123!", hash));
    }

    [TestMethod]
    public void VerifyPassword_WrongPassword_ReturnsFalse()
    {
        string hash = PasswordHasher.HashPassword("Admin123!");

        Assert.IsFalse(PasswordHasher.VerifyPassword("Wrong123!", hash));
    }

    [TestMethod]
    public void HashPassword_SamePassword_CreatesDifferentHashes()
    {
        string firstHash = PasswordHasher.HashPassword("Admin123!");
        string secondHash = PasswordHasher.HashPassword("Admin123!");

        Assert.AreNotEqual(firstHash, secondHash);
    }

    [TestMethod]
    public void VerifyPassword_InvalidHash_ReturnsFalse()
    {
        Assert.IsFalse(PasswordHasher.VerifyPassword(
            "Admin123!",
            "invalid-hash"));
    }

    [TestMethod]
    public void VerifyPassword_SeedAdminHash_ReturnsTrue()
    {
        const string hash =
            "PBKDF2$100000$ABEiM0RVZneImaq7zN3u/w==$eDh9NKddpwgeM6+ZLeY3+1vk2zlCod7Gi7bOTnsEG7U=";

        Assert.IsTrue(PasswordHasher.VerifyPassword("Admin123!", hash));
    }

    [TestMethod]
    public void VerifyPassword_SeedUserHash_ReturnsTrue()
    {
        const string hash =
            "PBKDF2$100000$Dx4tPEtaaXiHlqW0w9Lh8A==$F8ThxJI+Bg51ipadmR4C2jpoRm+cfnmhpdvLO/QP+hE=";

        Assert.IsTrue(PasswordHasher.VerifyPassword("User123!", hash));
    }
}