namespace SmartClientApp.Services
{
    /// <summary>
    /// IPackageStorage
    /// ──────────────────────────────────────────────────────────────────────
    /// PURPOSE:
    ///     Abstracts where built zip files are physically stored.
    ///     Current implementation: LocalPackageStorage (disk).
    ///     Future implementation:  AzureBlobPackageStorage (swap via config).
    ///
    /// SWAP TO AZURE:
    ///     1. Add Azure.Storage.Blobs NuGet package
    ///     2. Implement AzureBlobPackageStorage : IPackageStorage
    ///     3. Change appsettings.json Storage:Provider from "Local" to "AzureBlob"
    ///     4. Zero changes needed anywhere else.
    /// </summary>
    public interface IPackageStorage
    {
        /// <summary>
        /// Saves zip bytes to storage. Returns the storage key (filename or blob name)
        /// that should be persisted in PackageBundles.StorageKey.
        /// </summary>
        Task<string> SaveAsync(Guid bundleId, byte[] zipBytes);

        /// <summary>
        /// Opens a readable stream for the zip. Used by the download API endpoint.
        /// Caller is responsible for disposing the stream.
        /// </summary>
        Task<Stream> GetStreamAsync(string storageKey);

        /// <summary>
        /// Deletes a single zip from storage. Used when user deletes a package.
        /// </summary>
        Task DeleteAsync(string storageKey);

        /// <summary>
        /// Deletes all zips whose storage keys are provided.
        /// Used by the startup expiry sweep.
        /// </summary>
        Task DeleteManyAsync(IEnumerable<string> storageKeys);
    }
}
