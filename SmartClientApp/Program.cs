// App entry point, DI registration, HTTP pipeline
using SmartClientApp.Components;
using SmartClientApp.Data;
using SmartClientApp.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Blazor Server UI ──────────────────────────────────────────────────────
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ── SignalR upload limit (Blazor InputFile sends files over SignalR) ─────
// Raise this if printer uploads fail with size / message errors.
// This is per-message chunk size, not total folder size.
builder.Services.Configure<Microsoft.AspNetCore.SignalR.HubOptions>(options =>
{
    options.MaximumReceiveMessageSize = 100 * 1024 * 1024; // 100 MB
});
// Extend the circuit keep-alive for large uploads
//builder.Services.AddServerSideBlazor(options =>
//{
//    options.DisconnectTimeout = TimeSpan.FromMinutes(3);
//});

// ── Database ─────────────────────────────────────────────────────────────
builder.Services.AddSingleton<DapperContext>();

// ── Auth / session ─────────────────────────────────────────────────────────
builder.Services.AddScoped<PinService>();
builder.Services.AddScoped<SessionState>();

// ── Package services ─────────────────────────────────────────────────────
builder.Services.AddSingleton<IPackageStorage, LocalPackageStorage>();
builder.Services.AddSingleton<SystemConfigService>();
builder.Services.AddSingleton<ZipBuilderService>();
builder.Services.AddScoped<PackageService>();
builder.Services.AddScoped<CheckinService>();

// ── Printer services ─────────────────────────────────────────────────────
builder.Services.AddSingleton<IPrinterStorage, LocalPrinterStorage>();
builder.Services.AddScoped<PrinterService>();

var app = builder.Build();

// ── Startup: create tables + sweep expired packages ───────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DapperContext>();
    var packageService = scope.ServiceProvider.GetRequiredService<PackageService>();
    await SqlInitializer.InitializeAsync(db, app.Configuration, packageService);
}

// ══════════════════════════════════════════════════════════════════════════
// MINIMAL APIs (HTTP endpoints — not Blazor pages)
// Called with NavigationManager.NavigateTo(url, forceLoad: true) or
// sessionStore.openDownload(url) from Dashboard.
// ══════════════════════════════════════════════════════════════════════════

// ── Package download ─────────────────────────────────────────────────────
// GET /api/packages/{bundleId}/download?techEmail=user@company.com
app.MapGet("/api/packages/{bundleId:guid}/download", async (
    Guid bundleId,
    string techEmail,
    PackageService packageService) =>
{
    var (zipBytes, fileName, error) = await packageService.GetDownloadAsync(bundleId, techEmail);

    if (zipBytes is null)
        return Results.Problem(error ?? "Package unavailable.", statusCode: 404);

    return Results.File(zipBytes, "application/zip", fileName);
});


// ── Printer file download (single file) ──────────────────────────────────
// GET /api/printers/files/{fileId}/download?techEmail=user@company.com
app.MapGet("/api/printers/files/{fileId:guid}/download", async (
    Guid fileId,
    string techEmail,
    PrinterService printerService) =>
{
    var (stream, fileName, error) = await printerService.GetFileForDownloadAsync(fileId, techEmail);

    if (stream is null)
        return Results.Problem(error ?? "File unavailable.", statusCode: 404);

    // application/octet-stream = generic binary download (exe, inf, zip, etc.)
    return Results.File(stream, "application/octet-stream", fileName);
});

//api to get logs back

app.MapPost("/api/checkin", async (
    CheckinRequest req,
    CheckinService checkinService) =>
{
    if (string.IsNullOrWhiteSpace(req.TechEmail) ||
        string.IsNullOrWhiteSpace(req.ComputerName) ||
        string.IsNullOrWhiteSpace(req.Username))
        return Results.BadRequest("Missing required fields.");

    try
    {
        await checkinService.CheckinAsync(
               req.TechEmail, req.ComputerName, req.Username, req.SN ?? "");
        return Results.Ok("Checked in.");
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
}
    );



// ── HTTP pipeline ────────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}



app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapStaticAssets();





app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// ── Records ───────────────────────────────────────────────────────────────
record CheckinRequest(string TechEmail, string ComputerName, string Username, string? SN);