using System.IO.Compression;
using SmartClientApp.Models;

namespace SmartClientApp.Services
{
    /// <summary>
    /// ZipBuilderService
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Builds the complete zip package in memory.
    ///     Reads template files from PackageTemplates\ on disk,
    ///     injects the generated System.Config, and returns raw zip bytes.
    ///
    /// ZIP STRUCTURE PRODUCED:
    ///     [PackageName].zip
    ///     ├── {RootFiles\*}         ← all files from PackageTemplates\RootFiles\
    ///     └── SC Automate\
    ///         ├── {SCAutomate\*}    ← all files from PackageTemplates\SCAutomate\
    ///         │                        (System.Config is SKIPPED — generated below)
    ///         └── System.Config     ← freshly generated XML for this package
    ///
    /// NOTE:
    ///     Everything runs in memory. No temp files written to disk.
    ///     System.IO.Compression is part of .NET BCL — no extra NuGet needed.
    /// </summary>
    public class ZipBuilderService
    {
        private readonly string _templatesPath;
        private readonly SystemConfigService _systemConfigService;

        private const string ScAutomateZipFolder = "SC Automate";
        private const string SystemConfigFileName = "System.Config";

        public ZipBuilderService(
            IConfiguration configuration,
            IWebHostEnvironment env,
            SystemConfigService systemConfigService)
        {
            _systemConfigService = systemConfigService;

            var relativePath = configuration["Storage:TemplatesPath"]
                ?? throw new InvalidOperationException("Storage:TemplatesPath is not configured.");

            _templatesPath = Path.IsPathRooted(relativePath)
                ? relativePath
                : Path.Combine(env.ContentRootPath, relativePath);
        }

        /// <summary>
        /// Builds the zip in memory and returns the raw bytes.
        /// </summary>
        public byte[] Build(IList<PackageSite> sites)
        {
            var xmlContent = _systemConfigService.GenerateXml(sites);

            using var memoryStream = new MemoryStream();

            using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
            {
                // ── Root files ────────────────────────────────────────
                var rootFilesPath = Path.Combine(_templatesPath, "RootFiles");
                if (Directory.Exists(rootFilesPath))
                {
                    foreach (var file in Directory.GetFiles(rootFilesPath))
                    {
                        var fileName = Path.GetFileName(file);
                        if (fileName == ".gitkeep") continue;

                        var entry = archive.CreateEntry(fileName, CompressionLevel.Optimal);
                        using var entryStream = entry.Open();
                        using var fileStream = File.OpenRead(file);
                        fileStream.CopyTo(entryStream);
                    }
                }

                // ── SC Automate files (skip the template System.Config) ──
                var scAutomatePath = Path.Combine(_templatesPath, "SCAutomate");
                if (Directory.Exists(scAutomatePath))
                {
                    foreach (var file in Directory.GetFiles(scAutomatePath))
                    {
                        var fileName = Path.GetFileName(file);
                        if (fileName == ".gitkeep") continue;

                        // Skip the template System.Config — we generate a fresh one below
                        if (string.Equals(fileName, SystemConfigFileName,
                                StringComparison.OrdinalIgnoreCase))
                            continue;

                        var entryPath = $"{ScAutomateZipFolder}/{fileName}";
                        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
                        using var entryStream = entry.Open();
                        using var fileStream = File.OpenRead(file);
                        fileStream.CopyTo(entryStream);
                    }
                }

                // ── Generated System.Config ───────────────────────────
                var configEntry = archive.CreateEntry(
                    $"{ScAutomateZipFolder}/{SystemConfigFileName}",
                    CompressionLevel.Optimal);

                using var configStream = configEntry.Open();
                using var configWriter = new StreamWriter(configStream, System.Text.Encoding.UTF8);
                configWriter.Write(xmlContent);
            }

            return memoryStream.ToArray();
        }
    }
}
