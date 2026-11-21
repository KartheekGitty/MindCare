using ClosedXML.Excel;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace MindCare.Infrastructure.Services;

public class ReportExportService : IReportExportService
{
    static ReportExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] ExportTrendToPdf(AnonymizedTrendDto trend)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(40);
                page.Header().Text($"MindCare Anonymized Report: {trend.GroupName}").SemiBold().FontSize(18);
                page.Content().PaddingVertical(15).Column(col =>
                {
                    col.Item().Text($"Generated (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm}");
                    col.Item().Text($"Students Included: {trend.StudentCount}");
                    col.Item().Text(trend.IsSuppressed
                        ? $"Status: {trend.SuppressionMessage}"
                        : $"Average Total Screening Score: {trend.AverageTotalScore}");
                    col.Item().PaddingTop(20).Text("Note: MindCare screens and flags only; it does not diagnose.").Italic();
                });
            });
        }).GeneratePdf();
    }

    public byte[] ExportTrendToExcel(AnonymizedTrendDto trend)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Anonymized Trend");

        sheet.Cell(1, 1).Value = "Group Name";
        sheet.Cell(1, 2).Value = "Student Count";
        sheet.Cell(1, 3).Value = "Suppressed";
        sheet.Cell(1, 4).Value = "Average Total Score";
        sheet.Cell(1, 5).Value = "Notes";

        sheet.Cell(2, 1).Value = trend.GroupName;
        sheet.Cell(2, 2).Value = trend.StudentCount;
        sheet.Cell(2, 3).Value = trend.IsSuppressed ? "Yes" : "No";
        sheet.Cell(2, 4).Value = trend.IsSuppressed ? "N/A" : trend.AverageTotalScore?.ToString();
        sheet.Cell(2, 5).Value = trend.SuppressionMessage ?? "Active trend";

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}