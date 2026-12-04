namespace MindCare.Application.DTOs;

public record CreateSchoolDto(string Name, string City);
public record CreateClassDto(string Name, Guid SchoolId);
public record CreateChildDto(string FullName, DateOnly DateOfBirth, string Gender, Guid SchoolId, Guid ClassId);
public record CreateGuardianDto(string FullName, string Email, string PhoneNumber, Guid ChildId, string Relationship);

/// <summary>
/// Strictly minimized DTO for Teachers.
/// Exposes only enrollment, active consent state, and a boolean NeedsAttention flag—never raw answers or case notes.
/// </summary>
public record TeacherChildStatusDto(
    Guid ChildId,
    string ChildName,
    string ClassName,
    bool HasActiveConsent,
    bool NeedsAttention);
