using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;

namespace MindCare.Application.Services;

public interface ISchoolManagementService
{
    Task<List<School>> GetSchoolsAsync(CancellationToken ct = default);
    Task<School> CreateSchoolAsync(CreateSchoolDto dto, CancellationToken ct = default);
    Task<Classroom> CreateClassAsync(CreateClassDto dto, CancellationToken ct = default);
    Task<Child> CreateChildAsync(CreateChildDto dto, CancellationToken ct = default);
    Task<Guardian> LinkGuardianAsync(CreateGuardianDto dto, CancellationToken ct = default);
    Task<List<TeacherChildStatusDto>> GetTeacherClassRosterAsync(Guid classId, CancellationToken ct = default);
}

public class SchoolManagementService(IApplicationDbContext db, IConsentService consentService) : ISchoolManagementService
{
    public async Task<List<School>> GetSchoolsAsync(CancellationToken ct = default) =>
        await db.Schools.Include(s => s.Classes).ToListAsync(ct);

    public async Task<School> CreateSchoolAsync(CreateSchoolDto dto, CancellationToken ct = default)
    {
        var school = new School { Name = dto.Name, City = dto.City };
        db.Schools.Add(school);
        await db.SaveChangesAsync(ct);
        return school;
    }

    public async Task<Classroom> CreateClassAsync(CreateClassDto dto, CancellationToken ct = default)
    {
        var classroom = new Classroom { Name = dto.Name, SchoolId = dto.SchoolId };
        db.Classes.Add(classroom);
        await db.SaveChangesAsync(ct);
        return classroom;
    }

    public async Task<Child> CreateChildAsync(CreateChildDto dto, CancellationToken ct = default)
    {
        var child = new Child
        {
            FullName = dto.FullName,
            DateOfBirth = dto.DateOfBirth,
            Gender = dto.Gender,
            SchoolId = dto.SchoolId,
            ClassId = dto.ClassId
        };
        db.Children.Add(child);
        await db.SaveChangesAsync(ct);
        return child;
    }

    public async Task<Guardian> LinkGuardianAsync(CreateGuardianDto dto, CancellationToken ct = default)
    {
        var guardian = new Guardian
        {
            FullName = dto.FullName,
            Email = dto.Email,
            PhoneNumber = dto.PhoneNumber
        };
        db.Guardians.Add(guardian);

        db.ChildGuardians.Add(new ChildGuardian
        {
            ChildId = dto.ChildId,
            Guardian = guardian,
            Relationship = dto.Relationship
        });

        await db.SaveChangesAsync(ct);
        return guardian;
    }

    public async Task<List<TeacherChildStatusDto>> GetTeacherClassRosterAsync(Guid classId, CancellationToken ct = default)
    {
        var children = await db.Children
            .Include(c => c.Classroom)
            .Where(c => c.ClassId == classId)
            .ToListAsync(ct);

        var roster = new List<TeacherChildStatusDto>();
        foreach (var child in children)
        {
            var hasConsent = await consentService.HasActiveConsentAndAssentAsync(child.Id, ct);
            // NeedsAttention will be wired to the Alert table in Phase 5
            roster.Add(new TeacherChildStatusDto(child.Id, child.FullName, child.Classroom.Name, hasConsent, NeedsAttention: false));
        }
        return roster;
    }
}