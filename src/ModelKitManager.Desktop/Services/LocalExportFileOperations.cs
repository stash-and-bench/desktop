namespace ModelKitManager.Desktop.Services;

// Narrow fault-injection boundary for write, disk-flush, and replacement failures.
internal class LocalExportFileOperations
{
    public virtual FileStream CreateTemporaryFile(string path) => new(
        path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
        bufferSize: 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);

    public virtual void FlushToDisk(FileStream stream) => stream.Flush(flushToDisk: true);

    public virtual void Commit(string temporaryPath, string destinationPath, bool overwrite)
    {
        // Both names are in the same directory/volume: this is a rename, never a copy/delete.
        // Do not delete the destination or fall back to copying if replacement fails.
        File.Move(temporaryPath, destinationPath, overwrite);
    }
}
