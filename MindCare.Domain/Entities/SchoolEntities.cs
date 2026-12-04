using MindCare.Domain.Enums;

namespace MindCare.Domain.Entities;

public class School
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Classroom> Classes { get; set; } = new List<Classroom>();
}

public class Classroom
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty; // e.g., "Grade 5-A"
    public Guid SchoolId { get; set; }
    public School School { get; set; } = null!;

    public ICollection<Child> Children { get; set; } = new List<Child>();
}

public class Child
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? UserId { get; set; } // Links to ASP.NET Identity User
    public string FullName { get; set; } = string.Empty; // Encrypted at rest
    public DateOnly DateOfBirth { get; set; }
    public string Gender { get; set; } = string.Empty;

    public Guid SchoolId { get; set; }
    public School School { get; set; } = null!;

    public Guid ClassId { get; set; }
    public Classroom Classroom { get; set; } = null!;

    public ICollection<ChildGuardian> Guardians { get; set; } = new List<ChildGuardian>();
    public ICollection<Consent> Consents { get; set; } = new List<Consent>();

    /// <summary>Computed age in years used for age-banded check-in UI (4-9 vs 10+).</summary>
    public int Age
    {
        get
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var age = today.Year - DateOfBirth.Year;
            if (DateOfBirth > today.AddYears(-age)) age--;
            return age;
        }
    }
}

public class Guardian
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? UserId { get; set; } // Links to ASP.NET Identity User
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;

    public ICollection<ChildGuardian> Children { get; set; } = new List<ChildGuardian>();
}

/// <summary>Many-to-many link between a student and verified guardians.</summary>
public class ChildGuardian
{
    public Guid ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public Guid GuardianId { get; set; }
    public Guardian Guardian { get; set; } = null!;

    public string Relationship { get; set; } = "Parent";
}

public class Consent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public Guid? GuardianId { get; set; }
    public Guardian? Guardian { get; set; }

    public ConsentType Type { get; set; }
    public DateTime GrantedOn { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedOn { get; set; }

    public bool IsActive => RevokedOn == null;
}
