using System.Diagnostics;

namespace ContosoDashboard.Services;

public class LocalFileScanService : IFileScanService
{
    private readonly ILogger<LocalFileScanService> _logger;

    public LocalFileScanService(ILogger<LocalFileScanService> logger)
    {
        _logger = logger;
    }

    public async Task<FileScanResult> ScanFileAsync(string filePath)
    {
        var mpCmdRunPath = FindMpCmdRun();
        if (mpCmdRunPath == null)
        {
            _logger.LogWarning("Windows Defender MpCmdRun.exe not found. Skipping virus scan (best-effort mode).");
            return new FileScanResult { IsClean = true, ScannerName = "None (scanner unavailable)" };
        }

        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = mpCmdRunPath,
                Arguments = $"-Scan -ScanType 3 -File \"{filePath}\" -DisableRemediation",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            process.Start();
            await process.WaitForExitAsync();

            return process.ExitCode switch
            {
                0 => new FileScanResult { IsClean = true, ScannerName = "Windows Defender" },
                2 => new FileScanResult
                {
                    IsClean = false,
                    ThreatName = "Threat detected by Windows Defender",
                    ScannerName = "Windows Defender"
                },
                _ => new FileScanResult
                {
                    IsClean = true,
                    ScannerName = $"Windows Defender (exit code: {process.ExitCode})"
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Virus scan failed. Allowing upload (best-effort mode).");
            return new FileScanResult { IsClean = true, ScannerName = "None (scan error)" };
        }
    }

    private static string? FindMpCmdRun()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var defenderPath = Path.Combine(programFiles, "Windows Defender", "MpCmdRun.exe");
        if (File.Exists(defenderPath))
            return defenderPath;

        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var defenderPathX86 = Path.Combine(programFilesX86, "Windows Defender", "MpCmdRun.exe");
        if (File.Exists(defenderPathX86))
            return defenderPathX86;

        return null;
    }
}
