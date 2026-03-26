<!--
Sync Impact Report
- Version change: 0.0.0 → 1.0.0
- Modified principles: N/A (initial ratification)
- Added sections:
  - Core Principles (5 principles)
  - Technology Standards
  - Development Workflow
  - Governance
- Removed sections: N/A
- Templates requiring updates:
  - .specify/templates/plan-template.md ✅ no update needed
  - .specify/templates/spec-template.md ✅ no update needed
  - .specify/templates/tasks-template.md ✅ no update needed
- Follow-up TODOs: none
-->

# ContosoDashboard Constitution

## Core Principles

### I. Security-First (NON-NEGOTIABLE)

* All HTTP responses MUST include security headers: `X-Content-Type-Options`,
  `X-Frame-Options`, `Content-Security-Policy`, `Referrer-Policy`, and HSTS.
* Authentication and authorization MUST be enforced on every endpoint that
  accesses user data or performs state-changing operations.
* Role-based authorization policies (Employee, TeamLead, ProjectManager,
  Administrator) MUST gate access to protected resources.
* User input MUST be validated at system boundaries before reaching business
  logic or data stores.
* Secrets and connection strings MUST NOT appear in source code; use
  configuration providers (`appsettings.json`, environment variables).

### II. Service Abstraction

* All business logic MUST reside in dedicated service classes that implement
  a corresponding interface (e.g., `ITaskService` / `TaskService`).
* Razor components and pages MUST NOT access `ApplicationDbContext` directly;
  they MUST consume injected service interfaces.
* Service interfaces MUST be registered in the DI container in `Program.cs`.
* Each service MUST have a single, focused responsibility aligned with one
  domain area (Users, Tasks, Projects, Notifications, Dashboard).

### III. Component-Based UI

* UI MUST be built with Blazor Server Razor components following the existing
  page/shared layout structure (`Pages/`, `Shared/`).
* Shared layout elements (`MainLayout.razor`, `NavMenu.razor`) MUST remain in
  the `Shared/` directory; page-level components MUST reside in `Pages/`.
* Components MUST delegate data access and business logic to injected services;
  no inline EF queries or raw SQL in `.razor` files.

### IV. Data Integrity

* Entity models MUST use data annotations (`[Required]`, `[MaxLength]`) to
  enforce constraints at the model level.
* Entity relationships MUST be explicitly configured in `OnModelCreating` with
  appropriate `DeleteBehavior` settings.
* Performance-critical query paths MUST have database indexes configured in
  `ApplicationDbContext`.
* All date/time values MUST be stored as UTC (`DateTime.UtcNow`).

### V. Simplicity

* Prefer the simplest implementation that satisfies requirements; do not add
  abstractions, patterns, or infrastructure for hypothetical future needs
  (YAGNI).
* New NuGet dependencies MUST be justified by a concrete requirement; do not
  add packages speculatively.
* Project structure MUST remain flat with the existing directory conventions
  (`Models/`, `Services/`, `Pages/`, `Shared/`, `Data/`, `wwwroot/`).
* Avoid premature optimization; measure before adding caching, batching, or
  async-parallel patterns.

## Technology Standards

* **Runtime**: .NET 8.0 (LTS)
* **UI Framework**: Blazor Server (server-side rendering over SignalR)
* **ORM**: Entity Framework Core 8.0 with SQLite provider
* **Authentication**: Cookie-based authentication via
  `Microsoft.AspNetCore.Authentication.Cookies`
* **Authorization**: Policy-based role authorization configured in `Program.cs`
* **Identity Libraries**: `Microsoft.Identity.Web` (available for future
  Azure AD / Entra ID integration)
* **IDE**: Visual Studio / VS Code with C# Dev Kit recommended
* **Target Platform**: ASP.NET Core web server (Kestrel), cross-platform

## Development Workflow

* All changes MUST be made on feature branches following the naming convention
  `feature/<issue-number>_<short-description>`.
* Each pull request MUST pass a build verification (`dotnet build`) before
  merge.
* Code reviews MUST verify compliance with the Core Principles defined in
  this constitution.
* Database schema changes MUST be made through EF Core model updates and
  tested locally before commit.
* Security headers and CSP directives MUST NOT be weakened without explicit
  justification documented in the PR description.

## Governance

* This constitution supersedes informal conventions and ad-hoc practices.
  When a conflict arises between existing code patterns and this document,
  this document prevails for new and modified code.
* Amendments MUST be documented with a version bump, rationale, and updated
  `Last Amended` date.
* Version numbering follows Semantic Versioning:
  * MAJOR — backward-incompatible principle removal or redefinition
  * MINOR — new principle or materially expanded guidance
  * PATCH — clarifications, wording, or typo fixes
* All PRs and code reviews MUST verify compliance with the principles above.
* Complexity beyond the current directory structure MUST be justified in the
  PR description with a reason why the simpler alternative is insufficient.

**Version**: 1.0.0 | **Ratified**: 2026-03-26 | **Last Amended**: 2026-03-26
