using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/admin/events")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public partial class AdminEventsController(IAdminEventService adminEventService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<IReadOnlyList<AdminEventDto>>> ListPending(CancellationToken ct)
    {
        var result = await adminEventService.ListPendingAsync(ct);
        return Ok(result);
    }

    [HttpPost("{id:int}/approve")]
    public async Task<ActionResult<AdminEventDto>> Approve(int id, CancellationToken ct)
    {
        var result = await adminEventService.ApproveAsync(User.GetUserId(), id, ct);
        return Ok(result);
    }

    [HttpPost("{id:int}/reject")]
    public async Task<ActionResult<AdminEventDto>> Reject(
        int id,
        [FromBody] ReasonRequest request,
        CancellationToken ct)
    {
        var result = await adminEventService.RejectAsync(User.GetUserId(), id, request.Reason, ct);
        return Ok(result);
    }
}
