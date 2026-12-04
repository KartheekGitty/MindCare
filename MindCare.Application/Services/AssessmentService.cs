using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface IAssessmentService
{
    Task<List<Questionnaire>> GetActiveQuestionnairesAsync(RespondentType? respondent = null, CancellationToken ct = default);
    Task<List<Questionnaire>> GetAllQuestionnairesAsync(CancellationToken ct = default);
    Task SetQuestionnaireActiveAsync(Guid questionnaireId, bool isActive, CancellationToken ct = default);
    Task<Questionnaire> CreateNewVersionAsync(Guid existingQuestionnaireId, CancellationToken ct = default);
    Task<AssessmentSubmissionResult> SubmitAssessmentAsync(
        Guid childId,
        Guid questionnaireId,
        RespondentType respondent,
        string userId,
        List<SubmitResponseDto> answers,
        CancellationToken ct = default);
}

public class AssessmentService(
    IApplicationDbContext db,
    IConsentService consentService,
    IScoringService scoringService,
    IRiskEngine riskEngine,
    IAlertAndInterventionService alertService) : IAssessmentService
{
    public async Task<List<Questionnaire>> GetActiveQuestionnairesAsync(RespondentType? respondent = null, CancellationToken ct = default)
    {
        var query = db.Questionnaires
            .Include(q => q.Questions.OrderBy(x => x.OrderIndex))
            .ThenInclude(q => q.Options)
            .Where(q => q.IsActive);

        if (respondent.HasValue)
            query = query.Where(q => q.TargetRespondent == respondent.Value);

        return await query.OrderBy(q => q.Code).ToListAsync(ct);
    }

    public async Task<List<Questionnaire>> GetAllQuestionnairesAsync(CancellationToken ct = default) =>
        await db.Questionnaires
            .Include(q => q.Questions)
            .OrderBy(q => q.Code)
            .ThenByDescending(q => q.Version)
            .ToListAsync(ct);

    public async Task SetQuestionnaireActiveAsync(Guid questionnaireId, bool isActive, CancellationToken ct = default)
    {
        var questionnaire = await db.Questionnaires.FindAsync(new object[] { questionnaireId }, ct)
            ?? throw new KeyNotFoundException("Questionnaire not found.");

        questionnaire.IsActive = isActive;
        await db.SaveChangesAsync(ct);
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
            LicensingNote = old.LicensingNote,
            Questions = old.Questions.Select(q => new Question
            {
                OrderIndex = q.OrderIndex,
                Text = q.Text,
                Domain = q.Domain,
                IsSelfHarmIndicator = q.IsSelfHarmIndicator,
                IsReverseScored = q.IsReverseScored,
                Options = q.Options.Select(o => new QuestionOption
                {
                    Label = o.Label,
                    ScoreValue = o.ScoreValue
                }).ToList()
            }).ToList()
        };

        db.Questionnaires.Add(next);
        await db.SaveChangesAsync(ct);
        return next;
    }

    public async Task<AssessmentSubmissionResult> SubmitAssessmentAsync(
        Guid childId,
        Guid questionnaireId,
        RespondentType respondent,
        string userId,
        List<SubmitResponseDto> answers,
        CancellationToken ct = default)
    {
        var isAuthorizedForChild = respondent switch
        {
            RespondentType.Child => await db.Children.AnyAsync(
                child => child.Id == childId && child.UserId == userId, ct),
            RespondentType.Parent => await db.ChildGuardians.AnyAsync(
                link => link.ChildId == childId && link.Guardian.UserId == userId, ct),
            RespondentType.Teacher => true,
            _ => false
        };
        if (!isAuthorizedForChild)
            throw new UnauthorizedAccessException("This account is not linked to the selected student.");

        // DPDP Section 9 gatekeeper: never collect screening data without active consent & assent
        if (!await consentService.HasActiveConsentAndAssentAsync(childId, ct))
            throw new InvalidOperationException("Assessment blocked: Active guardian consent and child assent are required.");

        var questionnaire = await db.Questionnaires
            .Include(q => q.Questions).ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == questionnaireId && q.IsActive, ct)
            ?? throw new KeyNotFoundException("Active questionnaire not found.");

        if (questionnaire.TargetRespondent != respondent)
            throw new InvalidOperationException("This questionnaire is not available for the selected respondent.");

        var answersByQuestion = answers.GroupBy(answer => answer.QuestionId).ToDictionary(group => group.Key, group => group.ToList());
        if (answersByQuestion.Count != questionnaire.Questions.Count
            || questionnaire.Questions.Any(question =>
                !answersByQuestion.TryGetValue(question.Id, out var questionAnswers)
                || questionAnswers.Count != 1
                || question.Options.All(option => option.Id != questionAnswers[0].SelectedOptionId)))
        {
            throw new InvalidOperationException("Answer every screening question using one of its listed options.");
        }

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
            var question = questionnaire.Questions.Single(q => q.Id == ans.QuestionId);
            var option = question.Options.Single(o => o.Id == ans.SelectedOptionId);

            assessment.Responses.Add(new Response
            {
                AssessmentId = assessment.Id,
                QuestionId = question.Id,
                SelectedOptionId = option.Id,
                RawScoreValue = option.ScoreValue
            });
        }

        var scores = scoringService.CalculateScores(assessment, questionnaire.Questions);
        foreach (var score in scores)
            assessment.Scores.Add(score);

        db.Assessments.Add(assessment);
        await db.SaveChangesAsync(ct);

        var riskEvaluation = await riskEngine.EvaluateAssessmentAsync(assessment, ct);

        var totalScore = assessment.Scores.FirstOrDefault(s => s.Domain == "Total");
        if (totalScore is not null)
        {
            totalScore.RiskLevel = riskEvaluation.Level;
            await db.SaveChangesAsync(ct);
        }

        var triggeredAlert = await alertService.TriggerAlertIfNeededAsync(childId, assessment.Id, riskEvaluation, ct);

        return new AssessmentSubmissionResult(assessment, riskEvaluation, triggeredAlert);
    }
}
