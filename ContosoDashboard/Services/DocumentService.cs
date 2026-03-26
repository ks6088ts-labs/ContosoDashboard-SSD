using Microsoft.EntityFrameworkCore;
using ContosoDashboard.Data;
using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public class DocumentService : IDocumentService
{
    private readonly ApplicationDbContext _context;
    private readonly IFileStorageService _fileStorage;
    private readonly IFileScanService _fileScan;
    private readonly IDocumentActivityService _activityService;
    private readonly INotificationService _notificationService;
    private readonly IConfiguration _configuration;

    private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        { ".pdf", "application/pdf" },
        { ".doc", "application/msword" },
        { ".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
        { ".xls", "application/vnd.ms-excel" },
        { ".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
        { ".ppt", "application/vnd.ms-powerpoint" },
        { ".pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation" },
        { ".txt", "text/plain" },
        { ".jpeg", "image/jpeg" },
        { ".jpg", "image/jpeg" },
        { ".png", "image/png" }
    };

    private static readonly HashSet<string> PreviewableTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/jpeg",
        "image/png"
    };

    public DocumentService(
        ApplicationDbContext context,
        IFileStorageService fileStorage,
        IFileScanService fileScan,
        IDocumentActivityService activityService,
        INotificationService notificationService,
        IConfiguration configuration)
    {
        _context = context;
        _fileStorage = fileStorage;
        _fileScan = fileScan;
        _activityService = activityService;
        _notificationService = notificationService;
        _configuration = configuration;
    }

    public async Task<Document> UploadDocumentAsync(
        Stream fileContent,
        string fileName,
        string title,
        string category,
        string? description,
        string? tags,
        int? projectId,
        int uploadedByUserId)
    {
        // Validate file extension
        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(extension) || !AllowedExtensions.ContainsKey(extension))
        {
            var allowed = string.Join(", ", AllowedExtensions.Keys);
            throw new ArgumentException($"File type '{extension}' is not supported. Allowed types: {allowed}");
        }

        // Validate file size
        var maxSize = _configuration.GetValue<long>("FileStorage:MaxFileSizeBytes", 26214400);
        if (fileContent.Length > maxSize)
        {
            throw new ArgumentException($"File size exceeds the maximum allowed size of {maxSize / (1024 * 1024)} MB.");
        }

        // Validate category
        if (!DocumentCategories.All.Contains(category))
        {
            throw new ArgumentException($"Invalid category: '{category}'.");
        }

        // Generate GUID-based storage path
        var guid = Guid.NewGuid();
        var storedFileName = $"{guid}{extension}";
        var projectFolder = projectId.HasValue ? projectId.Value.ToString() : "personal";
        var relativePath = $"{uploadedByUserId}/{projectFolder}/{storedFileName}";

        // Save file to temp location for virus scan
        var tempPath = Path.GetTempFileName();
        try
        {
            using (var tempStream = new FileStream(tempPath, FileMode.Create))
            {
                await fileContent.CopyToAsync(tempStream);
            }

            // Virus scan
            var scanResult = await _fileScan.ScanFileAsync(tempPath);
            if (!scanResult.IsClean)
            {
                throw new InvalidOperationException(
                    $"File failed virus scan: {scanResult.ThreatName}. Scanner: {scanResult.ScannerName}");
            }

            // Upload to storage
            using var uploadStream = new FileStream(tempPath, FileMode.Open, FileAccess.Read);
            var contentType = AllowedExtensions[extension];
            await _fileStorage.UploadAsync(relativePath, uploadStream, contentType);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }

        // Create document record
        var document = new Document
        {
            Title = title,
            Description = description,
            Category = category,
            Tags = tags,
            FileName = fileName,
            StoredFileName = storedFileName,
            FilePath = relativePath,
            FileSize = fileContent.Length,
            FileType = AllowedExtensions[extension],
            UploadedByUserId = uploadedByUserId,
            ProjectId = projectId,
            UploadedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        _context.Documents.Add(document);
        await _context.SaveChangesAsync();

        // Log activity
        await _activityService.LogActivityAsync(document.DocumentId, uploadedByUserId, "Upload");

        // Notify project members if associated with a project
        if (projectId.HasValue)
        {
            await NotifyProjectMembersAsync(projectId.Value, uploadedByUserId, document);
        }

        return document;
    }

    public async Task<List<Document>> GetUserDocumentsAsync(
        int userId,
        string? categoryFilter = null,
        int? projectIdFilter = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? sortBy = null,
        bool sortDescending = false)
    {
        var query = _context.Documents
            .Include(d => d.Project)
            .Include(d => d.UploadedByUser)
            .Where(d => d.UploadedByUserId == userId);

        if (!string.IsNullOrWhiteSpace(categoryFilter))
            query = query.Where(d => d.Category == categoryFilter);

        if (projectIdFilter.HasValue)
            query = query.Where(d => d.ProjectId == projectIdFilter.Value);

        if (fromDate.HasValue)
            query = query.Where(d => d.UploadedDate >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(d => d.UploadedDate <= toDate.Value);

        query = sortBy?.ToLowerInvariant() switch
        {
            "title" => sortDescending ? query.OrderByDescending(d => d.Title) : query.OrderBy(d => d.Title),
            "category" => sortDescending ? query.OrderByDescending(d => d.Category) : query.OrderBy(d => d.Category),
            "filesize" => sortDescending ? query.OrderByDescending(d => d.FileSize) : query.OrderBy(d => d.FileSize),
            _ => sortDescending ? query.OrderBy(d => d.UploadedDate) : query.OrderByDescending(d => d.UploadedDate)
        };

        return await query.ToListAsync();
    }

    public async Task<List<Document>> GetProjectDocumentsAsync(int projectId, int requestingUserId)
    {
        var user = await _context.Users.FindAsync(requestingUserId);
        if (user == null) throw new UnauthorizedAccessException("User not found.");

        // Admins can access all projects
        if (user.Role != UserRole.Administrator)
        {
            var isMember = await _context.ProjectMembers
                .AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == requestingUserId);
            var isManager = await _context.Projects
                .AnyAsync(p => p.ProjectId == projectId && p.ProjectManagerId == requestingUserId);

            if (!isMember && !isManager)
                throw new UnauthorizedAccessException("You do not have access to this project's documents.");
        }

        return await _context.Documents
            .Include(d => d.UploadedByUser)
            .Where(d => d.ProjectId == projectId)
            .OrderByDescending(d => d.UploadedDate)
            .ToListAsync();
    }

    public async Task<List<Document>> GetSharedWithUserDocumentsAsync(int userId)
    {
        return await _context.DocumentShares
            .Where(ds => ds.SharedWithUserId == userId)
            .Include(ds => ds.Document)
            .ThenInclude(d => d.UploadedByUser)
            .Include(ds => ds.Document)
            .ThenInclude(d => d.Project)
            .Include(ds => ds.SharedByUser)
            .Select(ds => ds.Document)
            .OrderByDescending(d => d.UploadedDate)
            .ToListAsync();
    }

    public async Task<List<Document>> GetRecentDocumentsAsync(int userId, int count = 5)
    {
        return await _context.Documents
            .Include(d => d.Project)
            .Where(d => d.UploadedByUserId == userId)
            .OrderByDescending(d => d.UploadedDate)
            .Take(count)
            .ToListAsync();
    }

    public async Task<List<Document>> SearchDocumentsAsync(string searchTerm, int requestingUserId)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
            return new List<Document>();

        var term = searchTerm.ToLower();
        var user = await _context.Users.FindAsync(requestingUserId);
        if (user == null) return new List<Document>();

        var query = _context.Documents
            .Include(d => d.UploadedByUser)
            .Include(d => d.Project)
            .Where(d =>
                d.Title.ToLower().Contains(term) ||
                (d.Description != null && d.Description.ToLower().Contains(term)) ||
                (d.Tags != null && d.Tags.ToLower().Contains(term)) ||
                d.UploadedByUser.DisplayName.ToLower().Contains(term) ||
                (d.Project != null && d.Project.Name.ToLower().Contains(term)));

        // Apply access control filter
        var results = await query.ToListAsync();
        var filtered = new List<Document>();
        foreach (var doc in results)
        {
            if (await CanUserAccessDocumentInternalAsync(doc, user))
                filtered.Add(doc);
            if (filtered.Count >= 100) break;
        }

        return filtered;
    }

    public async Task<Document?> GetDocumentByIdAsync(int documentId, int requestingUserId)
    {
        var document = await _context.Documents
            .Include(d => d.UploadedByUser)
            .Include(d => d.Project)
            .Include(d => d.DocumentShares)
            .ThenInclude(ds => ds.SharedWithUser)
            .FirstOrDefaultAsync(d => d.DocumentId == documentId);

        if (document == null) return null;

        var user = await _context.Users.FindAsync(requestingUserId);
        if (user == null) return null;

        if (!await CanUserAccessDocumentInternalAsync(document, user))
            return null;

        return document;
    }

    public async Task<Document> UpdateDocumentMetadataAsync(
        int documentId,
        string title,
        string? description,
        string category,
        string? tags,
        int requestingUserId)
    {
        var document = await _context.Documents.FindAsync(documentId);
        if (document == null)
            throw new ArgumentException("Document not found.");

        if (document.UploadedByUserId != requestingUserId)
            throw new UnauthorizedAccessException("Only the document owner can edit metadata.");

        if (!DocumentCategories.All.Contains(category))
            throw new ArgumentException($"Invalid category: '{category}'.");

        document.Title = title;
        document.Description = description;
        document.Category = category;
        document.Tags = tags;
        document.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _activityService.LogActivityAsync(documentId, requestingUserId, "Edit");

        return document;
    }

    public async Task<Document> ReplaceDocumentFileAsync(
        int documentId,
        Stream newFileContent,
        string newFileName,
        int requestingUserId)
    {
        var document = await _context.Documents.FindAsync(documentId);
        if (document == null)
            throw new ArgumentException("Document not found.");

        if (document.UploadedByUserId != requestingUserId)
            throw new UnauthorizedAccessException("Only the document owner can replace the file.");

        var extension = Path.GetExtension(newFileName);
        if (string.IsNullOrEmpty(extension) || !AllowedExtensions.ContainsKey(extension))
            throw new ArgumentException($"File type '{extension}' is not supported.");

        var maxSize = _configuration.GetValue<long>("FileStorage:MaxFileSizeBytes", 26214400);
        if (newFileContent.Length > maxSize)
            throw new ArgumentException($"File size exceeds the maximum allowed size of {maxSize / (1024 * 1024)} MB.");

        // Delete old file
        await _fileStorage.DeleteAsync(document.FilePath);

        // Generate new storage path
        var guid = Guid.NewGuid();
        var storedFileName = $"{guid}{extension}";
        var projectFolder = document.ProjectId.HasValue ? document.ProjectId.Value.ToString() : "personal";
        var relativePath = $"{document.UploadedByUserId}/{projectFolder}/{storedFileName}";

        // Virus scan new file
        var tempPath = Path.GetTempFileName();
        try
        {
            using (var tempStream = new FileStream(tempPath, FileMode.Create))
            {
                await newFileContent.CopyToAsync(tempStream);
            }

            var scanResult = await _fileScan.ScanFileAsync(tempPath);
            if (!scanResult.IsClean)
                throw new InvalidOperationException($"File failed virus scan: {scanResult.ThreatName}");

            using var uploadStream = new FileStream(tempPath, FileMode.Open, FileAccess.Read);
            await _fileStorage.UploadAsync(relativePath, uploadStream, AllowedExtensions[extension]);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }

        // Update document metadata
        document.FileName = newFileName;
        document.StoredFileName = storedFileName;
        document.FilePath = relativePath;
        document.FileSize = newFileContent.Length;
        document.FileType = AllowedExtensions[extension];
        document.UpdatedDate = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await _activityService.LogActivityAsync(documentId, requestingUserId, "Replace");

        return document;
    }

    public async Task<bool> DeleteDocumentAsync(int documentId, int requestingUserId)
    {
        var document = await _context.Documents
            .Include(d => d.DocumentShares)
            .Include(d => d.TaskDocuments)
            .Include(d => d.ActivityLogs)
            .FirstOrDefaultAsync(d => d.DocumentId == documentId);

        if (document == null) return false;

        var user = await _context.Users.FindAsync(requestingUserId);
        if (user == null) return false;

        // Authorization: owner, PM for project docs, or Admin
        var isOwner = document.UploadedByUserId == requestingUserId;
        var isAdmin = user.Role == UserRole.Administrator;
        var isPmForProject = false;

        if (document.ProjectId.HasValue)
        {
            isPmForProject = await _context.Projects
                .AnyAsync(p => p.ProjectId == document.ProjectId.Value && p.ProjectManagerId == requestingUserId);
        }

        if (!isOwner && !isAdmin && !isPmForProject)
            return false;

        // Log before deletion
        await _activityService.LogActivityAsync(documentId, requestingUserId, "Delete");

        // Delete file from storage
        await _fileStorage.DeleteAsync(document.FilePath);

        // Remove related records
        _context.DocumentShares.RemoveRange(document.DocumentShares);
        _context.TaskDocuments.RemoveRange(document.TaskDocuments);
        _context.DocumentActivityLogs.RemoveRange(document.ActivityLogs);
        _context.Documents.Remove(document);

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<(Stream Content, string FileName, string ContentType)> DownloadDocumentAsync(
        int documentId,
        int requestingUserId)
    {
        var document = await GetDocumentByIdAsync(documentId, requestingUserId);
        if (document == null)
            throw new ArgumentException("Document not found or access denied.");

        var stream = await _fileStorage.DownloadAsync(document.FilePath);
        await _activityService.LogActivityAsync(documentId, requestingUserId, "Download");

        return (stream, document.FileName, document.FileType);
    }

    public async Task<DocumentShare> ShareDocumentAsync(
        int documentId,
        int sharedWithUserId,
        int sharedByUserId)
    {
        var document = await _context.Documents.FindAsync(documentId);
        if (document == null)
            throw new ArgumentException("Document not found.");

        if (document.UploadedByUserId != sharedByUserId)
            throw new UnauthorizedAccessException("Only the document owner can share it.");

        // Check for duplicate share
        var existing = await _context.DocumentShares
            .AnyAsync(ds => ds.DocumentId == documentId && ds.SharedWithUserId == sharedWithUserId);
        if (existing)
            throw new InvalidOperationException("Document is already shared with this user.");

        var share = new DocumentShare
        {
            DocumentId = documentId,
            SharedByUserId = sharedByUserId,
            SharedWithUserId = sharedWithUserId,
            SharedDate = DateTime.UtcNow
        };

        _context.DocumentShares.Add(share);
        await _context.SaveChangesAsync();

        // Send notification
        var sharedByUser = await _context.Users.FindAsync(sharedByUserId);
        await _notificationService.CreateNotificationAsync(new Notification
        {
            UserId = sharedWithUserId,
            Title = "Document Shared",
            Message = $"{sharedByUser?.DisplayName} shared \"{document.Title}\" with you.",
            Type = NotificationType.DocumentShared,
            Priority = NotificationPriority.Informational
        });

        await _activityService.LogActivityAsync(documentId, sharedByUserId, "Share",
            $"Shared with user {sharedWithUserId}");

        return share;
    }

    public async Task AttachDocumentToTaskAsync(int documentId, int taskId, int requestingUserId)
    {
        var document = await _context.Documents.FindAsync(documentId);
        if (document == null)
            throw new ArgumentException("Document not found.");

        var task = await _context.Tasks
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.TaskId == taskId);
        if (task == null)
            throw new ArgumentException("Task not found.");

        // Check for duplicate attachment
        var existing = await _context.TaskDocuments
            .AnyAsync(td => td.TaskId == taskId && td.DocumentId == documentId);
        if (existing)
            throw new InvalidOperationException("Document is already attached to this task.");

        var taskDocument = new TaskDocument
        {
            TaskId = taskId,
            DocumentId = documentId,
            AttachedDate = DateTime.UtcNow
        };

        _context.TaskDocuments.Add(taskDocument);

        // Auto-associate document with task's project
        if (task.ProjectId.HasValue && !document.ProjectId.HasValue)
        {
            document.ProjectId = task.ProjectId;
            document.UpdatedDate = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
    }

    public async Task<List<Document>> GetTaskDocumentsAsync(int taskId, int requestingUserId)
    {
        return await _context.TaskDocuments
            .Where(td => td.TaskId == taskId)
            .Include(td => td.Document)
            .ThenInclude(d => d.UploadedByUser)
            .Select(td => td.Document)
            .OrderByDescending(d => d.UploadedDate)
            .ToListAsync();
    }

    public async Task<int> GetUserDocumentCountAsync(int userId)
    {
        return await _context.Documents.CountAsync(d => d.UploadedByUserId == userId);
    }

    public async Task<bool> CanUserAccessDocumentAsync(int documentId, int userId)
    {
        var document = await _context.Documents
            .Include(d => d.UploadedByUser)
            .Include(d => d.Project)
            .FirstOrDefaultAsync(d => d.DocumentId == documentId);

        if (document == null) return false;

        var user = await _context.Users.FindAsync(userId);
        if (user == null) return false;

        return await CanUserAccessDocumentInternalAsync(document, user);
    }

    private async Task<bool> CanUserAccessDocumentInternalAsync(Document document, User user)
    {
        // Owner always has access
        if (document.UploadedByUserId == user.UserId) return true;

        // Admin has full access
        if (user.Role == UserRole.Administrator) return true;

        // Shared with user
        var isShared = await _context.DocumentShares
            .AnyAsync(ds => ds.DocumentId == document.DocumentId && ds.SharedWithUserId == user.UserId);
        if (isShared) return true;

        // Project member has access to project documents
        if (document.ProjectId.HasValue)
        {
            var isMember = await _context.ProjectMembers
                .AnyAsync(pm => pm.ProjectId == document.ProjectId.Value && pm.UserId == user.UserId);
            var isManager = await _context.Projects
                .AnyAsync(p => p.ProjectId == document.ProjectId.Value && p.ProjectManagerId == user.UserId);
            if (isMember || isManager) return true;
        }

        // Team Lead can see team members' documents (except Personal Files)
        if (user.Role == UserRole.TeamLead && document.Category != DocumentCategories.PersonalFiles)
        {
            // Team Lead sees documents from users in the same department
            var isTeamMember = document.UploadedByUser.Department == user.Department;
            if (isTeamMember) return true;
        }

        return false;
    }

    private async Task NotifyProjectMembersAsync(int projectId, int uploadedByUserId, Document document)
    {
        var project = await _context.Projects
            .Include(p => p.ProjectMembers)
            .FirstOrDefaultAsync(p => p.ProjectId == projectId);

        if (project == null) return;

        var uploader = await _context.Users.FindAsync(uploadedByUserId);
        var memberUserIds = project.ProjectMembers
            .Select(pm => pm.UserId)
            .Append(project.ProjectManagerId)
            .Where(uid => uid != uploadedByUserId)
            .Distinct();

        foreach (var memberId in memberUserIds)
        {
            await _notificationService.CreateNotificationAsync(new Notification
            {
                UserId = memberId,
                Title = "New Project Document",
                Message = $"{uploader?.DisplayName} uploaded \"{document.Title}\" to {project.Name}.",
                Type = NotificationType.ProjectDocumentAdded,
                Priority = NotificationPriority.Informational
            });
        }
    }
}
