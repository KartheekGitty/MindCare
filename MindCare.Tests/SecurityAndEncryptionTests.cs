using MindCare.Infrastructure.Security;

namespace MindCare.Tests;

public class SecurityAndEncryptionTests
{
    [Fact]
    public void AesEncryptionConverter_EncryptsAndDecryptsRoundTrip()
    {
        const string sensitiveNote = "Student reported exam anxiety and poor sleep.";

        var encrypted = AesEncryptionConverter.Encrypt(sensitiveNote);
        var decrypted = AesEncryptionConverter.Decrypt(encrypted);

        Assert.NotEqual(sensitiveNote, encrypted);
        Assert.Equal(sensitiveNote, decrypted);
    }

    [Fact]
    public void AesEncryptionConverter_ProducesDifferentCiphertextForSameInput()
    {
        const string name = "Aarav Sharma";

        var cipher1 = AesEncryptionConverter.Encrypt(name);
        var cipher2 = AesEncryptionConverter.Encrypt(name);

        // Random IV ensures identical plaintexts don't leak patterns
        Assert.NotEqual(cipher1, cipher2);
    }
}