using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Communities;
using StudentCommunity.Business.Services;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/communities")]
public class CommunitiesController(ICommunityQueryService communityQueryService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CommunityListItemDto>>> ListActive(CancellationToken ct)
    {
        var result = await communityQueryService.ListActiveAsync(ct);
        return Ok(result);
    }
}
