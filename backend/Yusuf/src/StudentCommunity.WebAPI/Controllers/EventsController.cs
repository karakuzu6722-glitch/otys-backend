using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Services;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/events")]
public class EventsController(IEventQueryService eventQueryService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EventSummaryDto>>> ListVisible(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var result = await eventQueryService.ListVisibleEventsAsync(from, to, ct);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EventDetailDto>> GetDetail(int id, CancellationToken ct)
    {
        var result = await eventQueryService.GetVisibleEventAsync(id, ct);
        return Ok(result);
    }
}
