# Quickstart: Document Upload and Management

**Feature**: 001-document-management
**Date**: 2026-03-26

## Prerequisites

- .NET 8.0 SDK installed
- ContosoDashboard project builds and runs successfully
- SQLite database initialized (auto-created on first run)

## Implementation Order

Follow the user stories in priority order. Each builds on the previous but is independently testable.

### Phase 1: Foundation (P1–P3)

**Goal**: Upload, browse, download, and preview documents.

1. **Add data model** — Create `Document`, `DocumentShare`, `DocumentActivityLog`, `TaskDocument` entities in `Models/`. Update `ApplicationDbContext` with new `DbSet` properties and relationships. Add new `NotificationType` enum values.

2. **Add storage services** — Create `IFileStorageService` interface and `LocalFileStorageService` implementation. Create `IFileScanService` interface and `LocalFileScanService` implementation. Register in `Program.cs`.

3. **Add document service** — Create `IDocumentService` interface and `DocumentService` implementation. Register in `Program.cs`. Implement upload with validation, file storage, and metadata persistence.

4. **Add upload page** — Create `DocumentUpload.razor` with `InputFile` component, metadata form (title, category, description, tags, project selector), progress indicator, and success/error messages.

5. **Add documents page** — Create `Documents.razor` with document listing, sort controls (title, date, category, size), and filter controls (category, project, date range).

6. **Add file serving endpoint** — Create a controller endpoint for serving files with authorization checks. Support `?preview=true` for inline display (PDF, images) and download for all types.

7. **Add document details page** — Create `DocumentDetails.razor` with preview/download buttons, metadata display, and action buttons.

8. **Update navigation** — Add "Documents" link to `NavMenu.razor`.

### Phase 2: Organization (P4–P5)

**Goal**: Project documents view and search.

1. **Add project documents section** — Modify `ProjectDetails.razor` to display project-associated documents and allow Project Managers to upload from the project page.

2. **Add document search** — Add search functionality to the documents page, searching across title, description, tags, uploader name, and project name with access control filtering.

### Phase 3: Management (P6–P7)

**Goal**: Edit metadata, replace files, and delete documents.

1. **Add edit metadata** — Extend `DocumentDetails.razor` with edit form for title, description, category, and tags. Only visible to document owner.

2. **Add file replacement** — Add file replacement UI to `DocumentDetails.razor`. Delete old file, save new file, update metadata.

3. **Add document deletion** — Add delete button with confirmation dialog to `DocumentDetails.razor`. Implement access control for owner and Project Manager roles.

### Phase 4: Collaboration (P8)

**Goal**: Share documents with users and notifications.

1. **Add document sharing** — Add share UI to `DocumentDetails.razor` with user selector. Create `DocumentShare` records and send notifications.

2. **Add shared documents view** — Create `SharedDocuments.razor` showing documents shared with the current user.

### Phase 5: Integration (P9)

**Goal**: Task attachments and dashboard widgets.

1. **Add task document attachment** — Modify `Tasks.razor` (task details) to show attached documents and allow attaching/uploading documents.

2. **Add dashboard widget** — Modify `Index.razor` to show "Recent Documents" widget and add document count to summary cards.

### Phase 6: Audit (P10)

**Goal**: Activity tracking and admin reports.

1. **Add activity service** — Create `IDocumentActivityService` and implementation. Integrate activity logging into all document operations.

2. **Add admin reports page** — Create `DocumentReports.razor` with reports for most uploaded types, most active uploaders, and activity log.

## Verification Checklist

After each phase, verify:

- [ ] Application compiles without errors
- [ ] Database schema is created correctly (delete `.db` file and restart to test)
- [ ] New pages are accessible via navigation
- [ ] Authorization rules prevent unauthorized access
- [ ] Files are stored in `AppData/uploads/` (not in `wwwroot/`)
- [ ] File paths use GUIDs (no user-supplied filenames on disk)

## Key Configuration

Add to `appsettings.json`:

```json
{
  "FileStorage": {
    "BasePath": "AppData/uploads",
    "MaxFileSizeBytes": 26214400
  }
}
```

## Running the Application

```shell
cd ContosoDashboard
dotnet run
```

Navigate to `https://localhost:5001` (or the configured port). Log in with a seed user (e.g., `admin@contoso.com`) and navigate to Documents.
