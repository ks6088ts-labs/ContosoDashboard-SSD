# Tasks: Document Upload and Management

**Input**: Design documents from `/specs/001-document-management/`
**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/

**Tests**: Not included — existing project has no test framework configured and tests were not explicitly requested.

**Organization**: Tasks are grouped by user story to enable independent implementation and testing of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., US1, US2, US3)
- Include exact file paths in descriptions

## Path Conventions

- **Single project**: `ContosoDashboard/` at repository root
- Models in `ContosoDashboard/Models/`
- Services in `ContosoDashboard/Services/`
- Pages in `ContosoDashboard/Pages/`
- Shared components in `ContosoDashboard/Shared/`

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Project configuration for document management feature

- [X] T001 Add FileStorage configuration section (BasePath, MaxFileSizeBytes) to ContosoDashboard/appsettings.json

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Data models, service interfaces, and core infrastructure that MUST be complete before ANY user story can be implemented

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

### Models

- [X] T002 [P] Create Document entity with all fields, data annotations, and index attributes per data-model.md in ContosoDashboard/Models/Document.cs
- [X] T003 [P] Create DocumentShare entity with fields, unique constraint on (DocumentId, SharedWithUserId), and data annotations in ContosoDashboard/Models/DocumentShare.cs
- [X] T004 [P] Create DocumentActivityLog entity with fields and data annotations per data-model.md in ContosoDashboard/Models/DocumentActivityLog.cs
- [X] T005 [P] Create TaskDocument join entity with fields, unique constraint on (TaskId, DocumentId), and data annotations in ContosoDashboard/Models/TaskDocument.cs
- [X] T006 Add navigation properties (UploadedDocuments, SharedByDocuments, SharedWithDocuments) to ContosoDashboard/Models/User.cs, Documents collection to ContosoDashboard/Models/Project.cs, and TaskDocuments collection to ContosoDashboard/Models/TaskItem.cs
- [X] T007 Update ApplicationDbContext with Document, DocumentShare, DocumentActivityLog, TaskDocument DbSets, entity relationships, cascade delete rules, and indexes in ContosoDashboard/Data/ApplicationDbContext.cs

### Service Interfaces

- [X] T008 [P] Create IFileStorageService interface with UploadAsync, DeleteAsync, DownloadAsync, ExistsAsync methods in ContosoDashboard/Services/IFileStorageService.cs
- [X] T009 [P] Create IFileScanService interface with ScanFileAsync method and FileScanResult class in ContosoDashboard/Services/IFileScanService.cs
- [X] T010 [P] Create IDocumentService interface with all method signatures per service-contracts.md in ContosoDashboard/Services/IDocumentService.cs
- [X] T011 [P] Create IDocumentActivityService interface with LogActivityAsync and reporting method signatures per service-contracts.md in ContosoDashboard/Services/IDocumentActivityService.cs

### Service Implementations

- [X] T012 Create LocalFileStorageService implementing IFileStorageService with ContentRootPath/AppData/uploads base directory, auto-created subdirectories, and stream-based file operations in ContosoDashboard/Services/LocalFileStorageService.cs
- [X] T013 [P] Create LocalFileScanService implementing IFileScanService using Windows Defender MpCmdRun.exe with best-effort fallback (IsClean=true if scanner unavailable) in ContosoDashboard/Services/LocalFileScanService.cs
- [X] T014 [P] Create DocumentActivityService implementing IDocumentActivityService with LogActivityAsync and GetDocumentActivitiesAsync methods in ContosoDashboard/Services/DocumentActivityService.cs

### Registration and Navigation

- [X] T015 Register IFileStorageService, IFileScanService, IDocumentService, IDocumentActivityService in DI container and add controller support (AddControllers, MapControllers) in ContosoDashboard/Program.cs
- [X] T016 [P] Add Documents navigation link with document icon to ContosoDashboard/Shared/NavMenu.razor

**Checkpoint**: Foundation ready — user story implementation can now begin in parallel

---

## Phase 3: User Story 1 — Upload a Document (Priority: P1) 🎯 MVP

**Goal**: Employees can select files, provide title and category, upload to the dashboard with validation (type, size, virus scan), and see the document in their list immediately.

**Independent Test**: Upload a 5 MB PDF with title "Q4 Report" and category "Reports". Verify success message, document appears in My Documents with correct metadata. Upload a 30 MB file and verify rejection. Upload a .exe file and verify rejection.

### Implementation for User Story 1

- [X] T017 [US1] Implement DocumentService with UploadDocumentAsync including file type validation (.pdf, .doc, .docx, .xls, .xlsx, .ppt, .pptx, .txt, .jpeg, .jpg, .png), size validation (25 MB max), virus scan via IFileScanService, GUID-based file path generation, storage via IFileStorageService, metadata persistence, and activity logging in ContosoDashboard/Services/DocumentService.cs
- [X] T018 [US1] Create DocumentUpload.razor page with InputFile component (multi-file support), metadata form (title, category dropdown with predefined values, description, tags, project selector), upload progress indicator using buffered 10KB chunk reads with StateHasChanged, success/error messages, and file validation feedback in ContosoDashboard/Pages/DocumentUpload.razor

**Checkpoint**: At this point, User Story 1 should be fully functional — users can upload documents with validation and metadata

---

## Phase 4: User Story 2 — Browse, Sort, and Filter My Documents (Priority: P2)

**Goal**: Employees can view all their uploaded documents in a "My Documents" listing with sort and filter controls to locate documents efficiently.

**Independent Test**: Upload 10 documents across 3 categories. Navigate to My Documents. Verify all 10 display with title, category, upload date, file size, and project. Filter by "Reports" category and verify only Reports appear. Sort by date descending and verify order.

### Implementation for User Story 2

- [X] T019 [US2] Implement GetUserDocumentsAsync with category filter, project filter, date range filter, and sort support (title, uploadDate, category, fileSize) with default sort by uploadDate descending in ContosoDashboard/Services/DocumentService.cs
- [X] T020 [US2] Create Documents.razor page with document table/list showing title, category, upload date, file size, and associated project; sort controls for all sortable fields; filter panel with category dropdown, project dropdown, and date range picker in ContosoDashboard/Pages/Documents.razor

**Checkpoint**: At this point, User Stories 1 AND 2 should both work — users can upload and browse documents

---

## Phase 5: User Story 3 — Download and Preview Documents (Priority: P3)

**Goal**: Employees can download any accessible document and preview PDFs and images directly in the browser without downloading.

**Independent Test**: Upload a PDF and a JPEG image. Click Download on each and verify correct file content and filename. Click Preview on the PDF and verify inline display in browser. Click Preview on the JPEG and verify inline display. Attempt preview on a .docx and verify download fallback.

### Implementation for User Story 3

- [X] T021 [US3] Implement DownloadDocumentAsync (returns stream, filename, content type) and GetDocumentByIdAsync (with requesting user access check) in ContosoDashboard/Services/DocumentService.cs
- [X] T022 [US3] Create FileController with authorized GET endpoint for file serving; support preview=true query parameter with Content-Disposition: inline for PDF and images, Content-Disposition: attachment for all other types; validate user access before serving in ContosoDashboard/Controllers/FileController.cs
- [X] T023 [US3] Create DocumentDetails.razor page with document metadata display, preview panel (iframe for PDF, img tag for images), download button, and fallback to download for unsupported preview types in ContosoDashboard/Pages/DocumentDetails.razor

**Checkpoint**: Core document lifecycle complete — upload, browse, download, and preview all functional

---

## Phase 6: User Story 4 — View and Manage Project Documents (Priority: P4)

**Goal**: Project team members see all documents associated with a project on the project detail page. Project Managers can upload documents directly to the project.

**Independent Test**: Associate 5 documents with a project. Navigate to the project detail page as a team member and verify all 5 documents are listed. As a Project Manager, upload a document from the project page and verify it appears for all team members. As a non-member, verify access is denied.

### Implementation for User Story 4

- [X] T024 [US4] Implement GetProjectDocumentsAsync with project membership validation and CanUserAccessDocumentAsync with role-based access control (Employee: own + shared; Team Lead: team excl. Personal Files; PM: managed projects; Admin: all) in ContosoDashboard/Services/DocumentService.cs
- [X] T025 [US4] Add documents section to ProjectDetails.razor with document listing table, Project Manager upload button that pre-selects the project, and access control for non-members in ContosoDashboard/Pages/ProjectDetails.razor

**Checkpoint**: Project-level document organization works independently

---

## Phase 7: User Story 5 — Search for Documents (Priority: P5)

**Goal**: Employees can search documents by title, description, tags, uploader name, or project name, with results filtered to only accessible documents and returned within 2 seconds.

**Independent Test**: Upload documents with varied metadata. Search for "Q4" and verify only matching results appear. Search for a document the user cannot access and verify it is excluded. Verify search returns within 2 seconds.

### Implementation for User Story 5

- [X] T026 [US5] Implement SearchDocumentsAsync searching across Document title, description, tags, uploader display name, and project name with access control filtering (max 100 results) in ContosoDashboard/Services/DocumentService.cs
- [X] T027 [US5] Add search bar to Documents.razor page with search input field, search button, and search results display integrated with the existing document listing in ContosoDashboard/Pages/Documents.razor

**Checkpoint**: Users can find documents via search in addition to browsing

---

## Phase 8: User Story 6 — Edit and Replace Documents (Priority: P6)

**Goal**: Document owners can edit metadata (title, description, category, tags) and replace the file content while preserving the document record. Non-owners cannot edit.

**Independent Test**: Upload a document. Edit the title from "Draft Report" to "Final Report" and verify the change persists. Replace the file with a new version and verify download returns new content while preserving original upload date. As a different user, verify edit option is not available.

### Implementation for User Story 6

- [X] T028 [US6] Implement UpdateDocumentMetadataAsync (owner-only, updates title/description/category/tags/UpdatedDate) and ReplaceDocumentFileAsync (owner-only, deletes old file, saves new file, updates file metadata, logs Replace activity) in ContosoDashboard/Services/DocumentService.cs
- [X] T029 [US6] Add edit mode to DocumentDetails.razor with inline metadata edit form (title, description, category dropdown, tags input), file replacement UI with InputFile component, save/cancel buttons, and owner-only visibility checks in ContosoDashboard/Pages/DocumentDetails.razor

**Checkpoint**: Document owners can maintain and update their documents

---

## Phase 9: User Story 7 — Delete Documents (Priority: P7)

**Goal**: Document owners can delete their own documents. Project Managers can delete any document within their projects. Deletion requires explicit confirmation and is permanent.

**Independent Test**: Upload a document, click Delete, confirm, and verify it is permanently removed from all views and search. Click Delete and cancel, and verify document remains. As a Project Manager, delete a team member's project document. As a regular employee, verify delete option is hidden for others' documents.

### Implementation for User Story 7

- [X] T030 [US7] Implement DeleteDocumentAsync with authorization (owner, PM for project docs, Admin), file deletion via IFileStorageService, cascade removal of shares and task attachments, and Delete activity logging in ContosoDashboard/Services/DocumentService.cs
- [X] T031 [US7] Add delete button to DocumentDetails.razor with confirmation dialog modal, role-based visibility (owner and PM only), cancel option, and success redirect to Documents page in ContosoDashboard/Pages/DocumentDetails.razor

**Checkpoint**: Full document lifecycle management complete — create, read, update, delete

---

## Phase 10: User Story 8 — Share Documents with Users (Priority: P8)

**Goal**: Document owners can share documents with specific users. Recipients receive an in-app notification and the document appears in their "Shared with Me" section.

**Independent Test**: Share a document with another user. Verify recipient sees the document in "Shared with Me" and receives a notification. Verify the recipient can download and preview the shared document.

### Implementation for User Story 8

- [X] T032 [US8] Implement ShareDocumentAsync (owner-only, creates DocumentShare record, sends DocumentShared notification, logs Share activity, prevents duplicate shares) and GetSharedWithUserDocumentsAsync in ContosoDashboard/Services/DocumentService.cs
- [X] T033 [US8] Add share dialog to DocumentDetails.razor with user selector dropdown, share button, current shares list, and owner-only visibility in ContosoDashboard/Pages/DocumentDetails.razor
- [X] T034 [P] [US8] Create SharedDocuments.razor page listing documents shared with the current user with title, shared by, shared date, and download/preview actions in ContosoDashboard/Pages/SharedDocuments.razor

**Checkpoint**: Collaboration via document sharing is functional

---

## Phase 11: User Story 9 — Task and Dashboard Integration (Priority: P9)

**Goal**: Users can attach documents to tasks (automatic project association), upload documents from task detail pages, and see a "Recent Documents" widget on the dashboard home page.

**Independent Test**: Attach a document to a task and verify it appears in the task view and is associated with the correct project. Upload a new document from a task page and verify linkage. Verify the dashboard home page shows the 5 most recent documents.

### Implementation for User Story 9

- [X] T035 [US9] Implement AttachDocumentToTaskAsync (auto-associates document with task's project), GetTaskDocumentsAsync, GetRecentDocumentsAsync (returns last N documents for user), and GetUserDocumentCountAsync in ContosoDashboard/Services/DocumentService.cs
- [X] T036 [US9] Add document attachment section to task detail view in Tasks.razor with attached documents listing, attach existing document selector, upload new document from task with auto-project association in ContosoDashboard/Pages/Tasks.razor
- [X] T037 [P] [US9] Add Recent Documents widget showing last 5 uploaded documents and document count to summary cards on dashboard home page in ContosoDashboard/Pages/Index.razor

**Checkpoint**: Documents are integrated with tasks and the dashboard overview

---

## Phase 12: User Story 10 — Activity Tracking and Audit Reports (Priority: P10)

**Goal**: All document activities are logged with timestamps and user identity. Administrators can generate reports showing most uploaded types, most active uploaders, and activity patterns.

**Independent Test**: Perform several document operations (upload, download, delete, share). As an Administrator, navigate to the reports page and verify all actions are reflected with correct timestamps and user names. Verify "Most Active Uploaders" ranking.

### Implementation for User Story 10

- [X] T038 [US10] Implement GetMostUploadedFileTypesAsync, GetMostActiveUploadersAsync, and GetActivityReportAsync (with date range and action type filters) in ContosoDashboard/Services/DocumentActivityService.cs
- [X] T039 [US10] Create DocumentReports.razor with admin-only access, activity log table with filters, most uploaded file types chart/table, most active uploaders ranking, and date range selector in ContosoDashboard/Pages/DocumentReports.razor

**Checkpoint**: Full audit trail and administrative reporting available

---

## Phase 13: Polish & Cross-Cutting Concerns

**Purpose**: Improvements that affect multiple user stories

- [X] T040 [P] Add document-related CSS styles for upload progress bar, document cards, preview panel, filter controls, confirmation dialogs, and responsive layout in ContosoDashboard/wwwroot/css/site.css
- [X] T041 Run quickstart.md validation to verify all phases work end-to-end (build, database schema, navigation, authorization, file storage paths, GUID filenames)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — can start immediately
- **Foundational (Phase 2)**: Depends on Setup completion — BLOCKS all user stories
- **User Stories (Phase 3–12)**: All depend on Foundational phase completion
  - User stories can proceed in parallel (if staffed)
  - Or sequentially in priority order (P1 → P2 → … → P10)
  - US3 depends on US1 (needs uploaded documents to download/preview)
  - US4 depends on US1 (needs uploaded documents to associate with projects)
  - US5 depends on US2 (extends the Documents.razor page)
  - US6, US7, US8 depend on US3 (extend DocumentDetails.razor)
  - US9 depends on US1 (needs uploaded documents to attach)
  - US10 depends on foundational DocumentActivityService (logging integrated across all stories)
- **Polish (Phase 13)**: Can begin after Phase 3; complete after all desired user stories are done

### User Story Dependencies

- **US1 (P1)**: Can start after Foundational (Phase 2) — No story dependencies
- **US2 (P2)**: Can start after Foundational — Independently testable after US1 provides documents
- **US3 (P3)**: Can start after Foundational — Independently testable after US1 provides documents
- **US4 (P4)**: Can start after Foundational — Independently testable with project-associated documents
- **US5 (P5)**: Depends on US2 (extends Documents.razor) — Independently testable
- **US6 (P6)**: Depends on US3 (extends DocumentDetails.razor) — Independently testable
- **US7 (P7)**: Depends on US3 (extends DocumentDetails.razor) — Can implement after US6
- **US8 (P8)**: Depends on US3 (extends DocumentDetails.razor) — Independently testable
- **US9 (P9)**: Can start after Foundational — Independently testable
- **US10 (P10)**: Can start after Foundational — Independently testable

### Within Each User Story

- Service methods before page components
- Core implementation before integration features
- Story complete before moving to next priority

### Parallel Opportunities

- **Phase 2**: T002–T005 (4 models) can run in parallel; T008–T011 (4 interfaces) can run in parallel; T013–T014 can run in parallel with T012
- **Phase 3**: T017 must complete before T018 (service before page)
- **Phase 10 (US8)**: T034 (SharedDocuments.razor) can run in parallel with T033 (share UI on DocumentDetails)
- **Phase 11 (US9)**: T037 (Index.razor widget) can run in parallel with T036 (Tasks.razor)
- **Phase 13**: T040 (CSS) can run at any time after Phase 2

---

## Parallel Example: Foundational Phase

```text
# Batch 1 — All model files in parallel:
T002: Create Document model in ContosoDashboard/Models/Document.cs
T003: Create DocumentShare model in ContosoDashboard/Models/DocumentShare.cs
T004: Create DocumentActivityLog model in ContosoDashboard/Models/DocumentActivityLog.cs
T005: Create TaskDocument model in ContosoDashboard/Models/TaskDocument.cs

# Batch 2 — After models, update existing files:
T006: Add navigation properties to User.cs, Project.cs, TaskItem.cs
T007: Update ApplicationDbContext with all new entities

# Batch 3 — All interfaces in parallel:
T008: Create IFileStorageService interface
T009: Create IFileScanService interface
T010: Create IDocumentService interface
T011: Create IDocumentActivityService interface

# Batch 4 — Implementations (some in parallel):
T012: Create LocalFileStorageService
T013: Create LocalFileScanService (parallel with T012)
T014: Create DocumentActivityService (parallel with T012)

# Batch 5 — Registration and navigation:
T015: Register services in Program.cs
T016: Add Documents nav link (parallel with T015)
```

## Parallel Example: User Story 8 — Share Documents

```text
# Sequential — service first:
T032: Implement ShareDocumentAsync and GetSharedWithUserDocumentsAsync

# Parallel — two pages can be built at the same time:
T033: Add share dialog to DocumentDetails.razor
T034: Create SharedDocuments.razor page
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup
2. Complete Phase 2: Foundational (CRITICAL — blocks all stories)
3. Complete Phase 3: User Story 1 — Upload a Document
4. **STOP and VALIDATE**: Upload files with various types and sizes, verify validation and storage
5. Deploy/demo if ready

### Incremental Delivery

1. Complete Setup + Foundational → Foundation ready
2. Add US1 (Upload) → Test independently → Deploy/Demo (**MVP!**)
3. Add US2 (Browse) → Test independently → Deploy/Demo
4. Add US3 (Download/Preview) → Test independently → Deploy/Demo
5. Add US4 (Project Docs) → Test independently → Deploy/Demo
6. Add US5 (Search) → Test independently → Deploy/Demo
7. Add US6 (Edit/Replace) → Test independently → Deploy/Demo
8. Add US7 (Delete) → Test independently → Deploy/Demo
9. Add US8 (Share) → Test independently → Deploy/Demo
10. Add US9 (Task/Dashboard) → Test independently → Deploy/Demo
11. Add US10 (Audit Reports) → Test independently → Deploy/Demo
12. Each story adds value without breaking previous stories

### Parallel Team Strategy

With multiple developers:

1. Team completes Setup + Foundational together
2. Once Foundational is done:
   - Developer A: US1 (Upload) → US2 (Browse) → US5 (Search)
   - Developer B: US3 (Download/Preview) → US6 (Edit) → US7 (Delete)
   - Developer C: US4 (Project Docs) → US8 (Share) → US9 (Integration)
   - Developer D: US10 (Audit Reports) → Polish
3. Stories complete and integrate independently

---

## Notes

- [P] tasks = different files, no dependencies
- [Story] label maps task to specific user story for traceability
- Each user story should be independently completable and testable
- Commit after each task or logical group
- Stop at any checkpoint to validate story independently
- Tests not included — project uses manual testing (no test framework configured)
- Activity logging (DocumentActivityService.LogActivityAsync) is integrated into each story's service methods as they are built
- Files are stored outside wwwroot using GUID filenames — never use user-supplied filenames in paths
