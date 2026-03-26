using Microsoft.EntityFrameworkCore;
using ContosoDashboard.Data;
using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public class DocumentActivityService : IDocumentActivityService
{
    private readonly ApplicationDbContext _context;

    public DocumentActivityService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task LogActivityAsync(int documentId, int userId, string actionType, string? details = null)
    {
        var log = new DocumentActivityLog
        {
            DocumentId = documentId,
            UserId = userId,
            ActionType = actionType,
            Details = details,
            ActionDate = DateTime.UtcNow
        };

        _context.DocumentActivityLogs.Add(log);
        await _context.SaveChangesAsync();
    }

    public async Task<List<DocumentActivityLog>> GetDocumentActivitiesAsync(int documentId)
    {
        return await _context.DocumentActivityLogs
            .Include(a => a.User)
            .Where(a => a.DocumentId == documentId)
            .OrderByDescending(a => a.ActionDate)
            .ToListAsync();
    }

    public async Task<List<(string FileType, int Count)>> GetMostUploadedFileTypesAsync()
    {
        var results = await _context.Documents
            .GroupBy(d => d.FileType)
            .Select(g => new { FileType = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(10)
            .ToListAsync();

        return results.Select(r => (r.FileType, r.Count)).ToList();
    }

    public async Task<List<(string UserName, int Count)>> GetMostActiveUploadersAsync()
    {
        var results = await _context.DocumentActivityLogs
            .Where(a => a.ActionType == "Upload")
            .Include(a => a.User)
            .GroupBy(a => a.User.DisplayName)
            .Select(g => new { UserName = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(10)
            .ToListAsync();

        return results.Select(r => (r.UserName, r.Count)).ToList();
    }

    public async Task<List<DocumentActivityLog>> GetActivityReportAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? actionTypeFilter = null)
    {
        var query = _context.DocumentActivityLogs
            .Include(a => a.User)
            .Include(a => a.Document)
            .AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(a => a.ActionDate >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(a => a.ActionDate <= toDate.Value);

        if (!string.IsNullOrWhiteSpace(actionTypeFilter))
            query = query.Where(a => a.ActionType == actionTypeFilter);

        return await query
            .OrderByDescending(a => a.ActionDate)
            .Take(500)
            .ToListAsync();
    }
}
