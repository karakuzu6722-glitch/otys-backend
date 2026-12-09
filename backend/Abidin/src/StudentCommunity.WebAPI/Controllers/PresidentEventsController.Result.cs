using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

public partial class PresidentEventsController
{
    [HttpPost("communities/{cid:int}/events/{eid:int}/result")]
    public async Task<ActionResult<PresidentEventDto>> RecordEventResult(
        int cid,
        int eid,
        [FromBody] EventResultRequest request,
        CancellationToken ct)
    {
        var result = await eventService.RecordResultAsync(User.GetUserId(), cid, eid, request, ct);
        return Ok(result);
    }
}
