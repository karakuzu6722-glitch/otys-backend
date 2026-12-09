using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Business.Services;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/me")]
public class MyMembershipsController(IMembershipService membershipService) : ControllerBase
{
    [HttpGet("memberships")]
    public async Task<ActionResult<MyMembershipsDto>> GetMyMemberships(CancellationToken ct)
    {
        var result = await membershipService.GetMyMembershipsAsync(User.GetUserId(), ct);
        return Ok(result);
    }
}
