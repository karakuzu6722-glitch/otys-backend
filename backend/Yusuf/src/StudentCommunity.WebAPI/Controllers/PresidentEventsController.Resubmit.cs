using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

public partial class PresidentEventsController
{
    [HttpPut("communities/{cid:int}/events/{eid:int}/resubmit")]
    public async Task<ActionResult<PresidentEventDto>> ResubmitEvent(
        int cid,
        int eid,
        [FromBody] EventUpsertRequest request,
        CancellationToken ct)
    {
        var result = await eventService.ResubmitAsync(User.GetUserId(), cid, eid, request, ct);
        return Ok(result);
    }
}
