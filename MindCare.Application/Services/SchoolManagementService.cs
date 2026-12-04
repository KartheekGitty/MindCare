using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Application.Validators;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface ISchoolManagementService
{
    Task<List<School>> GetSchoolsAsync(CancellationToken ct = default);
    Task<List<Classroom>> GetClassroomsAsync(CancellationToken ct = default);
    Task<School> CreateSchoolAsync(CreateSchoolDto dto, CancellationToken ct = default);
    Task<Classroom> CreateClassAsync(CreateClassDto dto, CancellationToken ct = default);
    Task<Child> CreateChildAsync(CreateChildDto dto, CancellationToken ct = default);
    Task<Guardian> LinkGuardianAsync(CreateGuardianDto dto, CancellationToken ct = default);
    Task<List<TeacherChildStatusDto>> GetTeacherClassRosterAsync(Guid classId, CancellationToken ct = default);
}

public class SchoolManagementService(
    IApplicationDbContext db,
    IConsentService consentService,
    IValidator<CreateSchoolDto>? schoolValidator = null,
    IValidator<CreateClassDto>? classValidator = null,
    IValidator<CreateChildDto>? childValidator = null,
    IValidator<CreateGuardianDto>? guardianValidator = null) : ISchoolManagementService
{
    public async Task<List<School>> GetSchoolsAsync(CancellationToken ct = default) =>
        await db.Schools
            .Include(s => s.Classes)
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

    public async Task<List<Classroom>> GetClassroomsAsync(CancellationToken ct = default) =>
        await db.Classes
            .Include(c => c.School)
            .OrderBy(c => c.School.Name)
            .ThenBy(c => c.Name)
            .ToListAsync(ct);

    public async Task<School> CreateSchoolAsync(CreateSchoolDto dto, CancellationToken ct = default)
    {
        await (schoolValidator ?? new CreateSchoolDtoValidator()).ValidateAndThrowAsync(dto, ct);
        var school = new School { Name = dto.Name.Trim(), City = dto.City.Trim() };
        db.Schools.Add(school);
        await db.SaveChangesAsync(ct);
        return school;
    }

    public async Task<Classroom> CreateClassAsync(CreateClassDto dto, CancellationToken ct = default)
    {
        await (classValidator ?? new CreateClassDtoValidator()).ValidateAndThrowAsync(dto, ct);
        var classroom = new Classroom { Name = dto.Name.Trim(), SchoolId = dto.SchoolId };
        db.Classes.Add(classroom);
        await db.SaveChangesAsync(ct);
        return classroom;
    }

    public async Task<Child> CreateChildAsync(CreateChildDto dto, CancellationToken ct = default)
    {
        await (childValidator ?? new CreateChildDtoValidator()).ValidateAndThrowAsync(dto, ct);
        var child = new Child
        {
            FullName = dto.FullName.Trim(),
            DateOfBirth = dto.DateOfBirth,
            Gender = dto.Gender.Trim(),
            SchoolId = dto.SchoolId,
            ClassId = dto.ClassId
        };
        db.Children.Add(child);
        await db.SaveChangesAsync(ct);
        return child;
    }

    public async Task<Guardian> LinkGuardianAsync(CreateGuardianDto dto, CancellationToken ct = default)
    {
        await (guardianValidator ?? new CreateGuardianDtoValidator()).ValidateAndThrowAsync(dto, ct);
        var guardian = new Guardian
        {
            FullName = dto.FullName.Trim(),
            Email = dto.Email.Trim(),
            PhoneNumber = dto.PhoneNumber.Trim()
        };
        db.Guardians.Add(guardian);

        db.ChildGuardians.Add(new ChildGuardian
        {
            ChildId = dto.ChildId,
            Guardian = guardian,
            Relationship = dto.Relationship.Trim()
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

        var childIds = children.Select(c => c.Id).ToList();

        var childrenWithActiveAlerts = (await db.Alerts
            .Where(a => childIds.Contains(a.ChildId) && a.Status != AlertStatus.Resolved)
            .Select(a => a.ChildId)
            .Distinct()
            .ToListAsync(ct))
            .ToHashSet();

        var roster = new List<TeacherChildStatusDto>();
        foreach (var child in children.OrderBy(c => c.FullName))
        {
            var hasConsent = await consentService.HasActiveConsentAndAssentAsync(child.Id, ct);
            var needsAttention = childrenWithActiveAlerts.Contains(child.Id);
            roster.Add(new TeacherChildStatusDto(
                child.Id,
                child.FullName,
                child.Classroom.Name,
                hasConsent,
                needsAttention));
        }
        return roster;
    }
}
