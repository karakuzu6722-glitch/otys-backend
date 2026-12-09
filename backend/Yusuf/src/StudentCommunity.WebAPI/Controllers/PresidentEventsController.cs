using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/president")]
[Authorize(Roles = AppRoles.CommunityPresident)]
public partial class PresidentEventsController(IEventService eventService) : ControllerBase
{
    [HttpGet("communities/{cid:int}/events")]
    public async Task<ActionResult<IReadOnlyList<PresidentEventDto>>> ListEvents(int cid, CancellationToken ct)
    {
        var result = await eventService.ListForPresidentAsync(User.GetUserId(), cid, ct);
        return Ok(result);
    }

    [HttpGet("communities/{cid:int}/events/{eid:int}")]
    public async Task<ActionResult<PresidentEventDto>> GetEvent(int cid, int eid, CancellationToken ct)
    {
        var result = await eventService.GetForPresidentAsync(User.GetUserId(), cid, eid, ct);
        return Ok(result);
    }

    [HttpPost("communities/{cid:int}/events")]
    public async Task<ActionResult<PresidentEventDto>> CreateEvent(
        int cid,
        [FromBody] EventUpsertRequest request,
        CancellationToken ct)
    {
        var result = await eventService.CreateAsync(User.GetUserId(), cid, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
