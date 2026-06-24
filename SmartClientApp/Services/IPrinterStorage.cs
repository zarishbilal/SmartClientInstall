namespace SmartClientApp.Services
{/// <summary>
 /// IPrinterStorage
 /// ──────────────────────────────────────────────────────────────────────
 /// PURPOSE:
 ///     Abstracts where built zip files are physically stored.
 ///     Current implementation: LocalPrinterStorage (disk).
 ///     Future implementation:  AzureBlobPrinterStorage  (swap via config).
 ///
 /// SWAP TO AZURE:
 ///     1. Add Azure.Storage.Blobs NuGet package
 ///     2. Implement AzureBlobPrinterStorage : IPrinterStorage
 ///     3. Change appsettings.json Storage:Provider from "Local" to "AzureBlob"
 ///     4. Zero changes needed anywhere else.
 /// </summary>
    public interface IPrinterStorage
    {
        Task<string> SaveFileAsync(Guid folderId, Guid fileId, string fileName, Stream content);
        Task<Stream> GetStreamAsync(string storageKey);
        Task DeleteFileAsync(string storageKey);
        Task DeleteFolderAsync(Guid folderId);
    }
}
