using MindCare.Application.Services;

namespace MindCare.Application.Interfaces;

public interface IReportExportService
{
    byte[] ExportTrendToPdf(AnonymizedTrendDto trend);
    byte[] ExportTrendToExcel(AnonymizedTrendDto trend);
}