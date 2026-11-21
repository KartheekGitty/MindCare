using Microsoft.Extensions.Logging;
using MindCare.Application.Interfaces;

namespace MindCare.Infrastructure.Services;

public class DevEmailSender(ILogger<DevEmailSender> logger) : IEmailSender
{
    public Task SendEmailAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        logger.LogWarning("[DEV EMAIL] To: {To} | Subject: {Subject} | Body: {Body}", toEmail, subject, body);
        return Task.CompletedTask;
    }
}

public class DevSmsSender(ILogger<DevSmsSender> logger) : ISmsSender
{
    public Task SendSmsAsync(string phoneNumber, string message, CancellationToken ct = default)
    {
        logger.LogWarning("[DEV SMS] To: {Phone} | Message: {Message}", phoneNumber, message);
        return Task.CompletedTask;
    }
}