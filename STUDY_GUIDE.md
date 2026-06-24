# SmartClientApp — Complete Study Guide

> **Purpose:** This document explains how your SmartClientApp codebase works, folder by folder and function by function. It is written for learning C#, Blazor, and ASP.NET Core patterns — not as a product spec (you already know what the app does).

---

## Table of Contents

1. [What This App Is (Architecture Snapshot)](#1-what-this-app-is-architecture-snapshot)
2. [Technology Stack](#2-technology-stack)
3. [Folder Structure — What Each Folder Does](#3-folder-structure--what-each-folder-does)
4. [How the App Starts — `Program.cs`](#4-how-the-app-starts--programcs)
5. [C# Concepts Used in This Project](#5-c-concepts-used-in-this-project)
6. [Models — Data Shapes](#6-models--data-shapes)
7. [Database Layer](#7-database-layer)
8. [Services — Business Logic](#8-services--business-logic)
9. [Storage — Templates, Zips, and Azure Blob Path](#9-storage--templates-zips-and-azure-blob-path)
10. [Blazor UI — Components and Pages](#10-blazor-ui--components-and-pages)
11. [End-to-End Flows](#11-end-to-end-flows)
12. [Error Handling in This Project](#12-error-handling-in-this-project)
13. [Dependency Injection (How Services Get Wired)](#13-dependency-injection-how-services-get-wired)
14. [Naming Conventions — Why Things Are Named This Way](#14-naming-conventions--why-things-are-named-this-way)
15. [Dead Code, TODOs, and Things You Can Remove](#15-dead-code-todos-and-things-you-can-remove)
16. [Study Exercises](#16-study-exercises)

---

## 1. What This App Is (Architecture Snapshot)

SmartClientApp is a **Blazor Server** web app (.NET 10) for field technicians who:

1. **Log in** with a 6-digit PIN (sent after email verification).
2. **Use a dashboard** to save personal notes and manage installation packages.
3. **Create packages** — zip files containing SC Automate template files plus a generated `System.Config` XML with site details.
4. **Download packages** within 3 days, then they auto-expire.

### High-level architecture

```
Browser (Blazor UI)
    │
    ├── Interactive Server (SignalR) ──► Razor Pages (Login, Dashboard, CreatePackage)
    │
    ├── REST endpoint ──► /api/packages/{id}/download
    │
    └── localStorage (sessionStore.js) ──► survives page refresh for session

Server
    ├── Services (PinService, PackageService, ZipBuilderService, etc.)
    ├── Dapper ──► SQL Server (LocalDB in dev)
    └── File system
            ├── PackageTemplates/  (read-only template source files)
            └── PackageStorage/    (built .zip files on disk)
```

**Key design choice:** The database stores **metadata** (who created a package, site fields, expiry). The zip is **built in memory** at create time and again at download time from stored site rows + on-disk templates. A copy of the zip is also saved to `PackageStorage/` (for cleanup on delete/expiry), but download does **not** read that file back — it rebuilds fresh.

---

## 2. Technology Stack

| Piece | What it is | Where in your project |
|-------|-----------|----------------------|
| **ASP.NET Core** | Web host / HTTP server | `Program.cs` |
| **Blazor Server** | UI rendered on server, events over SignalR | `@rendermode InteractiveServer` on pages |
| **Razor** | HTML + C# mixed in `.razor` files | `Components/Pages/*.razor` |
| **Dapper** | Micro-ORM — maps SQL rows to C# objects | All `conn.QueryAsync<T>`, `ExecuteAsync` |
| **SQL Server** | Relational database | LocalDB via `appsettings.json` |
| **System.IO.Compression** | Build zip in memory | `ZipBuilderService` |

**Not used (despite comments/config):**
- Entity Framework (`AppDbContext` is mentioned in a comment but does not exist)
- JWT auth (`Auth` section in `appsettings.json`, `AuthOptions.cs` are unused)
- Email sending (PIN is shown on screen for now)

---

## 3. Folder Structure — What Each Folder Does

```
SmartClientApp/
├── Program.cs                 ← App entry point, DI registration, HTTP pipeline
├── appsettings.json           ← Connection string, storage paths, seed emails
├── SmartClientApp.csproj      ← NuGet packages, target framework (net10.0)
│
├── Components/                ← All Blazor UI
│   ├── App.razor              ← Root HTML shell (loads CSS, JS, Routes)
│   ├── Routes.razor           ← URL router → picks page by @page directive
│   ├── _Imports.razor         ← Global usings for all Razor files
│   ├── Layout/
│   │   ├── MainLayout.razor   ← Wrapper around every page (@Body)
│   │   ├── NavMenu.razor      ← Leftover template nav (NOT used in layout)
│   │   └── ReconnectModal.*   ← Blazor disconnect/reconnect UI (framework)
│   └── Pages/
│       ├── Login.razor        ← Login UI markup
│       ├── Login.razor.cs     ← Login logic (code-behind)
│       ├── Dashboard.razor    ← Notes + packages tabs
│       ├── CreatePackage.razor← Multi-site package form
│       ├── Component.razor    ← ⚠️ Unused scaffold
│       └── Component1.razor   ← ⚠️ Empty unused scaffold
│
├── Data/                      ← Database infrastructure
│   ├── DapperContext.cs       ← Opens SQL connections
│   └── SqlInitializer.cs      ← Creates tables on startup
│
├── Models/                    ← Plain C# classes = table/API shapes
│   ├── ActiveSession.cs
│   ├── AuditLog.cs
│   ├── PinSession.cs
│   ├── PackageBundle.cs
│   ├── PackageSite.cs
│   ├── UserNote.cs
│   ├── VerifiedEmail.cs
│   └── AuthOptions.cs         ← ⚠️ Fully commented out
│
├── Services/                  ← Business logic
│   ├── PinService.cs
│   ├── SessionState.cs
│   ├── PackageService.cs
│   ├── ZipBuilderService.cs
│   ├── SystemConfigService.cs
│   ├── LocalPackageStorage.cs
│   └── IPackageStorage.cs     ← Interface for storage abstraction
│
├── PackageTemplates/          ← Source files copied INTO zips
│   ├── RootFiles/             ← Files at zip root
│   └── SCAutomate/            ← Files under "SC Automate/" in zip
│
├── PackageStorage/            ← Saved .zip files ({bundleId}.zip)
│
├── wwwroot/                   ← Static files served to browser
│   ├── app.css                ← Global styles
│   ├── sessionStorage.js      ← localStorage helper for session
│   └── lib/bootstrap/         ← Bootstrap CSS/JS (vendor)
│
└── Properties/
    └── launchSettings.json    ← Dev URLs, launch profile
```

---

## 4. How the App Starts — `Program.cs`

`Program.cs` is the **entry point**. Line by line:

```csharp
var builder = WebApplication.CreateBuilder(args);
```
Creates the host and loads `appsettings.json`.

```csharp
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
```
Registers Blazor Server (interactive UI over SignalR).

```csharp
builder.Services.AddSingleton<DapperContext>();
builder.Services.AddScoped<PinService>();
builder.Services.AddScoped<SessionState>();
builder.Services.AddSingleton<IPackageStorage, LocalPackageStorage>();
// ... more services
```
**Dependency Injection (DI):** tells the framework how to create each service when a page asks for it.

```csharp
using (var scope = app.Services.CreateScope())
{
    await SqlInitializer.InitializeAsync(...);
}
```
On startup: create SQL tables if missing, seed emails, delete expired packages.

```csharp
app.MapGet("/api/packages/{bundleId:guid}/download", ...);
```
Minimal API endpoint for file download (bypasses Blazor — browser gets raw zip bytes).

```csharp
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
```
Maps all `@page` routes to Blazor components.

---

## 5. C# Concepts Used in This Project

### 5.1 Classes

A **class** is a blueprint for an object with **properties** (data) and **methods** (behavior).

```csharp
public class PinService
{
    private readonly DapperContext _db;   // field — holds reference

    public PinService(DapperContext db)   // constructor — runs when object is created
    {
        _db = db;
    }

    public async Task<string> CreatePinAsync(string email, string? sn)  // method
    {
        // ...
    }
}
```

**Examples in your app:**
- `PinService`, `PackageService` = behavior classes (services)
- `PackageSite`, `UserNote` = data classes (models)
- `Login` (in `Login.razor.cs`) = UI logic class (`partial class` paired with `.razor`)

### 5.2 Objects (Instances)

An **object** is a live instance of a class created with `new`:

```csharp
var session = new ActiveSession
{
    SessionToken = Guid.NewGuid().ToString("N"),
    TechEmail = resolvedEmail,
    ExpiresAt = DateTime.UtcNow.AddHours(4),
};
```

`session` is an **object**. `ActiveSession` is the **class**.

### 5.3 Interfaces

An **interface** is a **contract** — it says *what* methods a class must implement, not *how*.

```csharp
public interface IPackageStorage
{
    Task<string> SaveAsync(Guid bundleId, byte[] zipBytes);
    Task DeleteAsync(string storageKey);
    // ...
}
```

`LocalPackageStorage : IPackageStorage` means: "This class promises to implement every method on the interface."

**Why use interfaces?**
- **Abstraction:** `PackageService` only knows `IPackageStorage`, not whether files go to disk or Azure.
- **Swappable implementations:** Change `Program.cs` registration from `LocalPackageStorage` to `AzureBlobPackageStorage` without touching `PackageService`.

**Naming:** `I` prefix = interface (`IPackageStorage`). Implementation has a concrete name (`LocalPackageStorage`).

### 5.4 Encapsulation

**Encapsulation** = hide internal details, expose a clean public API.

| Example | What's hidden | What's public |
|---------|---------------|---------------|
| `PinService.HashPin()` | SHA256 hashing logic | `CreatePinAsync`, `VerifyPinAsync` |
| `DapperContext` | Connection string | `CreateConnection()` |
| `SessionState` | Internal fields via properties | `IsAuthenticated`, `Clear()` |

`private` methods/fields cannot be called from outside the class. `public` methods are the "surface" other code uses.

### 5.5 `async` / `await` — Asynchronous Programming

**Problem:** Database and file I/O are slow. Without async, the server thread would **block** (freeze) waiting.

**Solution:** `async` methods return a `Task` (or `Task<T>`) and use `await` to pause *without blocking the thread* until I/O completes.

```csharp
public async Task<List<PackageBundle>> GetAllAsync(string techEmail)
{
    using var conn = _db.CreateConnection();
    var bundles = await conn.QueryAsync<PackageBundle>(sql, new { Email = techEmail });
    return bundles.ToList();
}
```

| Keyword | Meaning |
|---------|---------|
| `async` | This method can use `await` |
| `await` | Wait for this I/O operation; free the thread meanwhile |
| `Task` | "Work that will complete later" (no return value) |
| `Task<T>` | "Work that will return T when done" |
| `Task.FromResult(x)` | Wrap synchronous result as completed Task (see `LocalPackageStorage.SaveAsync`) |

**Rule of thumb:** Use `async`/`await` for database, HTTP, file I/O. Don't use it for pure CPU math unless you have a good reason.

**In Blazor event handlers:**
```csharp
private async Task SendPin() { ... }   // button @onclick can call async methods
```

### 5.6 Generics

```csharp
conn.QueryAsync<PackageBundle>(sql, ...)
conn.QueryAsync<UserNote>(sql, ...)
```

`QueryAsync<T>` — `T` is the type Dapper maps each row to. One method, many types.

### 5.7 Nullable types (`?`)

```csharp
string? sn          // can be null
string email        // with Nullable enabled, should not be null (compiler warns)
PinSession? session // object reference can be null
```

### 5.8 Tuples for multiple return values

```csharp
public async Task<(bool Success, string? ErrorMessage, PinSession? Session)> VerifyPinAsync(...)
```

Call site:
```csharp
var result = await PinService.VerifyPinAsync(email, pin);
if (!result.Success) { ... }
```

### 5.9 `using` for disposal

```csharp
using var conn = _db.CreateConnection();  // IDisposable — auto-closed at end of block
using var tx = conn.BeginTransaction();   // commit or rollback, then dispose
```

Connections must be closed. `using` guarantees cleanup even if an exception fires.

### 5.10 `partial class` (Blazor code-behind)

`Login.razor` + `Login.razor.cs` compile into **one** class:

```csharp
public partial class Login : ComponentBase
```

The `.razor` file contributes markup + optional `@code`; `.razor.cs` adds the rest. Both are `partial class Login`.

### 5.11 Properties vs fields

```csharp
public string TechEmail { get; set; } = string.Empty;  // property
private readonly DapperContext _db;                       // field
public bool IsAuthenticated => !string.IsNullOrEmpty(SessionToken) && ...;  // computed property
```

### 5.12 Dependency Injection attributes

```csharp
[Inject] private PinService PinService { get; set; } = default!;
```

Blazor injects the registered service when the component is created. `default!` tells the compiler "this will be set by the framework."

---

## 6. Models — Data Shapes

Models are **plain C# classes** that mirror database tables or form data. They have no business logic (by convention).

| Model | Table | Purpose |
|-------|-------|---------|
| `VerifiedEmail` | `VerifiedEmails` | Allow-list of tech emails |
| `PinSession` | `PinSessions` | Hashed PIN, expiry, attempts |
| `ActiveSession` | `ActiveSessions` | Logged-in session record |
| `AuditLog` | `AuditLogs` | Security audit trail |
| `UserNote` | `UserNotes` | Per-tech notes on dashboard |
| `PackageBundle` | `PackageBundles` | Package metadata (name, expiry, site count) |
| `PackageSite` | `PackageSites` | One site inside a package |

### Important model details

**`PackageSite`** — fields map to `System.Config` XML:
- `SiteId` → `<SiteId>` (new Guid per site)
- `OrganizationName`, `SerialNumber`, `EnvironmentInfo` → user input
- `SortOrder` → order in XML
- `BundleId` → foreign key to parent package

**`PackageBundle`** — note: the SQL table has `StorageKey` column, but the C# model does **not** define `StorageKey`. Dapper simply ignores unmapped columns when reading into `PackageBundle`. The property isn't needed on the dashboard UI.

**`AuthOptions`** — entire file is commented out. JWT was planned but not implemented.

---

## 7. Database Layer

### 7.1 Connection — `DapperContext`

```csharp
public IDbConnection CreateConnection()
    => new SqlConnection(_connectionString);
```

- Registered as **Singleton** (one instance for the app lifetime).
- Does **not** hold an open connection — each operation opens/closes its own.
- Connection string from `appsettings.json` → `DefaultConnection`.

### 7.2 Schema — `SqlInitializer`

Runs once at startup. Creates tables with `IF NOT EXISTS`:

| Table | Primary Key | Purpose |
|-------|-------------|---------|
| `ActiveSessions` | `SessionToken` | Server-side session rows |
| `AuditLogs` | `LogID` (Guid) | PIN/login events |
| `PinSessions` | `SessionID` (Guid) | PIN hashes |
| `UserNotes` | `Id` (Guid) | Dashboard notes |
| `VerifiedEmails` | `Id` (Guid), unique `Email` | Login allow-list |
| `PackageBundles` | `Id` (Guid) | Package metadata |
| `PackageSites` | `Id` (Guid) | Sites per package |

Also:
- Seeds `VerifiedEmails` from `SeedVerifiedEmails` in config (only if table empty).
- Calls `PackageService.SweepExpiredAsync()` to clean old packages.

### 7.3 How Dapper is used

**Query many rows:**
```csharp
var bundles = await conn.QueryAsync<PackageBundle>("SELECT * FROM PackageBundles WHERE ...", new { Email = techEmail });
```

**Query one row or null:**
```csharp
var bundle = await conn.QueryFirstOrDefaultAsync<PackageBundle>(...);
```

**Execute (insert/update/delete):**
```csharp
await conn.ExecuteAsync("INSERT INTO ... VALUES (@Id, @Name)", new { Id = guid, Name = "foo" });
```

**Scalar (single value):**
```csharp
var count = await conn.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM VerifiedEmails");
```

**Transactions:**
```csharp
conn.Open();
using var tx = conn.BeginTransaction();
await conn.ExecuteAsync(sql1, params, tx);
await conn.ExecuteAsync(sql2, params, tx);
tx.Commit();  // all or nothing
```

Parameter names (`@Email`, `@Id`) match anonymous object properties — Dapper binds them safely (prevents SQL injection).

---

## 8. Services — Business Logic

### 8.1 `PinService` (Scoped)

| Method | What it does |
|--------|--------------|
| `HasActivePinAsync(email)` | Returns true if unused, unexpired PIN exists |
| `CreatePinAsync(email, sn)` | Generates 6-digit PIN, stores SHA256 hash, logs audit, returns **plain PIN** |
| `ResendPinAsync(email)` | Marks old PINs used, creates new PIN |
| `VerifyPinAsync(email, pin)` | Finds latest PIN for email, validates |
| `VerifyPinAsync(pin)` | Finds PIN by hash (for "already have PIN" path without email) |
| `ValidateAndMarkUsedAsync(...)` | **Private** — shared expiry/hash/attempt logic |
| `GeneratePin()` | **Private static** — cryptographically random 6 digits |
| `HashPin(pin)` | **Private static** — SHA256 → hex string |

**Security notes:**
- Plain PIN is never stored.
- PIN expires in 4 hours (SQL: `DATEADD(HOUR, 4, GETUTCDATE())`).
- Failed attempts increment `Attempts` (lockout not implemented yet).

### 8.2 `SessionState` (Scoped)

In-memory session for the **current Blazor circuit** (user's connection).

| Member | Purpose |
|--------|---------|
| `TechEmail`, `SessionToken`, `SN`, `ExpiresAt` | Session data |
| `IsAuthenticated` | True if token present and not expired |
| `IsExpired` | True if past `ExpiresAt` |
| `Clear()` | Wipes session on logout |
| `StorageKey` | `"smartclient.session"` — key for browser localStorage |

**Important:** Scoped = one per user connection. Lost on server restart. That's why you also persist to `localStorage` via JS.

### 8.3 `PackageService` (Scoped)

Orchestrates package lifecycle.

| Method | What it does |
|--------|--------------|
| `CreateAsync(techEmail, name, sites)` | Assign Guids/sort order → build zip → save to storage → insert DB rows in transaction |
| `GetAllAsync(techEmail)` | List packages for dashboard |
| `GetDownloadAsync(bundleId, techEmail)` | Validate ownership + expiry → load sites → **rebuild zip** → return bytes |
| `DeleteAsync(bundleId, techEmail)` | Delete storage file + DB rows (owner only) |
| `SweepExpiredAsync()` | Delete expired storage files + DB rows (startup) |

### 8.4 `ZipBuilderService` (Singleton)

| Method | What it does |
|--------|--------------|
| `Build(sites)` | **Synchronous** — creates zip in `MemoryStream`, returns `byte[]` |

**Zip layout:**
```
PackageName.zip
├── (files from PackageTemplates/RootFiles/)
└── SC Automate/
    ├── (files from PackageTemplates/SCAutomate/, except System.Config)
    └── System.Config  ← generated XML
```

### 8.5 `SystemConfigService` (Singleton)

| Method | What it does |
|--------|--------------|
| `GenerateXml(sites)` | Builds `System.Config` XML with `<Sites>`, `<Migrations>`, static `Language`/`Credentials` |

Throws `ArgumentException` if sites list is empty.

### 8.6 `LocalPackageStorage` (Singleton) — implements `IPackageStorage`

| Method | What it does |
|--------|--------------|
| `SaveAsync(bundleId, zipBytes)` | Writes `{bundleId}.zip` to `PackageStorage/` folder |
| `GetStreamAsync(storageKey)` | Opens file stream — **defined but never called by app** |
| `DeleteAsync(storageKey)` | Deletes one file |
| `DeleteManyAsync(keys)` | Loops `DeleteAsync` |

Path resolved from `Storage:LocalPath` in config, relative to `ContentRootPath` (project folder).

---

## 9. Storage — Templates, Zips, and Azure Blob Path

### 9.1 Where things live TODAY

| What | Config key | Physical path | Read/Write |
|------|-----------|---------------|------------|
| **Template files** | `Storage:TemplatesPath` = `"PackageTemplates"` | `SmartClientApp/PackageTemplates/` | Read at zip build |
| **Built zip archives** | `Storage:LocalPath` = `"PackageStorage"` | `SmartClientApp/PackageStorage/` | Write on create, delete on expiry/delete |
| **Site metadata** | — | SQL `PackageSites` table | Read on download |
| **Package metadata** | — | SQL `PackageBundles` table | List/delete/expiry |

**Template subfolders:**
- `PackageTemplates/RootFiles/` → copied to zip root (currently only `.gitkeep`)
- `PackageTemplates/SCAutomate/` → copied to `SC Automate/` in zip (currently only `.gitkeep`)

Add your real template files there. `.gitkeep` files are skipped by `ZipBuilderService`.

### 9.2 Storage key in database

When a package is created, `StorageKey` = `"{bundleId}.zip"` stored in `PackageBundles.StorageKey`.

Used for **deletion** and **expiry sweep**, not for download (download rebuilds from DB + templates).

### 9.3 How to move to Azure Blob Storage

Your codebase is **already designed** for this via `IPackageStorage`. Steps:

**1. Add NuGet package:**
```xml
<PackageReference Include="Azure.Storage.Blobs" Version="12.x" />
```

**2. Create `AzureBlobPackageStorage.cs`:**
```csharp
public class AzureBlobPackageStorage : IPackageStorage
{
    private readonly BlobContainerClient _container;

    public AzureBlobPackageStorage(IConfiguration config)
    {
        var connectionString = config["Storage:AzureConnectionString"];
        var containerName = config["Storage:AzureContainerName"] ?? "packages";
        _container = new BlobContainerClient(connectionString, containerName);
        _container.CreateIfNotExists();
    }

    public async Task<string> SaveAsync(Guid bundleId, byte[] zipBytes)
    {
        var blobName = $"{bundleId}.zip";
        var client = _container.GetBlobClient(blobName);
        await client.UploadAsync(new BinaryData(zipBytes), overwrite: true);
        return blobName;
    }

    public async Task<Stream> GetStreamAsync(string storageKey)
    {
        var client = _container.GetBlobClient(storageKey);
        var response = await client.DownloadStreamingAsync();
        return response.Value.Content;
    }

    public async Task DeleteAsync(string storageKey)
    {
        await _container.DeleteBlobIfExistsAsync(storageKey);
    }

    public async Task DeleteManyAsync(IEnumerable<string> storageKeys)
    {
        foreach (var key in storageKeys)
            await DeleteAsync(key);
    }
}
```

**3. Update `appsettings.json`:**
```json
"Storage": {
  "Provider": "AzureBlob",
  "AzureConnectionString": "...",
  "AzureContainerName": "smartclient-packages",
  "TemplatesPath": "PackageTemplates"
}
```

**4. Update `Program.cs` registration:**
```csharp
// Option A: simple swap
builder.Services.AddSingleton<IPackageStorage, AzureBlobPackageStorage>();

// Option B: config-driven factory (cleaner)
var provider = builder.Configuration["Storage:Provider"];
if (provider == "AzureBlob")
    builder.Services.AddSingleton<IPackageStorage, AzureBlobPackageStorage>();
else
    builder.Services.AddSingleton<IPackageStorage, LocalPackageStorage>();
```

**5. Zero changes needed in** `PackageService`, `ZipBuilderService`, or UI.

**Templates vs blobs:** Template files (`PackageTemplates/`) are still read from disk at zip-build time. For Azure-only deployment you'd either:
- Bake templates into the container image / app publish output, or
- Store templates in a separate blob container and download to memory in `ZipBuilderService` (future enhancement).

**Optional optimization:** Change `GetDownloadAsync` to read the saved zip from storage instead of rebuilding — faster downloads, but templates won't refresh on re-download.

---

## 10. Blazor UI — Components and Pages

### 10.1 Blazor vocabulary

| Term | Meaning |
|------|---------|
| **Component** | Any `.razor` file — reusable UI unit |
| **Page** | Component with `@page "/route"` — addressable URL |
| **Layout** | Wrapper (`MainLayout`) around pages |
| **`@bind`** | Two-way data binding (input ↔ C# variable) |
| **`@onclick`** | Wire button click to C# method |
| **`@inject`** | Dependency injection in Razor |
| **`@code { }`** | C# block inside component |
| **`StateHasChanged()`** | Tell Blazor to re-render after async UI update |
| **`NavigationManager`** | Programmatic redirect |
| **`IJSRuntime`** | Call JavaScript from C# |

### 10.2 `Login.razor` + `Login.razor.cs`

**Routes:** `/` and `/login`

**UI states:**
- `pinSent == false` → show SN/email + optional direct PIN entry
- `pinSent == true` → show PIN entry after send

**Methods:**

| Method | Trigger | Logic |
|--------|---------|-------|
| `SendPin()` | Send PIN button | Validate inputs → verify email in DB → create PIN → show on screen |
| `RecoverPin()` | Recover link | `ResendPinAsync` |
| `VerifyPin()` | Verify button | Validate 6 digits → verify → insert `ActiveSessions` → set `SessionState` → save localStorage → redirect `/dashboard` |
| `OnInitialized()` | Page load | Clear expired session |

**Incomplete:** SN-only login path (lines 128–134) — no SharePoint lookup yet.

### 10.3 `Dashboard.razor`

**Route:** `/dashboard`

**Tabs:** Notes | Packages

| Method | Purpose |
|--------|---------|
| `OnAfterRenderAsync` | First render → `RestoreSessionAsync` |
| `RestoreSessionAsync` | Read localStorage → populate `SessionState` or redirect login |
| `LoadNotesAsync` | Query `UserNotes` for current tech |
| `AddNote` | Insert note with try/catch |
| `SwitchToPackages` | Tab switch + load packages |
| `LoadPackagesAsync` | `PackageService.GetAllAsync` |
| `DownloadPackage` | `NavigateTo` download API with `forceLoad: true` |
| `DeletePackageAsync` | `PackageService.DeleteAsync` |
| `Logout` | Expire DB session, clear state + localStorage |

**`SessionStorageModel`** — private nested class matching JSON shape from JS.

### 10.4 `CreatePackage.razor`

**Route:** `/packages/create`

| Method | Purpose |
|--------|---------|
| `RestoreSessionAsync` | Same pattern as dashboard |
| `AddSite` / `RemoveSite` | Dynamic form rows |
| `CreateAsync` | Validate → `PackageService.CreateAsync` → redirect dashboard |

Uses `@oninput` instead of `@bind` on site fields (avoids Blazor foreach binding issues).

### 10.5 `Component.razor` and `Component1.razor` — **UNNECESSARY**

- `Component1.razor` is **empty**.
- `Component.razor` only contains `<Component1 />`.
- **No `@page` directive** — not reachable by URL.
- **Not referenced** by any other page.
- **Conclusion:** Leftover from `dotnet new blazor` template. Safe to delete.

### 10.6 `NavMenu.razor` — **MOSTLY UNUSED**

- `MainLayout.razor` does **not** include `<NavMenu />`.
- Still has a "Weather" link from the default template.
- Safe to delete or wire into layout if you want navigation.

### 10.7 `sessionStorage.js`

Despite the name, it uses **`localStorage`** (persists across browser tabs until cleared):

```javascript
window.sessionStore = {
    set: (key, value) => localStorage.setItem(key, JSON.stringify(value)),
    get: (key) => JSON.parse(localStorage.getItem(key)),
    remove: (key) => localStorage.removeItem(key)
};
```

Called from C# via `IJSRuntime.InvokeVoidAsync("sessionStore.set", ...)`.

---

## 11. End-to-End Flows

### 11.1 Login flow (email path)

```
User enters email → SendPin()
    → SELECT VerifiedEmails (allow-list)
    → PinService.CreatePinAsync → INSERT PinSessions + AuditLogs
    → Show PIN on screen (temp — email later)

User enters PIN → VerifyPin()
    → PinService.VerifyPinAsync → check hash, expiry
    → INSERT ActiveSessions
    → SessionState + localStorage
    → Redirect /dashboard
```

### 11.2 Create package flow

```
User fills form → CreateAsync()
    → PackageService.CreateAsync
        → ZipBuilderService.Build (templates + XML)
        → LocalPackageStorage.SaveAsync → disk
        → INSERT PackageBundles + PackageSites
    → Redirect /dashboard
```

### 11.3 Download flow

```
User clicks Download → NavigationManager.NavigateTo("/api/packages/{id}/download?techEmail=...")
    → Program.cs minimal API
    → PackageService.GetDownloadAsync
        → Load bundle + sites from SQL
        → ZipBuilderService.Build (fresh zip)
    → Results.File(zipBytes)
```

### 11.4 Expiry flow

```
App startup → SqlInitializer → PackageService.SweepExpiredAsync
    → Find expired StorageKeys
    → Delete files from PackageStorage
    → DELETE PackageSites + PackageBundles rows
```

---

## 12. Error Handling in This Project

### 12.1 Patterns used

**1. try/catch in UI (user-facing errors)**

```csharp
// Login.razor.cs — SendPin
try
{
    // database operations
}
catch (Exception ex)
{
    errorMessage = $"Send PIN failed: {ex.Message}";
    return;
}
```

```csharp
// Dashboard.razor — AddNote
try { ... }
catch (Exception ex)
{
    noteMessage = $"Error: {ex.Message}";
}
```

```csharp
// CreatePackage.razor — CreateAsync
try { ... }
catch (Exception ex) { errorMessage = $"Error: {ex.Message}"; }
finally { isBusy = false; }  // always reset loading state
```

**Why here?** UI layer catches unexpected failures and shows a message instead of crashing the Blazor circuit.

**2. Return tuples / null instead of throwing (service layer)**

```csharp
// PackageService.GetDownloadAsync
if (bundle is null)
    return (null, null, "Package not found.");
```

```csharp
// PinService.VerifyPinAsync
return (false, "PIN is invalid.", null);
```

**Why?** Expected failures (wrong PIN, expired package) are normal — not exceptional.

**3. throw for programmer/config errors**

```csharp
// DapperContext — missing config
?? throw new InvalidOperationException("DefaultConnection string is missing.");

// SystemConfigService — invalid input
throw new ArgumentException("At least one site is required.", nameof(sites));

// LocalPackageStorage — missing file
throw new FileNotFoundException($"Package file not found: {storageKey}");
```

**Why?** These mean "bug or bad deployment" — should fail loudly during development.

**4. API layer**

```csharp
if (zipBytes is null)
    return Results.Problem(error ?? "Package unavailable.", statusCode: 404);
```

**5. Global (production only)**

```csharp
if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", ...);
```

Note: No `/Error` page exists in your project yet — add one before production.

### 12.2 How to write try/catch (study template)

```csharp
private async Task DoSomethingAsync()
{
    errorMessage = string.Empty;

    try
    {
        // 1. Validate inputs first (no try needed for validation)
        if (string.IsNullOrEmpty(input))
        {
            errorMessage = "Input required.";
            return;
        }

        // 2. Operations that can fail (DB, IO, network)
        await SomeService.DoWorkAsync(input);

        successMessage = "Done!";
    }
    catch (Exception ex)
    {
        // 3. Log in production: _logger.LogError(ex, "DoSomething failed");
        errorMessage = $"Operation failed: {ex.Message}";
    }
    finally
    {
        // 4. Optional: cleanup that must run whether success or fail
        isLoading = false;
        StateHasChanged();
    }
}
```

**Best practices:**
- Catch **specific** exceptions when you can (`SqlException`, `FileNotFoundException`).
- Don't catch and swallow silently.
- Use `finally` for loading spinners / resource cleanup.
- Services return result types; pages catch and display.

### 12.3 What's NOT wrapped in try/catch

- Most `PinService` DB calls — exceptions bubble to UI.
- `VerifyPin()` in Login — no try/catch (unhandled DB error = Blazor error UI).
- `PackageService` — relies on caller or global handler.

---

## 13. Dependency Injection (How Services Get Wired)

| Service | Lifetime | Why |
|---------|----------|-----|
| `DapperContext` | Singleton | Stateless factory |
| `LocalPackageStorage` | Singleton | Stateless after path init |
| `ZipBuilderService` | Singleton | Stateless after path init |
| `SystemConfigService` | Singleton | Stateless |
| `PinService` | Scoped | Per-user connection |
| `SessionState` | Scoped | Per-user connection — must not share |
| `PackageService` | Scoped | Uses scoped + singleton deps |

**Rule:**
- **Singleton** = one instance for entire app.
- **Scoped** = one instance per HTTP request / Blazor circuit.
- **Transient** = new instance every injection (not used here).

Registration in `Program.cs` → constructor injection everywhere else. **No `new PinService()` in pages.**

---

## 14. Naming Conventions — Why Things Are Named This Way

| Name | Reason |
|------|--------|
| `SmartClientApp` | Product name — SC Automate "Smart Client" installer |
| `DapperContext` | Common pattern name (like `DbContext` but for Dapper) |
| `SqlInitializer` | Runs SQL DDL at startup |
| `PinService` | Service that handles PIN auth |
| `SessionState` | Mutable state object (not a full "SessionService") |
| `PackageBundle` | One zip = bundle of sites |
| `PackageSite` | One site entry inside a bundle |
| `IPackageStorage` | `I` = interface; abstracts storage |
| `LocalPackageStorage` | Local disk implementation |
| `ZipBuilderService` | Builds zip archives |
| `SystemConfigService` | Generates `System.Config` XML |
| `SCAutomate` folder | Matches product folder name in zip: `SC Automate/` |
| `StorageKey` | Opaque filename/blob name in storage (not full path) |
| `SessionToken` | Random string identifying session (not JWT today) |
| `AuditLogs.Action` | String constants like `PIN_CREATED`, `PIN_VERIFIED` |
| `*.razor.cs` | Code-behind for `*.razor` (Blazor convention) |

---

## 15. Dead Code, TODOs, and Things You Can Remove

| Item | Verdict |
|------|---------|
| `Component.razor` + `Component1.razor` | **Delete** — empty scaffold, no route |
| `NavMenu.razor` + `.css` | **Delete or integrate** — not used in layout |
| `AuthOptions.cs` | **Delete or implement** — fully commented |
| `appsettings.json` → `Auth` section | **Unused** until JWT added |
| `MainLayout` "About" link to learn.microsoft.com | Template leftover |
| `DapperContext` comment about `AppDbContext` | Outdated — EF not in project |
| `IPackageStorage.GetStreamAsync` | Implemented but **never called** |
| Saved zip in `PackageStorage/` | Written but **not read on download** — only for delete/sweep |
| `PackageBundle.StorageKey` in SQL vs missing on model | Harmless — add property if you need it in UI |
| Large commented block in `Dashboard.razor` (old UI) | **Delete** when happy with new UI |
| `Login.razor.cs` TODO comments | SN path + email delivery not built |
| `sessionStorage.js` name | Misleading — uses `localStorage` |
| `PinService` — PIN shown in UI | Dev convenience — replace with email |
| JWT comments in `Login.razor.cs` | Session uses random Guid, not JWT |

---

## 16. Study Exercises

1. **Trace a request:** Set a breakpoint in `VerifyPin()` and follow into `PinService` → Dapper → SQL.
2. **Add `StorageKey` to `PackageBundle` model** and log it on dashboard.
3. **Implement SN login path:** query a table or mock API for tech email by SN.
4. **Write `AzureBlobPackageStorage`** following Section 9.3.
5. **Add an `/Error` page** for production exception handler.
6. **Extract duplicated `RestoreSessionAsync`** into a shared base class or small service.
7. **Change download to use `GetStreamAsync`** from stored zip — compare behavior.
8. **Add lockout:** if `PinSession.Attempts >= 5`, reject verification.

---

## Quick Reference — Every `@page` Route

| URL | Component |
|-----|-----------|
| `/` | Login |
| `/login` | Login |
| `/dashboard` | Dashboard |
| `/packages/create` | CreatePackage |
| `/api/packages/{guid}/download` | Minimal API in `Program.cs` |

---

## File Count Summary

- **~15 meaningful C# source files** (excluding vendor Bootstrap)
- **4 user-facing pages** (Login, Dashboard, CreatePackage, + download API)
- **7 database tables**
- **2 storage folders** (templates + zips)

---

*Generated as a study document for SmartClientApp. No code was modified in the application itself.*
