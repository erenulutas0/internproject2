using FuelAnalysisBackend.Models;

namespace FuelAnalysisBackend.Services
{
    public interface IAnalysisService
    {
        Task<(string output, string error, bool excelGenerated)> RunPythonAnalysisAsync();
        Task<(bool success, string message, string error, object? result)> RunDynamicAnalysisAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string? outputFile, string? error)> Run010LAnalysisAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string? outputFile, string? error)> RunMukerrerReportAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string? outputFile, string? error)> RunAracSatisReportAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string? outputFile, string? error)> RunMukerrerAracSatisCombinedAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string? outputFile, string? error)> RunLitreRangeAnalysisAsync(DateTime startDate, DateTime endDate, decimal minLitre, decimal maxLitre);
        object GetPythonAnalysisStatusAsync();
        Task<(bool success, string message, string error, List<object> data)> GetLatestExcelDataAsync(string? preferredFileName = null);
        Task<(bool success, string message, string error, List<object> data)> GetLatestMukerrerDataAsync(string? preferredFileName = null);
        Task<(bool success, string message, string error, List<object> data)> GetLatestTankStatusDataAsync(string? preferredFileName = null);
        Task<(bool success, string message, string error, List<object> data)> GetLatestLitreRangeDataAsync(string? preferredFileName = null);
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