using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/president")]
[Authorize(Roles = AppRoles.CommunityPresident)]
public class PresidentMembersController(IMembershipService membershipService) : ControllerBase
{
    [HttpGet("communities/{cid:int}/members")]
    public async Task<ActionResult<IReadOnlyList<MemberDto>>> ListMembers(int cid, CancellationToken ct)
    {
        var result = await membershipService.ListActiveMembersAsync(User.GetUserId(), cid, ct);
        return Ok(result);
    }
}
