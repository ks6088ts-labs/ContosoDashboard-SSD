# Implementation Plan: Document Upload and Management

**Branch**: `001-document-management` | **Date**: 2026-03-26 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/001-document-management/spec.md`

## Summary

Add document upload and management capabilities to the ContosoDashboard Blazor Server application. Users can upload files (PDF, Office, images, text) up to 25 MB with metadata, browse/filter/search their documents, download/preview files, share with other users, and attach documents to tasks and projects. Implementation uses local filesystem storage behind an `IFileStorageService` abstraction for future Azure Blob migration, SQLite via EF Core for metadata, and follows the existing service/model/page architecture.

## Technical Context

**Language/Version**: C# / .NET 8.0
**Primary Dependencies**: ASP.NET Core Blazor Server, Entity Framework Core 8.0, Microsoft.EntityFrameworkCore.Sqlite
**Storage**: SQLite (metadata) + local filesystem (file content via `IFileStorageService` abstraction)
**Testing**: Manual testing (existing project has no test framework configured)
**Target Platform**: Windows/Linux server (offline-capable, no cloud dependency)
**Project Type**: Single Blazor Server web application
**Performance Goals**: Upload ≤30s for 25 MB; page load ≤2s for 500 documents; search ≤2s; preview ≤3s
**Constraints**: Offline-only (no cloud services); local filesystem storage; integer PKs for consistency; text-based category values (not enums); `IFileStorageService` interface for future cloud swap; GUID-based filenames for security
**Scale/Scope**: All Contoso employees (~4 roles), up to 500 documents per listing page

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Constitution file is an unfilled template — no project-specific principles or gates are defined. Proceeding without constitution-specific constraints.

**Pre-Phase 0 Status**: PASS (no gates defined)
**Post-Phase 1 Status**: PASS (no gates defined)

## Project Structure

### Documentation (this feature)

```text
specs/001-document-management/
├── plan.md              # This file
├── research.md          # Phase 0 output
├── data-model.md        # Phase 1 output
├── quickstart.md        # Phase 1 output
├── contracts/           # Phase 1 output
└── tasks.md             # Phase 2 output (/speckit.tasks command)
```

### Source Code (repository root)

```text
ContosoDashboard/
├── Models/
│   ├── Document.cs              # New: Document entity + DocumentCategory constants
│   ├── DocumentShare.cs         # New: Document sharing relationship
│   ├── DocumentActivityLog.cs   # New: Audit log for document actions
│   └── (existing models)
├── Data/
│   └── ApplicationDbContext.cs  # Modified: Add Document, DocumentShare, DocumentActivityLog DbSets
├── Services/
│   ├── IFileStorageService.cs   # New: Storage abstraction interface
│   ├── LocalFileStorageService.cs # New: Local filesystem implementation
│   ├── DocumentService.cs       # New: Document business logic
│   ├── DocumentActivityService.cs # New: Audit logging service
│   └── (existing services)
├── Pages/
│   ├── Documents.razor          # New: My Documents view (browse/sort/filter)
│   ├── DocumentUpload.razor     # New: Upload page
│   ├── DocumentDetails.razor    # New: Preview/edit/share/delete
│   ├── SharedDocuments.razor    # New: Shared with Me view
│   ├── DocumentReports.razor    # New: Admin audit reports
│   ├── ProjectDetails.razor     # Modified: Add project documents section
│   ├── Tasks.razor              # Modified: Add task document attachment
│   └── Index.razor              # Modified: Add Recent Documents widget
├── Shared/
│   └── NavMenu.razor            # Modified: Add Documents nav item
└── wwwroot/
    └── css/
        └── site.css             # Modified: Document-related styles
```

**Structure Decision**: Follows existing single-project Blazor Server architecture. New files placed in existing `Models/`, `Services/`, `Pages/` directories. No new projects or architectural layers introduced.

## Complexity Tracking

No constitution violations to justify — no gates are defined.
