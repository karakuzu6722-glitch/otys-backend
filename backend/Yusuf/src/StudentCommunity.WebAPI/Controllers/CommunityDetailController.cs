using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Communities;
using StudentCommunity.Business.Services;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/communities")]
public class CommunityDetailController(ICommunityDetailService communityDetailService) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CommunityDetailDto>> GetDetail(int id, CancellationToken ct)
    {
        var result = await communityDetailService.GetActiveDetailAsync(id, User.GetUserId(), ct);
        return Ok(result);
    }
}
