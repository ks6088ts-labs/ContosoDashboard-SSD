using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public interface IDocumentService
{
    // Upload
    Task<Document> UploadDocumentAsync(
        Stream fileContent,
        string fileName,
        string title,
        string category,
        string? description,
        string? tags,
        int? projectId,
        int uploadedByUserId);

    // Browse / List
    Task<List<Document>> GetUserDocumentsAsync(
        int userId,
        string? categoryFilter = null,
        int? projectIdFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? sortBy = null,
        bool sortDescending = false);

    Task<List<Document>> GetProjectDocumentsAsync(int projectId, int requestingUserId);

    Task<List<Document>> GetSharedWithUserDocumentsAsync(int userId);

    Task<List<Document>> GetRecentDocumentsAsync(int userId, int count = 5);

    // Search
    Task<List<Document>> SearchDocumentsAsync(string searchTerm, int requestingUserId);

    // Single Document
    Task<Document?> GetDocumentByIdAsync(int documentId, int requestingUserId);

    // Edit Metadata
    Task<Document> UpdateDocumentMetadataAsync(
        int documentId,
        string title,
        string? description,
        string category,
        string? tags,
        int requestingUserId);

    // Replace File
    Task<Document> ReplaceDocumentFileAsync(
        int documentId,
        Stream newFileContent,
        string newFileName,
        int requestingUserId);

    // Delete
    Task<bool> DeleteDocumentAsync(int documentId, int requestingUserId);

    // Download
    Task<(Stream Content, string FileName, string ContentType)> DownloadDocumentAsync(
        int documentId,
        int requestingUserId);

    // Share
    Task<DocumentShare> ShareDocumentAsync(
        int documentId,
        int sharedWithUserId,
        int sharedByUserId);

    // Task attachment
    Task AttachDocumentToTaskAsync(int documentId, int taskId, int requestingUserId);

    Task<List<Document>> GetTaskDocumentsAsync(int taskId, int requestingUserId);

    // Counts
    Task<int> GetUserDocumentCountAsync(int userId);

    // Authorization check
    Task<bool> CanUserAccessDocumentAsync(int documentId, int userId);
}
