# Service Contracts: Document Management

**Feature**: 001-document-management
**Date**: 2026-03-26

This document defines the service interfaces (contracts) for the document management feature. The ContosoDashboard uses a Blazor Server architecture where Razor pages call service interfaces directly — there are no REST API endpoints. These contracts define the service layer that pages consume.

## IDocumentService

Primary service for document CRUD operations and access control.

```csharp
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
```

### Method Contracts

#### UploadDocumentAsync

- **Validates**: file size ≤ 25 MB, file extension in allowed list, category is valid predefined value
- **Scans**: file content via `IFileScanService` before storage
- **Stores**: file via `IFileStorageService` using path `{userId}/{projectId|"personal"}/{guid}.{ext}`
- **Creates**: Document record in database with all metadata
- **Notifies**: project members if document is associated with a project
- **Logs**: "Upload" activity in DocumentActivityLog
- **Returns**: Created Document entity
- **Throws**: `ArgumentException` for validation failures, `InvalidOperationException` for scan failures

#### GetUserDocumentsAsync

- **Returns**: Documents uploaded by the specified user, filtered and sorted as requested
- **Valid sortBy values**: "title", "uploadDate", "category", "fileSize"
- **Default sort**: uploadDate descending

#### GetProjectDocumentsAsync

- **Validates**: requesting user is a member of the project or an Administrator
- **Returns**: All documents associated with the project
- **Throws**: `UnauthorizedAccessException` if user lacks access

#### SearchDocumentsAsync

- **Searches**: Document title, description, tags, uploader display name, project name
- **Filters**: Results to only documents the requesting user can access
- **Returns**: Matching documents, maximum 100 results

#### DeleteDocumentAsync

- **Validates**: requesting user is the document owner, or a Project Manager for the document's project, or an Administrator
- **Deletes**: File from storage via `IFileStorageService`
- **Deletes**: Document record, associated shares, task attachments, and activity logs
- **Logs**: "Delete" activity before removal
- **Returns**: true if deleted, false if document not found

#### ShareDocumentAsync

- **Validates**: requesting user owns the document
- **Creates**: DocumentShare record
- **Creates**: Notification for the recipient (type: DocumentShared)
- **Logs**: "Share" activity
- **Returns**: Created DocumentShare entity
- **Throws**: `InvalidOperationException` if already shared with that user

## IFileStorageService

Abstraction for file storage operations. Local implementation uses filesystem; future implementation uses Azure Blob Storage.

```csharp
public interface IFileStorageService
{
    Task UploadAsync(string relativePath, Stream content, string contentType);
    Task DeleteAsync(string relativePath);
    Task<Stream> DownloadAsync(string relativePath);
    Task<bool> ExistsAsync(string relativePath);
}
```

### Path Convention

- Pattern: `{userId}/{projectId|"personal"}/{guid}.{extension}`
- Example: `3/5/a1b2c3d4-e5f6-7890-abcd-ef1234567890.pdf`
- Example (personal): `3/personal/b2c3d4e5-f6a7-8901-bcde-f12345678901.png`

### LocalFileStorageService

- Base directory: `{ContentRootPath}/AppData/uploads/`
- Creates subdirectories automatically on upload
- Returns `FileStream` from `DownloadAsync`
- Silently succeeds on `DeleteAsync` if file does not exist

## IFileScanService

Abstraction for virus/malware scanning.

```csharp
public interface IFileScanService
{
    Task<FileScanResult> ScanFileAsync(string filePath);
}

public class FileScanResult
{
    public bool IsClean { get; set; }
    public string? ThreatName { get; set; }
    public string ScannerName { get; set; } = string.Empty;
}
```

### LocalFileScanService

- Uses Windows Defender `MpCmdRun.exe` for scanning
- Exit code 0 = clean, exit code 2 = threat detected
- If scanner is unavailable: logs warning, returns `IsClean = true` (best-effort for training)

## IDocumentActivityService

Service for logging and reporting document activities.

```csharp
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
```

## Access Control Rules

| Role | Own Documents | Shared Documents | Team Documents | Project Documents | All Documents |
|------|--------------|-----------------|----------------|-------------------|---------------|
| Employee | Full CRUD | Read/Download | — | Read/Download (if member) | — |
| Team Lead | Full CRUD | Read/Download | Read (excl. Personal Files) | Read/Download (if member) | — |
| Project Manager | Full CRUD | Read/Download | — | Full CRUD (managed projects) | — |
| Administrator | Full CRUD | Read/Download | — | Read/Download | Read/Download + Reports |

**"Full CRUD"** = Create, Read, Update, Delete
**"Read"** = View metadata, download, preview
