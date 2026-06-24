namespace SmartClientApp.Services
{
    /// <summary>
    /// LocalPackageStorage
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Stores built zip files on the local server disk.
    ///     Used in development and can be used in single-server production.
    ///
    /// CONFIG (appsettings.json):
    ///     "Storage": { "Provider": "Local", "LocalPath": "PackageStorage" }
    ///
    /// STORAGE KEY FORMAT:
    ///     "{bundleId}.zip"  — just the filename, no path.
    ///     Full path is resolved at runtime using ContentRootPath.
    /// </summary>
    public class LocalPackageStorage : IPackageStorage
    {
        private readonly string _storagePath;

        public LocalPackageStorage(IConfiguration configuration, IWebHostEnvironment env)
        {
            var relativePath = configuration["Storage:LocalPath"]
                ?? throw new InvalidOperationException("Storage:LocalPath is not configured.");

            // Resolve relative to the app's content root (project folder), not wwwroot.
            _storagePath = Path.IsPathRooted(relativePath)
                ? relativePath
                : Path.Combine(env.ContentRootPath, relativePath);

            Directory.CreateDirectory(_storagePath);
        }

        public Task<string> SaveAsync(Guid bundleId, byte[] zipBytes)
        {
            var storageKey = $"{bundleId}.zip";
            var fullPath = Path.Combine(_storagePath, storageKey);
            File.WriteAllBytes(fullPath, zipBytes);
            return Task.FromResult(storageKey);
        }

        public Task<Stream> GetStreamAsync(string storageKey)
        {
            var fullPath = Path.Combine(_storagePath, storageKey);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException($"Package file not found: {storageKey}");

            Stream stream = File.OpenRead(fullPath);
            return Task.FromResult(stream);
        }

        public Task DeleteAsync(string storageKey)
        {
            var fullPath = Path.Combine(_storagePath, storageKey);
            if (File.Exists(fullPath))
                File.Delete(fullPath);
            return Task.CompletedTask;
        }

        public async Task DeleteManyAsync(IEnumerable<string> storageKeys)
        {
            foreach (var key in storageKeys)
                await DeleteAsync(key);
        }
    }
}
