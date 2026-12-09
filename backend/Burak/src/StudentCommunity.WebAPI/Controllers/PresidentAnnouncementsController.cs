using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Announcements;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/president")]
[Authorize(Roles = AppRoles.CommunityPresident)]
public class PresidentAnnouncementsController(IAnnouncementService announcementService) : ControllerBase
{
    [HttpGet("communities/{cid:int}/announcements")]
    public async Task<ActionResult<IReadOnlyList<PresidentAnnouncementDto>>> ListAnnouncements(int cid, CancellationToken ct)
    {
        var result = await announcementService.ListForPresidentAsync(User.GetUserId(), cid, ct);
        return Ok(result);
    }

    [HttpPost("communities/{cid:int}/announcements")]
    public async Task<ActionResult<AnnouncementDto>> CreateAnnouncement(
        int cid,
        [FromBody] AnnouncementCreateRequest request,
        CancellationToken ct)
    {
        var result = await announcementService.CreateAsync(User.GetUserId(), cid, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
