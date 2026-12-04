namespace MindCare.Application.Interfaces;

/// <summary>Provides the identity of the currently authenticated user for audit logging and authorization checks.</summary>
public interface ICurrentUserService
{
    string UserId { get; }
    bool IsAuthenticated { get; }
}
