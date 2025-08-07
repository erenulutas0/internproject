using FuelAnalysisBackend.Models;

namespace FuelAnalysisBackend.Services
{
    public interface IAnalysisService
    {
        Task<(string output, string error, bool excelGenerated)> RunPythonAnalysisAsync();
        Task<(bool success, string message, string error, object? result)> RunDynamicAnalysisAsync(DateTime startDate, DateTime endDate);
        object GetPythonAnalysisStatusAsync();
        Task<(bool success, string message, string error, List<object> data)> GetLatestExcelDataAsync();
        Task<AnalysisSummary> GetAnalysisSummaryAsync();
        Task<List<AnalysisData>> GetAnalysisDataAsync();
        Task<List<SupheliArac>> GetSupheliAraclarAsync();
        Task<List<IstasyonAnalizi>> GetIstasyonAnalizleriAsync();
        Task<(bool success, string message, List<object> data)> GetExcelDataAsync();
        Task<byte[]> GenerateExcelFileAsync(List<object> data);
        Task<string> GenerateCsvContentAsync(List<object> data);
        Task<string> GetReportContentAsync();
    }
} 