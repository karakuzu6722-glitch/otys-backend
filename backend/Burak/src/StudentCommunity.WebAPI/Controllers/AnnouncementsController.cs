using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Announcements;
using StudentCommunity.Business.Services;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/announcements")]
public class AnnouncementsController(IAnnouncementService announcementService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AnnouncementDto>>> ListActive(CancellationToken ct)
    {
        var result = await announcementService.ListActiveAnnouncementsAsync(ct);
        return Ok(result);
    }
}
