using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

public partial class AdminEventsController
{
    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminEventDto>> Correct(
        int id,
        [FromBody] EventCorrectionRequest request,
        CancellationToken ct)
    {
        var result = await adminEventService.CorrectAsync(User.GetUserId(), id, request, ct);
        return Ok(result);
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<AdminEventDto>> Cancel(
        int id,
        [FromBody] ReasonRequest request,
        CancellationToken ct)
    {
        var result = await adminEventService.CancelAsync(User.GetUserId(), id, request.Reason, ct);
        return Ok(result);
    }
}
