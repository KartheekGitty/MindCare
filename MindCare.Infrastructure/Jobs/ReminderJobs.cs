using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;

namespace MindCare.Infrastructure.Jobs;

public class ReminderJobs(IApplicationDbContext db, IEmailSender emailSender)
{
    public async Task SendScheduledAssessmentRemindersAsync()
    {
        var activeChildrenCount = await db.Children.CountAsync();
        await emailSender.SendEmailAsync(
            "counselor@mindcare.local",
            "Weekly MindCare Screening Reminder",
            $"Scheduled check-in reminder triggered for {activeChildrenCount} enrolled students.");
    }

    public async Task SendInterventionFollowUpRemindersAsync()
    {
        var tomorrow = DateTime.UtcNow.AddDays(1);
        var dueFollowUps = await db.Interventions
            .Where(i => i.Status == "Scheduled" && i.FollowUpDate != null && i.FollowUpDate <= tomorrow)
            .ToListAsync();

        foreach (var item in dueFollowUps)
        {
            await emailSender.SendEmailAsync(
                "counselor@mindcare.local",
                $"Follow-Up Due: {item.Type}",
                $"Intervention {item.Id} has a follow-up scheduled for {item.FollowUpDate:yyyy-MM-dd}.");
        }
    }
}