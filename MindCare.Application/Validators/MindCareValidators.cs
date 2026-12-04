using FluentValidation;
using MindCare.Application.DTOs;

namespace MindCare.Application.Validators;

public class CreateSchoolDtoValidator : AbstractValidator<CreateSchoolDto>
{
    public CreateSchoolDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
    }
}

public class CreateClassDtoValidator : AbstractValidator<CreateClassDto>
{
    public CreateClassDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.SchoolId).NotEmpty();
    }
}

public class CreateChildDtoValidator : AbstractValidator<CreateChildDto>
{
    public CreateChildDtoValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.Gender).NotEmpty().MaximumLength(30);
        RuleFor(x => x.SchoolId).NotEmpty();
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.DateOfBirth)
            .LessThan(DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Date of birth must be in the past.");
    }
}

public class CreateGuardianDtoValidator : AbstractValidator<CreateGuardianDto>
{
    public CreateGuardianDtoValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.PhoneNumber).MaximumLength(30);
        RuleFor(x => x.ChildId).NotEmpty();
        RuleFor(x => x.Relationship).NotEmpty().MaximumLength(50);
    }
}
