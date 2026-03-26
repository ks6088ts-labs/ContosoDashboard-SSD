# Data Model: Document Upload and Management

**Feature**: 001-document-management
**Date**: 2026-03-26

## Entity Relationship Overview

```text
User (existing) ──1:N──> Document
User (existing) ──1:N──> DocumentShare (as SharedByUser)
User (existing) ──1:N──> DocumentShare (as SharedWithUser)
User (existing) ──1:N──> DocumentActivityLog
Project (existing) ──1:N──> Document (optional)
TaskItem (existing) ──N:M──> Document (via TaskDocument join)
Document ──1:N──> DocumentShare
Document ──1:N──> DocumentActivityLog
Document ──1:N──> TaskDocument
```

## New Entities

### Document

Represents an uploaded file and its metadata.

| Field | Type | Constraints | Description |
|-------|------|-------------|-------------|
| DocumentId | int | PK, auto-increment | Unique identifier (integer, consistent with existing keys) |
| Title | string | Required, MaxLength(255) | User-provided document title |
| Description | string? | MaxLength(2000) | Optional user-provided description |
| Category | string | Required, MaxLength(100) | Text value: "Project Documents", "Team Resources", "Personal Files", "Reports", "Presentations", "Other" |
| Tags | string? | MaxLength(500) | Comma-separated custom tags |
| FileName | string | Required, MaxLength(255) | Original filename as uploaded by user (display only, never used in file paths) |
| StoredFileName | string | Required, MaxLength(255) | GUID-based filename on disk (e.g., `a1b2c3d4.pdf`) |
| FilePath | string | Required, MaxLength(500) | Relative storage path (e.g., `3/5/a1b2c3d4-e5f6-7890-abcd-ef1234567890.pdf`) |
| FileSize | long | Required | File size in bytes |
| FileType | string | Required, MaxLength(255) | MIME type (e.g., `application/pdf`, `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`) |
| UploadedByUserId | int | Required, FK → User.UserId | User who uploaded the document |
| ProjectId | int? | FK → Project.ProjectId | Associated project (null if personal/unassociated) |
| UploadedDate | DateTime | Required | UTC timestamp of upload |
| UpdatedDate | DateTime | Required | UTC timestamp of last modification |

**Indexes**:

- `IX_Document_UploadedByUserId` on `UploadedByUserId`
- `IX_Document_ProjectId` on `ProjectId`
- `IX_Document_UploadedByUserId_Category` on `(UploadedByUserId, Category)`
- `IX_Document_UploadedDate` on `UploadedDate`

**Relationships**:

- Belongs to one User (uploader) — required
- Optionally belongs to one Project
- Can have many DocumentShare records
- Can have many DocumentActivityLog records
- Can be attached to many Tasks (via TaskDocument)

### DocumentShare

Represents a sharing relationship between a document and a recipient user.

| Field | Type | Constraints | Description |
|-------|------|-------------|-------------|
| DocumentShareId | int | PK, auto-increment | Unique identifier |
| DocumentId | int | Required, FK → Document.DocumentId | Shared document |
| SharedByUserId | int | Required, FK → User.UserId | User who shared the document |
| SharedWithUserId | int | Required, FK → User.UserId | Recipient user |
| SharedDate | DateTime | Required | UTC timestamp of when the document was shared |

**Indexes**:

- `IX_DocumentShare_SharedWithUserId` on `SharedWithUserId`
- `IX_DocumentShare_DocumentId` on `DocumentId`
- Unique constraint on `(DocumentId, SharedWithUserId)` — prevent duplicate shares

**Relationships**:

- Belongs to one Document
- References two Users (sharer and recipient)

### DocumentActivityLog

Represents a record of a document-related action for audit purposes.

| Field | Type | Constraints | Description |
|-------|------|-------------|-------------|
| DocumentActivityLogId | int | PK, auto-increment | Unique identifier |
| DocumentId | int | Required, FK → Document.DocumentId | Affected document |
| UserId | int | Required, FK → User.UserId | User who performed the action |
| ActionType | string | Required, MaxLength(50) | Action type: "Upload", "Download", "Delete", "Share", "Edit", "Replace" |
| Details | string? | MaxLength(500) | Additional context (e.g., "Shared with <user@contoso.com>") |
| ActionDate | DateTime | Required | UTC timestamp of the action |

**Indexes**:

- `IX_DocumentActivityLog_DocumentId` on `DocumentId`
- `IX_DocumentActivityLog_UserId` on `UserId`
- `IX_DocumentActivityLog_ActionDate` on `ActionDate`

### TaskDocument

Join table for the many-to-many relationship between TaskItem and Document.

| Field | Type | Constraints | Description |
|-------|------|-------------|-------------|
| TaskDocumentId | int | PK, auto-increment | Unique identifier |
| TaskId | int | Required, FK → TaskItem.TaskId | Associated task |
| DocumentId | int | Required, FK → Document.DocumentId | Attached document |
| AttachedDate | DateTime | Required | UTC timestamp of when the document was attached |

**Indexes**:

- `IX_TaskDocument_TaskId` on `TaskId`
- `IX_TaskDocument_DocumentId` on `DocumentId`
- Unique constraint on `(TaskId, DocumentId)` — prevent duplicate attachments

## Modified Entities

### User (existing)

Add navigation properties:

- `ICollection<Document> UploadedDocuments` — documents uploaded by this user
- `ICollection<DocumentShare> SharedByDocuments` — shares initiated by this user
- `ICollection<DocumentShare> SharedWithDocuments` — shares received by this user

### Project (existing)

Add navigation property:

- `ICollection<Document> Documents` — documents associated with this project

### TaskItem (existing)

Add navigation property:

- `ICollection<TaskDocument> TaskDocuments` — document attachments for this task

### Notification (existing)

Add new enum values to `NotificationType`:

- `DocumentShared` — when a document is shared with a user
- `ProjectDocumentAdded` — when a new document is added to a user's project

## Predefined Category Values

These are stored as text strings in the `Category` field:

| Value | Description |
|-------|-------------|
| `Project Documents` | Documents related to specific projects |
| `Team Resources` | Shared team reference materials |
| `Personal Files` | Individual user files (hidden from Team Leads) |
| `Reports` | Reports and analytics documents |
| `Presentations` | Slide decks and presentation files |
| `Other` | Uncategorized documents |

## Supported File Types

| Extension(s) | MIME Type | Preview Support |
|--------------|-----------|-----------------|
| .pdf | application/pdf | Yes (inline) |
| .doc | application/msword | No (download only) |
| .docx | application/vnd.openxmlformats-officedocument.wordprocessingml.document | No (download only) |
| .xls | application/vnd.ms-excel | No (download only) |
| .xlsx | application/vnd.openxmlformats-officedocument.spreadsheetml.sheet | No (download only) |
| .ppt | application/vnd.ms-powerpoint | No (download only) |
| .pptx | application/vnd.openxmlformats-officedocument.presentationml.presentation | No (download only) |
| .txt | text/plain | No (download only) |
| .jpeg, .jpg | image/jpeg | Yes (inline) |
| .png | image/png | Yes (inline) |
