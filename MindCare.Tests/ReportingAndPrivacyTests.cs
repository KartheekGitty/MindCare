using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Services;
using MindCare.Domain.Entities;
using MindCare.Infrastructure.Data;
using MindCare.Infrastructure.Services;

namespace MindCare.Tests;

public class ReportingAndPrivacyTests
{
    private static ApplicationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task GetAnonymizedClassTrend_SuppressesWhenFewerThan5Students()
    {
        using var db = CreateDb();
        var school = new School { Name = "Test School" };
        var classroom = new Classroom { Name = "Small Class", School = school };
        db.Schools.Add(school);
        db.Classes.Add(classroom);

        for (int i = 0; i < 4; i++)
        {
            var child = new Child { FullName = $"Child {i}", School = school, Classroom = classroom };
            var assessment = new Assessment { Child = child };
            assessment.Scores.Add(new AssessmentScore { Domain = "Total", Score = 5 });
            db.Children.Add(child);
            db.Assessments.Add(assessment);
        }
        await db.SaveChangesAsync();

        var sut = new DashboardService(db);
        var result = await sut.GetAnonymizedClassTrendAsync(classroom.Id);

        Assert.True(result.IsSuppressed);
        Assert.Null(result.AverageTotalScore);
    }

    [Fact]
    public async Task GetAnonymizedClassTrend_ComputesAverageWhenAtLeast5Students()
    {
        using var db = CreateDb();
        var school = new School { Name = "Test School" };
        var classroom = new Classroom { Name = "Active Class", School = school };
        db.Schools.Add(school);
        db.Classes.Add(classroom);

        for (int i = 0; i < 5; i++)
        {
            var child = new Child { FullName = $"Child {i}", School = school, Classroom = classroom };
            var assessment = new Assessment { Child = child };
            assessment.Scores.Add(new AssessmentScore { Domain = "Total", Score = 4 + i });
            db.Children.Add(child);
            db.Assessments.Add(assessment);
        }
        await db.SaveChangesAsync();

        var sut = new DashboardService(db);
        var result = await sut.GetAnonymizedClassTrendAsync(classroom.Id);

        Assert.False(result.IsSuppressed);
        Assert.Equal(5, result.StudentCount);
        Assert.Equal(6.0, result.AverageTotalScore);
    }

    [Fact]
    public void ReportExportService_GeneratesNonEmptyPdfAndExcelBytes()
    {
        var exporter = new ReportExportService();
        var trend = new AnonymizedTrendDto("Grade 7-B", 12, false, 4.5, null);

        var pdfBytes = exporter.ExportTrendToPdf(trend);
        var excelBytes = exporter.ExportTrendToExcel(trend);

        Assert.NotEmpty(pdfBytes);
        Assert.NotEmpty(excelBytes);
    }
}
