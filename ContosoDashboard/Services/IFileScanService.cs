namespace ContosoDashboard.Services;

public interface IFileScanService
{
    Task<FileScanResult> ScanFileAsync(string filePath);
}

public class FileScanResult
{
    public bool IsClean { get; set; }
    public string? ThreatName { get; set; }
    public string ScannerName { get; set; } = string.Empty;
}
