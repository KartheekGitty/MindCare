using Microsoft.EntityFrameworkCore;
using MindCare.Application.Services;
using MindCare.Domain.Entities;
using MindCare.Infrastructure.Data;

namespace MindCare.Tests;

public class ConsentFlowTests
{
    [Fact]
    public async Task CheckInRequiresConsentFromLinkedGuardianAndLinkedStudent()
    {
        await using var db = CreateDb();
        var (child, guardian) = await AddLinkedAccountsAsync(db);
        var service = new ConsentService(db);

        await service.GrantGuardianConsentAsync(guardian.UserId!, child.Id);
        Assert.False(await service.HasActiveConsentAndAssentAsync(child.Id));

        await service.GrantChildAssentAsync(child.UserId!, child.Id);

        Assert.True(await service.HasActiveConsentAndAssentAsync(child.Id));
    }

    [Fact]
    public async Task StudentCannotAssentBeforeGuardianConsent()
    {
        await using var db = CreateDb();
        var (child, _) = await AddLinkedAccountsAsync(db);
        var service = new ConsentService(db);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.GrantChildAssentAsync(child.UserId!, child.Id));
        Assert.False(await service.HasActiveConsentAndAssentAsync(child.Id));
    }

    [Fact]
    public async Task GuardianCannotConsentForUnlinkedStudent()
    {
        await using var db = CreateDb();
        var (child, guardian) = await AddLinkedAccountsAsync(db);
        var otherChild = new Child
        {
            FullName = "Other Student",
            DateOfBirth = new DateOnly(2014, 1, 1),
            SchoolId = child.SchoolId,
            ClassId = child.ClassId
        };
        db.Children.Add(otherChild);
        await db.SaveChangesAsync();

        var service = new ConsentService(db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => service.GrantGuardianConsentAsync(guardian.UserId!, otherChild.Id));
        Assert.False(await service.HasActiveConsentAndAssentAsync(otherChild.Id));
    }

    [Fact]
    public async Task GuardianRevocationBlocksFutureCheckIns()
    {
        await using var db = CreateDb();
        var (child, guardian) = await AddLinkedAccountsAsync(db);
        var service = new ConsentService(db);

        await service.GrantGuardianConsentAsync(guardian.UserId!, child.Id);
        await service.GrantChildAssentAsync(child.UserId!, child.Id);
        Assert.True(await service.HasActiveConsentAndAssentAsync(child.Id));

        await service.RevokeGuardianConsentAsync(guardian.UserId!, child.Id);

        Assert.False(await service.HasActiveConsentAndAssentAsync(child.Id));

        await service.GrantGuardianConsentAsync(guardian.UserId!, child.Id);

        Assert.False(await service.HasActiveConsentAndAssentAsync(child.Id));
        await service.GrantChildAssentAsync(child.UserId!, child.Id);
        Assert.True(await service.HasActiveConsentAndAssentAsync(child.Id));
    }

    [Fact]
    public async Task StudentCanOnlyGiveAssentForTheirOwnRecord()
    {
        await using var db = CreateDb();
        var (child, _) = await AddLinkedAccountsAsync(db);
        var otherChild = new Child
        {
            FullName = "Other Student",
            DateOfBirth = new DateOnly(2014, 1, 1),
            Gender = "Not specified",
            SchoolId = child.SchoolId,
            ClassId = child.ClassId,
            UserId = "other-student-user"
        };
        db.Children.Add(otherChild);
        await db.SaveChangesAsync();

        var service = new ConsentService(db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => service.GrantChildAssentAsync(child.UserId!, otherChild.Id));
        Assert.False(await service.HasActiveConsentAndAssentAsync(otherChild.Id));
    }

    [Fact]
    public async Task SharedStudentAccountCanAssentOnlyForStudentsLinkedToThatAccount()
    {
        await using var db = CreateDb();
        var (firstChild, guardian) = await AddLinkedAccountsAsync(db);
        var secondChild = new Child
        {
            FullName = "Second Student",
            DateOfBirth = new DateOnly(2014, 1, 1),
            Gender = "Not specified",
            SchoolId = firstChild.SchoolId,
            ClassId = firstChild.ClassId,
            UserId = firstChild.UserId
        };
        db.Children.Add(secondChild);
        db.ChildGuardians.Add(new ChildGuardian
        {
            Child = secondChild,
            GuardianId = guardian.Id,
            Relationship = "Parent"
        });
        await db.SaveChangesAsync();

        var service = new ConsentService(db);
        await service.GrantGuardianConsentAsync(guardian.UserId!, secondChild.Id);
        await service.GrantChildAssentAsync(firstChild.UserId!, secondChild.Id);

        Assert.True(await service.HasActiveConsentAndAssentAsync(secondChild.Id));
        Assert.False(await service.HasActiveConsentAndAssentAsync(firstChild.Id));
    }

    private static ApplicationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static async Task<(Child Child, Guardian Guardian)> AddLinkedAccountsAsync(ApplicationDbContext db)
    {
        var school = new School { Name = "Test School", City = "Test City" };
        var classroom = new Classroom { Name = "Grade 8", School = school };
        var child = new Child
        {
            FullName = "Test Student",
            DateOfBirth = new DateOnly(2012, 1, 1),
            Gender = "Not specified",
            School = school,
            Classroom = classroom,
            UserId = "student-user"
        };
        var guardian = new Guardian
        {
            FullName = "Test Guardian",
            Email = "guardian@example.test",
            PhoneNumber = "0000000000",
            UserId = "guardian-user"
        };

        db.AddRange(school, classroom, child, guardian);
        db.ChildGuardians.Add(new ChildGuardian
        {
            Child = child,
            Guardian = guardian,
            Relationship = "Parent"
        });
        await db.SaveChangesAsync();
        return (child, guardian);
    }
}
