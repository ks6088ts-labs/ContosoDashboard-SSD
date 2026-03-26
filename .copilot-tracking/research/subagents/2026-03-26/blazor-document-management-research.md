# Blazor Server Document Management — Technical Research

**Status**: Complete
**Date**: 2026-03-26
**Context**: ContosoDashboard-SSD — Blazor Server (.NET 8), SQLite via EF Core, cookie-based auth, fully offline

---

## Topic 1: Blazor Server File Upload Pattern

### Research Questions

- Best practices for uploading files up to 25 MB in Blazor Server
- InputFile component vs controller endpoint
- Upload progress in Blazor Server
- Maximum request size configuration in Kestrel/ASP.NET Core

### Decision

Use the **InputFile component** with `IBrowserFile.OpenReadStream()` streaming directly to a `FileStream` on disk.
Show upload progress by reading in buffered chunks (e.g., 10 KB buffer) and calling `StateHasChanged()`.
Configure Kestrel `MaxRequestBodySize` to at least 26,214,400 bytes (25 MB + overhead).

### Rationale

**InputFile is the recommended Blazor Server approach** per Microsoft documentation. In Blazor Server, file data streams over the SignalR connection into server-side .NET code. Key points from official docs:

1. **Stream to disk, not memory** — For files up to 25 MB, use `file.OpenReadStream(maxFileSize).CopyToAsync(fileStream)` to write directly to a `FileStream`. Never buffer entire 25 MB files in `MemoryStream` — this creates DoS risk and degrades performance.

2. **`OpenReadStream` default is 500 KB** — Must pass explicit `maxAllowedSize` parameter: `file.OpenReadStream(maxAllowedSize: 25 * 1024 * 1024)`. Without this, any file over 500 KB throws an exception.

3. **Upload progress** — Microsoft's FileUpload3 example demonstrates progress using a manual buffer loop:

   ```csharp
   var buffer = new byte[1024 * 10]; // 10 KB buffer
   while ((bytesRead = await readStream.ReadAsync(buffer)) != 0)
   {
       totalRead += bytesRead;
       await writeStream.WriteAsync(buffer, 0, bytesRead);
       progressPercent = Decimal.Divide(totalRead, file.Size);
       StateHasChanged();
   }
   ```

   This enables real-time progress display. A 10 KB buffer gives good granularity without excessive `StateHasChanged()` calls.

4. **No separate controller needed** — A controller endpoint would require HTTP POST from the Blazor component, adding unnecessary CORS, antiforgery, and complexity. The InputFile component handles everything within the SignalR circuit.

5. **Configuration required**:
   - Kestrel `MaxRequestBodySize`: Default is ~28.6 MB (30,000,000 bytes) — sufficient for 25 MB files, but explicitly set to be safe.
   - SignalR `MaximumReceiveMessageSize`: The first message (file metadata, not content) rarely exceeds this, but increase if users upload many files simultaneously.
   - `MaximumParallelInvocationsPerClient` must remain at 1 (default) — increasing it breaks file uploads in Blazor Server.

### Configuration Code

```csharp
// Program.cs — Kestrel max request body size
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 26_214_400; // ~25 MB
});

// SignalR hub options (only if needed for large file batches)
builder.Services.AddServerSideBlazor()
    .AddHubOptions(options =>
    {
        options.MaximumReceiveMessageSize = 128 * 1024; // 128 KB for metadata messages
    });
```

### Alternatives Considered

| Alternative | Why Not |
|---|---|
| Controller endpoint (IFormFile) | Adds complexity (antiforgery, separate HTTP POST, CORS). InputFile handles everything in-circuit. Only needed for WebAssembly or cross-app uploads. |
| JavaScript interop custom uploader | Over-engineering for this scenario. InputFile component is purpose-built for Blazor. |
| Read entire file to MemoryStream | DoS risk for 25 MB files. Microsoft explicitly warns against this for large files. |
| LazyBrowserFileStream pattern | Only needed when opening multiple files before reading them. For sequential per-file processing, standard OpenReadStream suffices. |

---

## Topic 2: Local File Storage Security

### Research Questions

- Best practices for storing files outside wwwroot
- GUID-based filenames for path traversal prevention
- Serving files through authorized controller endpoints
- Directory structure pattern

### Decision

Store files in `{ContentRootPath}/AppData/uploads/{userId}/{projectId|personal}/{guid}.{ext}`.
Use GUID-based filenames exclusively.
Serve files through an authorized MVC controller endpoint (not static files).

### Rationale

1. **Outside wwwroot** — Microsoft documentation explicitly recommends: "Upload files to a dedicated file upload area, preferably to a non-system drive. A dedicated location makes it easier to impose security restrictions. Disable execute permissions on the file upload location." Storing in `AppData/uploads` beneath the content root keeps files server-only.

2. **GUID-based filenames** — Never use client-supplied filenames in file paths. Microsoft's guidance: "Create a safe file name using `Path.GetRandomFileName()` or a GUID." Using `{Guid.NewGuid()}.{ext}` prevents:
   - Path traversal attacks (`../../etc/passwd`)
   - Filename collision between users
   - Information disclosure through filenames

3. **Controller endpoint for serving** — Files outside wwwroot require a controller or minimal API endpoint to serve them. This enables:
   - Authorization checks before file access
   - Proper Content-Type and Content-Disposition headers
   - Audit logging of downloads

4. **Directory structure `{userId}/{projectId|"personal"}/{guid}.{ext}`** —
   - Organizes files logically for potential bulk operations (user deletion, project cleanup)
   - Same pattern maps directly to Azure blob names for future migration
   - `{userId}` directory prevents cross-user file enumeration
   - `{projectId}` or `"personal"` subdirectory aligns with the document's logical grouping
   - Total path length is well within OS limits (e.g., `1/5/a1b2c3d4-e5f6-7890-abcd-ef1234567890.pdf`)

5. **Upload sequence**: Generate unique path → Save file to disk → Save metadata to database. This prevents orphaned database records if file save fails.

### Alternatives Considered

| Alternative | Why Not |
|---|---|
| Store in wwwroot subfolder | Files would be publicly accessible. No authorization check possible via static file middleware. |
| Store file content in database (BLOB) | Microsoft warns against this for large files — degrades database performance. Only suitable for small thumbnails (<100 KB). |
| Hash-based filenames (SHA-256 of content) | Collision handling is complex with identical files. GUID is simpler and guaranteed unique. |
| Flat directory (all files in one folder) | Doesn't scale; harder to manage per-user or per-project cleanup. OS performance degrades with too many files in a single directory. |

---

## Topic 3: IFileStorageService Interface Design

### Research Questions

- Interface methods for future Azure Blob Storage migration
- UploadAsync, DeleteAsync, DownloadAsync, GetUrlAsync design
- Stream-based vs byte-array approaches
- Return types and error handling patterns

### Decision

Design a stream-based `IFileStorageService` interface with four core methods.
Return a `FileStorageResult` wrapper for upload operations.
Use `Stream` returns for downloads.

### Rationale

1. **Stream-based approach** — Streams avoid loading entire files into memory. Microsoft explicitly recommends streaming to `FileStream` for files in this size range. A stream-based interface also maps directly to Azure Blob Storage's `UploadBlobAsync(stream)` and `DownloadStreamingAsync()`.

2. **Four core methods align with CRUD and the spec requirement**:
   - `UploadAsync` — saves file content from a stream
   - `DeleteAsync` — removes a file by its storage path
   - `DownloadAsync` — returns a stream for reading file content
   - `GetUrlAsync` — returns a URL/path for accessing the file (local: controller route; Azure: SAS URL)

3. **CancellationToken on all async methods** — Supports upload cancellation and request timeouts.

### Recommended Interface

```csharp
public interface IFileStorageService
{
    /// <summary>
    /// Uploads file content to storage. Returns the relative storage path.
    /// </summary>
    Task<string> UploadAsync(
        string relativePath,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a file from storage.
    /// </summary>
    Task DeleteAsync(
        string relativePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads file content as a stream.
    /// </summary>
    Task<Stream> DownloadAsync(
        string relativePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if a file exists in storage.
    /// </summary>
    Task<bool> ExistsAsync(
        string relativePath,
        CancellationToken cancellationToken = default);
}
```

Key design notes:

- `relativePath` is the `{userId}/{projectId}/{guid}.{ext}` pattern — works as both a local filesystem relative path and an Azure blob name.
- `UploadAsync` returns the `relativePath` back (confirming storage location). The caller generates the path before calling upload.
- `contentType` parameter supports setting correct MIME types on Azure blobs.
- No `GetUrlAsync` in the interface — URL construction is a concern of the controller/endpoint, not the storage service. For Azure migration, a separate method could be added.
- `ExistsAsync` added for file replacement validation.

### Alternatives Considered

| Alternative | Why Not |
|---|---|
| Byte-array based (`byte[]` instead of `Stream`) | Loads entire file into memory. Not scalable for 25 MB files. Microsoft warns against this pattern. |
| Return `FileStorageResult` wrapper object | Added complexity for this use case. A simple `string` path return is sufficient. Errors should throw exceptions. |
| Include `GetUrlAsync` in interface | URL generation differs significantly between local (controller routes) and Azure (SAS tokens with expiry). Better handled at the controller/service layer. Could be added later if needed. |
| Generic `IStorageService<T>` | Over-engineering. Only one storage type (file) is needed. |

---

## Topic 4: EF Core SQLite Considerations for Document Metadata

### Research Questions

- Integer primary keys for consistency
- Category as text (not enum)
- FileType field sizing for MIME types
- FilePath field sizing
- Index strategies

### Decision

Use integer `DocumentId`, store category as `string` (text), `FileType` as `MaxLength(255)`, `FilePath` as `MaxLength(500)`, and create composite indexes for common query patterns.

### Rationale

1. **Integer primary keys** — The existing codebase uses `int` keys consistently:
   - `User.UserId` (int)
   - `Project.ProjectId` (int)
   - `TaskItem.TaskItemId` (int)
   SQLite auto-increments integer PKs via `ROWID` affinity, making this the most performant option. The stakeholder doc explicitly requires: "DocumentId must be integer (not GUID) for consistency with existing User/Project keys."

2. **Category as text** — The stakeholder doc states: "Category must store text values (not integer enum) for simplicity." Storing category as a string ("Project Documents", "Personal Files", etc.) avoids:
   - EF Core enum-to-int mapping complexity
   - Database readability issues (seeing `2` instead of `"Reports"`)
   - Migration pain if categories change
   Use `MaxLength(100)` — longest predefined category is "Project Documents" (17 chars), plenty of room.

3. **FileType (MIME type) at MaxLength(255)** — The stakeholder doc warns about long MIME types. Office document MIME types can be long:
   - `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet` (71 chars)
   - `application/vnd.openxmlformats-officedocument.presentationml.presentation` (73 chars)
   255 chars provides safe margin for any standard or custom MIME type.

4. **FilePath at MaxLength(500)** — A typical path like `1/5/a1b2c3d4-e5f6-7890-abcd-ef1234567890.pdf` is ~50 chars. 500 chars provides margin for longer userId/projectId values and future path changes.

5. **Index strategies**:
   - `UploadedByUserId` — "My Documents" queries (most common)
   - `ProjectId` — Project documents view
   - `(UploadedByUserId, Category)` — Filtered document lists
   - `UploadedDate` — Sorting by date
   SQLite handles these efficiently. Composite indexes on common filter+sort combinations improve query performance for the 500-document target.

### Recommended Document Model

```csharp
public class Document
{
    [Key]
    public int DocumentId { get; set; }

    [Required]
    [MaxLength(255)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Required]
    [MaxLength(100)]
    public string Category { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Tags { get; set; }

    [Required]
    [MaxLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string FilePath { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    public string FileType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public DateTime UploadedDate { get; set; } = DateTime.UtcNow;

    [Required]
    public int UploadedByUserId { get; set; }

    public int? ProjectId { get; set; }

    // Navigation properties
    [ForeignKey("UploadedByUserId")]
    public virtual User UploadedByUser { get; set; } = null!;

    [ForeignKey("ProjectId")]
    public virtual Project? Project { get; set; }
}
```

### Recommended Indexes (in OnModelCreating)

```csharp
modelBuilder.Entity<Document>()
    .HasIndex(d => d.UploadedByUserId);

modelBuilder.Entity<Document>()
    .HasIndex(d => d.ProjectId);

modelBuilder.Entity<Document>()
    .HasIndex(d => new { d.UploadedByUserId, d.Category });

modelBuilder.Entity<Document>()
    .HasIndex(d => d.UploadedDate);
```

### Alternatives Considered

| Alternative | Why Not |
|---|---|
| GUID primary key | Inconsistent with existing `int` key pattern. Larger index size in SQLite. Stakeholder explicitly requires `int`. |
| Enum for Category | Stakeholder explicitly requires text. Enums add migration friction if categories change. |
| FileType MaxLength(50) | Too short for Office MIME types (73+ chars). |
| Separate Tags table (many-to-many) | Over-engineering for the initial feature. Comma-separated tags in a string field with LIKE queries is sufficient for the expected volume. Can be refactored later if tag-based queries become performance-critical. |

---

## Topic 5: In-Browser Document Preview

### Research Questions

- Serving PDFs for in-browser preview
- Serving images (JPEG, PNG) for preview
- Unsupported file types fallback
- Content-Type and Content-Disposition headers

### Decision

Serve PDFs and images through a controller endpoint with `Content-Disposition: inline` for preview.
Fall back to download (`Content-Disposition: attachment`) for unsupported types.

### Rationale

1. **PDF preview** — Modern browsers (Chrome, Edge, Firefox) have built-in PDF viewers. Serving a PDF with `Content-Type: application/pdf` and `Content-Disposition: inline` triggers the browser's native PDF viewer. No JavaScript library needed.

2. **Image preview** — JPEG and PNG render natively in all browsers. Serve with appropriate `Content-Type` (`image/jpeg`, `image/png`) and `Content-Disposition: inline`.

3. **Blazor Server integration** — Open preview in an `<iframe>` or a new browser tab pointing to the controller download endpoint with a `?preview=true` query parameter. The controller checks this parameter to decide between `inline` and `attachment` disposition.

4. **Controller endpoint pattern**:

   ```csharp
   [HttpGet("api/documents/{documentId}/content")]
   [Authorize]
   public async Task<IActionResult> GetContent(int documentId, [FromQuery] bool preview = false)
   {
       // 1. Load document metadata from DB
       // 2. Verify user has access
       // 3. Stream file from IFileStorageService
       // 4. Set Content-Type from document.FileType
       // 5. Set Content-Disposition based on preview flag and file type
       
       var disposition = preview && IsPreviewable(document.FileType)
           ? "inline"
           : $"attachment; filename=\"{document.OriginalFileName}\"";
       
       Response.Headers["Content-Disposition"] = disposition;
       return File(stream, document.FileType);
   }
   
   private static bool IsPreviewable(string contentType)
       => contentType is "application/pdf" or "image/jpeg" or "image/png";
   ```

5. **Unsupported types** — Word, Excel, PowerPoint, and text files fall back to download. The UI shows a "Download" button instead of "Preview" for non-previewable types.

### Alternatives Considered

| Alternative | Why Not |
|---|---|
| PDF.js library for PDF rendering | Adds JavaScript dependency and bundle size. Browser-native PDF viewer is sufficient and simpler. |
| Base64-encode images in `<img src="data:...">` | Memory-intensive for large images. Doesn't work well with authorization. Controller endpoint is more efficient and secure. |
| Embed Office viewer (Google Docs Viewer, etc.) | Requires internet access. App must work offline. |
| Server-side rendering of documents to HTML | Complex, error-prone, and unnecessary. Native browser preview handles PDFs and images perfectly. |

---

## Topic 6: Virus/Malware Scanning in Offline Environment

### Research Questions

- File scanning without cloud services
- Windows Defender / AMSI integration
- ClamAV as local option
- Recommendation for training/offline environment

### Decision

Use **Windows Defender via command-line invocation** (`MpCmdRun.exe`) as the primary scanning option.
Design the `IFileScanService` interface to make the scanning strategy swappable.
For the training environment, implement scanning as a best-effort check that logs warnings rather than hard-blocking.

### Rationale

1. **Windows Defender availability** — Windows Defender is pre-installed on all Windows 10/11 machines. The `MpCmdRun.exe` command-line scanner can scan individual files:

   ```
   "C:\Program Files\Windows Defender\MpCmdRun.exe" -Scan -ScanType 3 -File "{filePath}"
   ```

   Exit codes: 0 = clean, 2 = threat found. This is the simplest offline approach with no additional software installation.

2. **AMSI (Antimalware Scan Interface)** — AMSI is a Windows API that integrates with any installed antimalware product. However:
   - AMSI is a COM-based native API requiring P/Invoke from .NET
   - Primarily designed for scanning scripts and in-memory content, not arbitrary file scanning
   - MpCmdRun.exe is simpler for file-based scanning
   - AMSI could be used as a supplementary check for file content streams

3. **ClamAV** — Open-source, cross-platform antivirus:
   - Requires separate installation and daemon (`clamd`) running
   - .NET client library available (`nClam` NuGet package)
   - Better for Linux/cross-platform deployments
   - Adds operational complexity for a Windows training environment
   - Virus definitions must be updated manually in offline environments

4. **Training environment pragmatism** — The spec states this is a training/offline environment. Virus scanning is required by FR-007, but the implementation should be:
   - Non-blocking if scanning infrastructure is unavailable
   - Logged for audit purposes
   - Behind an `IFileScanService` interface for easy swapping

### Recommended Interface

```csharp
public interface IFileScanService
{
    Task<FileScanResult> ScanAsync(string filePath, CancellationToken cancellationToken = default);
}

public record FileScanResult(bool IsClean, string? ThreatName = null, string? Details = null);
```

### Implementation Strategy

```csharp
public class WindowsDefenderScanService : IFileScanService
{
    public async Task<FileScanResult> ScanAsync(string filePath, CancellationToken ct)
    {
        var mpCmdRunPath = @"C:\Program Files\Windows Defender\MpCmdRun.exe";
        if (!File.Exists(mpCmdRunPath))
        {
            _logger.LogWarning("Windows Defender not found. Skipping scan.");
            return new FileScanResult(IsClean: true, Details: "Scanner not available");
        }

        var process = new Process { /* configure MpCmdRun.exe -Scan -ScanType 3 -File */ };
        // Exit code 0 = clean, 2 = threat found
    }
}
```

### Alternatives Considered

| Alternative | Why Not |
|---|---|
| AMSI direct P/Invoke | Complex native interop. Designed for script/memory scanning, not file scanning. MpCmdRun.exe is simpler. |
| ClamAV daemon | Requires separate installation, daemon management, and offline definition updates. Over-complex for Windows training environment. |
| Cloud-based scanning (VirusTotal, etc.) | Violates offline requirement. |
| No scanning (skip entirely) | Violates FR-007. Even in training, the pattern should demonstrate security best practices. |
| File signature validation only | Not virus scanning — only validates file format headers. Insufficient for FR-007 compliance. |

---

## Follow-on Questions (Discovered During Research)

1. **SignalR hub buffer size** — Should `MaximumReceiveMessageSize` be increased for batch multi-file uploads? Default is 32 KB for metadata messages. Likely sufficient unless uploading 50+ files simultaneously.

2. **File replacement cleanup** — When replacing a document file (FR-019), should the old file be deleted before or after uploading the new one? After is safer (rollback possible if new upload fails).

3. **Concurrent upload handling** — Should the UI allow uploading multiple files simultaneously or process them sequentially? Sequential is simpler and avoids SignalR contention (MaximumParallelInvocationsPerClient must be 1).

---

## References

- Microsoft Docs — ASP.NET Core Blazor File Uploads (.NET 8): <https://learn.microsoft.com/en-us/aspnet/core/blazor/file-uploads?view=aspnetcore-8.0>
- Microsoft Docs — Upload files in ASP.NET Core: <https://learn.microsoft.com/en-us/aspnet/core/mvc/models/file-uploads?view=aspnetcore-8.0>
- Microsoft Docs — Antimalware Scan Interface (AMSI): <https://learn.microsoft.com/en-us/windows/win32/amsi/antimalware-scan-interface-portal>
- Existing codebase: ContosoDashboard/Models/User.cs (int UserId key pattern)
- Existing codebase: ContosoDashboard/Models/Project.cs (int ProjectId key pattern)
- Existing codebase: ContosoDashboard/Data/ApplicationDbContext.cs (index patterns)
- Stakeholder requirements: StakeholderDocs/document-upload-and-management-feature.md
- Feature spec: specs/001-document-management/spec.md
