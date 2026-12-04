using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Infrastructure.Data;
using MindCare.Infrastructure.Security;
using Moq;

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

    [Fact]
    public async Task AuditInterceptor_CapturesAuthenticatedActorId()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(u => u.UserId).Returns("counselor-42");

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AuditSaveChangesInterceptor(currentUser.Object))
            .Options;

        await using var db = new ApplicationDbContext(options);
        db.Schools.Add(new School { Name = "Audit Test School", City = "Pune" });
        await db.SaveChangesAsync();

        var log = await db.AuditLogs.SingleAsync();
        Assert.Equal("counselor-42", log.UserId);
        Assert.Equal("School", log.EntityName);
        Assert.Equal("Added", log.Action);
    }
}
