using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public interface IDocumentActivityService
{
    Task LogActivityAsync(int documentId, int userId, string actionType, string? details = null);

    Task<List<DocumentActivityLog>> GetDocumentActivitiesAsync(int documentId);

    // Admin reports
    Task<List<(string FileType, int Count)>> GetMostUploadedFileTypesAsync();
    Task<List<(string UserName, int Count)>> GetMostActiveUploadersAsync();
    Task<List<DocumentActivityLog>> GetActivityReportAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? actionTypeFilter = null);
}
