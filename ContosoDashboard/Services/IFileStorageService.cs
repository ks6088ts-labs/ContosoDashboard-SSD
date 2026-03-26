namespace ContosoDashboard.Services;

public interface IFileStorageService
{
    Task UploadAsync(string relativePath, Stream content, string contentType);
    Task DeleteAsync(string relativePath);
    Task<Stream> DownloadAsync(string relativePath);
    Task<bool> ExistsAsync(string relativePath);
}
