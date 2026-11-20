namespace MindCare.Application.DTOs;

public record CreateSchoolDto(string Name, string City);
public record CreateClassDto(string Name, Guid SchoolId);
public record CreateChildDto(string FullName, DateOnly DateOfBirth, string Gender, Guid SchoolId, Guid ClassId);
public record CreateGuardianDto(string FullName, string Email, string PhoneNumber, Guid ChildId, string Relationship);

// Strictly scoped DTO for Teachers: never exposes raw responses or notes
public record TeacherChildStatusDto(Guid ChildId, string ChildName, string ClassName, bool HasActiveConsent, bool NeedsAttention);