using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public record SubmitResponseDto(Guid QuestionId, Guid SelectedOptionId);

public interface IAssessmentService
{
    Task<List<Questionnaire>> GetActiveQuestionnairesAsync(RespondentType? respondent = null, CancellationToken ct = default);
    Task<Questionnaire> CreateNewVersionAsync(Guid existingQuestionnaireId, CancellationToken ct = default);
    Task<Assessment> SubmitAssessmentAsync(Guid childId, Guid questionnaireId, RespondentType respondent, string userId, List<SubmitResponseDto> answers, CancellationToken ct = default);
}

public class AssessmentService(
    IApplicationDbContext db,
    IConsentService consentService,
    IScoringService scoringService) : IAssessmentService
{
    public async Task<List<Questionnaire>> GetActiveQuestionnairesAsync(RespondentType? respondent = null, CancellationToken ct = default)
    {
        var query = db.Questionnaires
            .Include(q => q.Questions.OrderBy(x => x.OrderIndex))
            .ThenInclude(q => q.Options)
            .Where(q => q.IsActive);

        if (respondent.HasValue)
            query = query.Where(q => q.TargetRespondent == respondent.Value);

        return await query.ToListAsync(ct);
    }

    public async Task<Questionnaire> CreateNewVersionAsync(Guid existingQuestionnaireId, CancellationToken ct = default)
    {
        var old = await db.Questionnaires
            .Include(q => q.Questions).ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == existingQuestionnaireId, ct)
            ?? throw new KeyNotFoundException("Questionnaire not found.");

        old.IsActive = false;

        var next = new Questionnaire
        {
            Code = old.Code,
            Title = old.Title,
            TargetRespondent = old.TargetRespondent,
            Version = old.Version + 1,
            IsActive = true,
            LicensingNote = old.LicensingNote
        };

        db.Questionnaires.Add(next);
        await db.SaveChangesAsync(ct);
        return next;
    }

    public async Task<Assessment> SubmitAssessmentAsync(
        Guid childId,
        Guid questionnaireId,
        RespondentType respondent,
        string userId,
        List<SubmitResponseDto> answers,
        CancellationToken ct = default)
    {
        // PRIVACY GATEKEEPER: Block if active guardian consent + child assent are missing
        if (!await consentService.HasActiveConsentAndAssentAsync(childId, ct))
            throw new InvalidOperationException("Assessment blocked: Active guardian consent and child assent are required.");

        var questionnaire = await db.Questionnaires
            .Include(q => q.Questions).ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == questionnaireId && q.IsActive, ct)
            ?? throw new KeyNotFoundException("Active questionnaire not found.");

        var assessment = new Assessment
        {
            ChildId = childId,
            QuestionnaireId = questionnaireId,
            RespondentType = respondent,
            SubmittedByUserId = userId,
            CompletedOn = DateTime.UtcNow
        };

        foreach (var ans in answers)
        {
            var question = questionnaire.Questions.FirstOrDefault(q => q.Id == ans.QuestionId);
            var option = question?.Options.FirstOrDefault(o => o.Id == ans.SelectedOptionId);
            if (question == null || option == null) continue;

            assessment.Responses.Add(new Response
            {
                AssessmentId = assessment.Id,
                QuestionId = question.Id,
                SelectedOptionId = option.Id,
                RawScoreValue = option.ScoreValue
            });
        }

        var scores = scoringService.CalculateScores(assessment, questionnaire.Questions);
        foreach (var s in scores) assessment.Scores.Add(s);

        db.Assessments.Add(assessment);
        await db.SaveChangesAsync(ct);

        return assessment;
    }
}