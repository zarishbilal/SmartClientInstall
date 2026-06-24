namespace SmartClientApp.Services
{
    public class LocalPrinterStorage : IPrinterStorage
    {
        private readonly string _storagePath;

        public LocalPrinterStorage(IConfiguration configuration, IWebHostEnvironment env)
        {
            var relativePath = configuration["Storage:PrinterPath"]
                ?? throw new InvalidOperationException("Storage:PrinterPath is not configured.");

            _storagePath = Path.IsPathRooted(relativePath)
                ? relativePath
                : Path.Combine(env.ContentRootPath, relativePath);

            Directory.CreateDirectory(_storagePath);
        }

        public async Task<string> SaveFileAsync(Guid folderId, Guid fileId, string fileName, Stream content)
        {
            var safeName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeName))
                throw new ArgumentException("File name is required.", nameof(fileName));

            var folderPath = Path.Combine(_storagePath, folderId.ToString("N"));
            Directory.CreateDirectory(folderPath);

            var diskFileName = $"{fileId:N}_{safeName}";
            var fullPath = Path.Combine(folderPath, diskFileName);

            await using var fileStream = File.Create(fullPath);
            await content.CopyToAsync(fileStream);

            // Stored in DB as: "{folderId}/{fileId}_{originalName}"
            return $"{folderId:N}/{fileId:N}_{safeName}";
        }

        public Task<Stream> GetStreamAsync(string storageKey)
        {
            var fullPath = ResolvePath(storageKey);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException($"Printer file not found: {storageKey}");

            Stream stream = File.OpenRead(fullPath);
            return Task.FromResult(stream);
        }

        public Task DeleteFileAsync(string storageKey)
        {
            var fullPath = ResolvePath(storageKey);
            if (File.Exists(fullPath))
                File.Delete(fullPath);

            return Task.CompletedTask;
        }

        public Task DeleteFolderAsync(Guid folderId)
        {
            var folderPath = Path.Combine(_storagePath, folderId.ToString("N"));
            if (Directory.Exists(folderPath))
                Directory.Delete(folderPath, recursive: true);

            return Task.CompletedTask;
        }

        private string ResolvePath(string storageKey)
        {
            // storageKey format: "folderId/fileId_filename.ext"
            var separator = storageKey.IndexOf('/');
            if (separator <= 0 || separator == storageKey.Length - 1)
                throw new ArgumentException("Invalid storage key.", nameof(storageKey));

            var folderPart = storageKey[..separator];
            var filePart = storageKey[(separator + 1)..];

            return Path.Combine(_storagePath, folderPart, filePart);
        }
    }
}