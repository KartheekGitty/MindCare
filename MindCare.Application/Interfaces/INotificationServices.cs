using MindCare.Domain.Entities;

namespace MindCare.Application.Interfaces;

public interface IEmailSender
{
    Task SendEmailAsync(string toEmail, string subject, string body, CancellationToken ct = default);
}

public interface ISmsSender
{
    Task SendSmsAsync(string phoneNumber, string message, CancellationToken ct = default);
}

public interface IAlertNotifier
{
    Task BroadcastToCounselorsAsync(Alert alert, CancellationToken ct = default);
}