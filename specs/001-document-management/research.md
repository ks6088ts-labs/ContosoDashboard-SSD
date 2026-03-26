# Research: Document Upload and Management

**Feature**: 001-document-management
**Date**: 2026-03-26
**Status**: Complete

## Topic 1: Blazor Server File Upload Pattern

**Decision**: Use the `InputFile` Blazor component with `OpenReadStream(maxAllowedSize: 25 * 1024 * 1024)`, streaming directly to a `FileStream` on disk. Show progress via a buffered read loop (10 KB chunks) calling `StateHasChanged()` after each chunk.

**Rationale**: `InputFile` handles file uploads entirely within the Blazor SignalR circuit — no separate controller endpoint is needed for the upload itself. Streaming to disk avoids holding the entire file in memory. Buffered reads allow progress tracking without additional JavaScript. Kestrel's default `MaxRequestBodySize` (~28.6 MB) covers 25 MB files, but should be set explicitly via configuration for clarity.

**Alternatives Considered**:

- **Controller-based upload (multipart form)**: Adds a separate endpoint and breaks out of the Blazor component model. Useful for very large files or non-Blazor clients, but unnecessary here since the only client is the Blazor Server UI.
- **JavaScript interop for upload**: Adds complexity and requires custom JS. Not needed since `InputFile` provides native support.
- **SignalR hub streaming**: Low-level and requires custom protocol. `InputFile` already handles this.

**Key Configuration**:

- Set `MaximumReceiveMessageSize` on the SignalR hub if needed (default 32 KB may need adjustment for metadata, but file content streams separately).
- Keep `MaximumParallelInvocationsPerClient` at 1 (default) to prevent concurrent upload issues.

## Topic 2: Local File Storage Security

**Decision**: Store files in `{ContentRootPath}/AppData/uploads/{userId}/{projectId|"personal"}/{guid}.{ext}`. Use GUID-based filenames exclusively — never use user-supplied filenames in the file path. Serve files through a controller endpoint that performs authorization checks.

**Rationale**: Files stored outside `wwwroot` are not directly accessible via HTTP, which enforces that every download goes through an authorization check. GUID filenames eliminate path traversal risks entirely. The directory structure by userId and projectId provides logical organization that maps directly to Azure blob name patterns for future migration.

**Alternatives Considered**:

- **Store in wwwroot with access restrictions**: Relies on middleware configuration for security, which is fragile and hard to audit. Files outside wwwroot are inherently inaccessible.
- **Database BLOB storage**: Bloats the SQLite database and degrades query performance. Filesystem storage is standard practice for files this size.
- **Flat directory (no userId/projectId hierarchy)**: Simpler but makes manual inspection and cleanup harder, and doesn't map as well to Azure blob containers.

**Upload Sequence**: Generate unique path → Save file to disk → Save metadata to database. This prevents orphaned database records if the file save fails, and prevents duplicate key errors from empty paths.

## Topic 3: IFileStorageService Interface Design

**Decision**: Stream-based interface with four methods:

- `Task UploadAsync(string relativePath, Stream content, string contentType)` — stores file content at the given path
- `Task DeleteAsync(string relativePath)` — removes the file at the given path
- `Task<Stream> DownloadAsync(string relativePath)` — returns a readable stream for the file
- `Task<bool> ExistsAsync(string relativePath)` — checks whether a file exists at the path

The `relativePath` uses the pattern `{userId}/{projectId}/{guid}.{ext}`, which maps directly to Azure blob names.

**Rationale**: Stream-based operations avoid loading entire files into memory (important for 25 MB files). The `relativePath` abstraction makes the interface storage-agnostic — file paths become blob names when migrating to Azure. `GetUrlAsync` is intentionally omitted because URL construction belongs at the controller layer (local paths differ from Azure SAS URLs).

**Alternatives Considered**:

- **Byte array approach**: Loads entire files into memory, which is problematic for 25 MB files and multiple concurrent uploads.
- **Including GetUrlAsync in the interface**: Would leak storage-specific concerns (local file paths vs Azure SAS URLs). Better handled at the serving layer.
- **Separate upload/metadata in interface**: Over-engineering — the storage layer should only handle file bytes, not metadata.

## Topic 4: EF Core SQLite Document Model

**Decision**: Use integer `DocumentId` primary key (consistent with existing `UserId`, `ProjectId`, `TaskId` pattern). Store category as a text string (not an integer enum). Use `MaxLength(255)` for the `FileType` field to accommodate long MIME type strings (Office MIME types can reach 73+ characters). Use `MaxLength(500)` for `FilePath` to accommodate GUID-based paths.

**Rationale**: Integer keys match the existing data model convention. Text-based categories are simpler to understand and debug than integer enums, and the stakeholder doc explicitly requires text values. The 255-character FileType field handles the longest known MIME types with margin.

**Alternatives Considered**:

- **GUID primary keys**: Would be inconsistent with existing User (int), Project (int), TaskItem (int) conventions. The stakeholder doc explicitly requires integer DocumentId.
- **Enum-based category**: Would require mapping integers to display strings and maintaining the enum in sync with the database. Text values are self-describing and explicitly required.
- **Shorter FileType field**: Office MIME types like `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet` are 73 characters. A smaller field risks truncation.

**Index Strategy**:

- `UploadedByUserId` — for "My Documents" queries
- `ProjectId` — for project document views
- `(UploadedByUserId, Category)` — for filtered document lists
- `UploadedDate` — for sorting and date range filters

## Topic 5: In-Browser Document Preview

**Decision**: Serve preview-capable files (PDF, JPEG, PNG) via a controller endpoint with `Content-Disposition: inline` and the appropriate `Content-Type` header. Use a `?preview=true` query parameter to distinguish preview requests from download requests. For unsupported file types (Word, Excel, PowerPoint, text), fall back to `Content-Disposition: attachment` (download).

**Rationale**: Modern browsers have built-in PDF viewers and native image rendering — no additional JavaScript libraries are needed. The controller endpoint already exists for authorization, so adding preview support is a matter of setting the correct headers. The `?preview=true` parameter provides a clean API distinction.

**Alternatives Considered**:

- **PDF.js library**: Adds a JavaScript dependency for functionality browsers already provide natively. Only needed if custom PDF rendering is required.
- **Embedded iframe/object**: Works but the controller endpoint approach with inline disposition is cleaner and more compatible.
- **Preview all file types**: Word/Excel preview requires server-side rendering (e.g., LibreOffice headless), which adds significant complexity. Out of scope for initial release.

## Topic 6: Virus/Malware Scanning in Offline Environment

**Decision**: Implement an `IFileScanService` interface with a `LocalFileScanService` that uses Windows Defender's `MpCmdRun.exe` command-line scanner. Exit code 0 = clean, exit code 2 = threat detected. Implement as best-effort: if the scanner is unavailable (non-Windows environment, Defender not installed), log a warning and allow the upload to proceed.

**Rationale**: Windows Defender is pre-installed on all Windows systems and provides command-line scanning without additional software installation. The interface abstraction allows swapping to ClamAV or a cloud-based scanner in the future. Best-effort scanning is appropriate for a training environment — hard-blocking would prevent the feature from working on systems without Defender.

**Alternatives Considered**:

- **ClamAV**: Cross-platform and open source, but requires separate installation and daemon management. Adds operational complexity inappropriate for a training environment.
- **AMSI integration**: .NET-native Windows Antimalware Scan Interface. More tightly integrated but more complex to implement and Windows-only.
- **Skip scanning entirely**: Would leave FR-007 unimplemented. The interface abstraction allows a no-op implementation if needed while keeping the architecture ready for real scanning.
- **Hard-fail if scanner unavailable**: Would break the feature on non-Windows or systems without Defender. Best-effort is more practical for training.

## Summary of Key Decisions

| Area | Decision | Key Reason |
|------|----------|------------|
| File Upload | `InputFile` component with streamed writes | Native Blazor, no extra endpoints |
| File Storage | Local filesystem in `AppData/uploads/` | Security (outside wwwroot), maps to Azure blobs |
| Storage Interface | Stream-based `IFileStorageService` | Memory-efficient, storage-agnostic |
| Database Keys | Integer `DocumentId` | Consistent with existing `UserId`/`ProjectId` |
| Category Storage | Text string, not enum | Stakeholder requirement, simpler |
| Preview | Controller with `Content-Disposition: inline` | Browser-native PDF/image rendering |
| Virus Scanning | Windows Defender `MpCmdRun.exe`, best-effort | Pre-installed, interface-abstracted |
| File Serving | Controller endpoint with auth checks | Required since files are outside wwwroot |
