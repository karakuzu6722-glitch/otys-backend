using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/admin/communities")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public class AdminCommunityMembersController(IMembershipService membershipService) : ControllerBase
{
    [HttpGet("{id:int}/members")]
    public async Task<ActionResult<IReadOnlyList<MemberDto>>> ListMembers(int id, CancellationToken ct)
    {
        var result = await membershipService.AdminListActiveMembersAsync(id, ct);
        return Ok(result);
    }
}
