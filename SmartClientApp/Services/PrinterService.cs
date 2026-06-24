using Dapper;
using SmartClientApp.Data;
using SmartClientApp.Models;

namespace SmartClientApp.Services
{
    public sealed class PrinterFileUpload
    {
        public string FileName { get; init; } = string.Empty;
        public Stream Content { get; init; } = Stream.Null;
    }

    public class PrinterService
    {
        private readonly DapperContext _db;
        private readonly IPrinterStorage _storage;

        public PrinterService(DapperContext db, IPrinterStorage storage)
        {
            _db = db;
            _storage = storage;
        }

        /// <summary>All folders for the logged-in tech.</summary>
        public async Task<List<PrinterFolder>> GetFoldersAsync(string techEmail)
        {
            using var conn = _db.CreateConnection();

            var folders = await conn.QueryAsync<PrinterFolder>(
                """
                SELECT Id, TechEmail, Name, FileCount, CreatedAt
                FROM SCPrinterFolder
                WHERE TechEmail = @Email
                ORDER BY CreatedAt DESC
                """,
                new { Email = techEmail });

            return folders.ToList();
        }

        /// <summary>One folder if it exists and belongs to this tech; otherwise null.</summary>
        public async Task<PrinterFolder?> GetFolderAsync(Guid folderId, string techEmail)
        {
            using var conn = _db.CreateConnection();

            return await conn.QueryFirstOrDefaultAsync<PrinterFolder>(
                """
                SELECT Id, TechEmail, Name, FileCount, CreatedAt
                FROM SCPrinterFolder
                WHERE Id = @Id AND TechEmail = @Email
                """,
                new { Id = folderId, Email = techEmail });
        }

        /// <summary>Files inside a folder (ownership checked via parent folder).</summary>
        public async Task<List<PrinterFile>> GetFilesAsync(Guid folderId, string techEmail)
        {
            if (!await FolderExistsForTechAsync(folderId, techEmail))
                return [];

            using var conn = _db.CreateConnection();

            var files = await conn.QueryAsync<PrinterFile>(
                """
                SELECT Id, FolderId, FileName, StorageKey, UploadedAt
                FROM SCPrinterFile
                WHERE FolderId = @FolderId
                ORDER BY FileName
                """,
                new { FolderId = folderId });

            return files.ToList();
        }

        /// <summary>Creates folder + saves files to disk + inserts DB rows.</summary>
        public async Task<Guid> CreateFolderWithFilesAsync(
            string techEmail,
            string name,
            IReadOnlyList<PrinterFileUpload> files)
        {
            if (string.IsNullOrWhiteSpace(techEmail))
                throw new ArgumentException("Tech email is required.", nameof(techEmail));

            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Folder name is required.", nameof(name));

            if (files is null || files.Count == 0)
                throw new ArgumentException("At least one file is required.", nameof(files));

            var folderId = Guid.NewGuid();
            var savedKeys = new List<string>();
            var fileRows = new List<PrinterFile>();

            try
            {
                foreach (var upload in files)
                {
                    var fileId = Guid.NewGuid();
                    var storageKey = await _storage.SaveFileAsync(
                        folderId, fileId, upload.FileName, upload.Content);

                    savedKeys.Add(storageKey);

                    fileRows.Add(new PrinterFile
                    {
                        Id = fileId,
                        FolderId = folderId,
                        FileName = Path.GetFileName(upload.FileName),
                        StorageKey = storageKey,
                        UploadedAt = DateTime.UtcNow
                    });
                }

                using var conn = _db.CreateConnection();
                conn.Open();
                using var tx = conn.BeginTransaction();

                await conn.ExecuteAsync(
                    """
                    INSERT INTO SCPrinterFolder (Id, TechEmail, Name, FileCount, CreatedAt)
                    VALUES (@Id, @TechEmail, @Name, @FileCount, GETUTCDATE())
                    """,
                    new
                    {
                        Id = folderId,
                        TechEmail = techEmail,
                        Name = name.Trim(),
                        FileCount = fileRows.Count
                    },
                    tx);

                foreach (var file in fileRows)
                {
                    await conn.ExecuteAsync(
                        """
                        INSERT INTO SCPrinterFile (Id, FolderId, FileName, StorageKey, UploadedAt)
                        VALUES (@Id, @FolderId, @FileName, @StorageKey, @UploadedAt)
                        """,
                        file,
                        tx);
                }

                tx.Commit();
                return folderId;
            }
            catch
            {
                foreach (var key in savedKeys)
                    await _storage.DeleteFileAsync(key);

                await _storage.DeleteFolderAsync(folderId);
                throw;
            }
        }

        /// <summary>Deletes folder, files on disk, and DB rows.</summary>
        public async Task<bool> DeleteFolderAsync(Guid folderId, string techEmail)
        {
            var folder = await GetFolderAsync(folderId, techEmail);
            if (folder is null)
                return false;

            using var conn = _db.CreateConnection();

            var storageKeys = (await conn.QueryAsync<string>(
                """
                SELECT StorageKey
                FROM SCPrinterFile
                WHERE FolderId = @FolderId
                """,
                new { FolderId = folderId })).ToList();

            foreach (var key in storageKeys)
                await _storage.DeleteFileAsync(key);

            await _storage.DeleteFolderAsync(folderId);

            conn.Open();
            using var tx = conn.BeginTransaction();

            await conn.ExecuteAsync(
                "DELETE FROM SCPrinterFile WHERE FolderId = @FolderId",
                new { FolderId = folderId },
                tx);

            await conn.ExecuteAsync(
                "DELETE FROM SCPrinterFolder WHERE Id = @Id AND TechEmail = @Email",
                new { Id = folderId, Email = techEmail },
                tx);

            tx.Commit();
            return true;
        }

        /// <summary>For download API: returns stream + original file name.</summary>
        public async Task<(Stream? Stream, string? FileName, string? Error)> GetFileForDownloadAsync(
            Guid fileId,
            string techEmail)
        {
            using var conn = _db.CreateConnection();

            var file = await conn.QueryFirstOrDefaultAsync<PrinterFile>(
                """
                SELECT f.Id, f.FolderId, f.FileName, f.StorageKey, f.UploadedAt
                FROM SCPrinterFile f
                INNER JOIN SCPrinterFolder pf ON pf.Id = f.FolderId
                WHERE f.Id = @FileId AND pf.TechEmail = @Email
                """,
                new { FileId = fileId, Email = techEmail });

            if (file is null)
                return (null, null, "File not found.");

            try
            {
                var stream = await _storage.GetStreamAsync(file.StorageKey);
                return (stream, file.FileName, null);
            }
            catch (FileNotFoundException)
            {
                return (null, null, "File is missing on server.");
            }
        }

        private async Task<bool> FolderExistsForTechAsync(Guid folderId, string techEmail)
        {
            using var conn = _db.CreateConnection();

            var count = await conn.ExecuteScalarAsync<int>(
                """
                SELECT COUNT(1)
                FROM SCPrinterFolder
                WHERE Id = @Id AND TechEmail = @Email
                """,
                new { Id = folderId, Email = techEmail });

            return count > 0;
        }
    }
}