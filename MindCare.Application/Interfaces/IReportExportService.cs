using MindCare.Application.DTOs;

namespace MindCare.Application.Interfaces;

public interface IReportExportService
{
    byte[] ExportTrendToPdf(AnonymizedTrendDto trend);
    byte[] ExportTrendToExcel(AnonymizedTrendDto trend);
}
