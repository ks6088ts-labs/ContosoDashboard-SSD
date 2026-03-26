using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ContosoDashboard.Services;
using System.Security.Claims;

namespace ContosoDashboard.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class FileController : ControllerBase
{
    private readonly IDocumentService _documentService;
    private readonly IUserService _userService;

    public FileController(IDocumentService documentService, IUserService userService)
    {
        _documentService = documentService;
        _userService = userService;
    }

    [HttpGet("{documentId}")]
    public async Task<IActionResult> GetFile(int documentId, [FromQuery] bool preview = false)
    {
        var userId = await GetCurrentUserIdAsync();
        if (userId == null)
            return Unauthorized();

        try
        {
            var (content, fileName, contentType) = await _documentService.DownloadDocumentAsync(documentId, userId.Value);

            if (preview && IsPreviewable(contentType))
            {
                return File(content, contentType);
            }

            return File(content, contentType, fileName);
        }
        catch (ArgumentException)
        {
            return NotFound();
        }
    }

    private static bool IsPreviewable(string contentType)
    {
        return contentType is "application/pdf" or "image/jpeg" or "image/png";
    }

    private async Task<int?> GetCurrentUserIdAsync()
    {
        var email = User.FindFirst(ClaimTypes.Email)?.Value
            ?? User.FindFirst(ClaimTypes.Name)?.Value;

        if (email == null) return null;

        var user = await _userService.GetUserByEmailAsync(email);
        return user?.UserId;
    }
}
