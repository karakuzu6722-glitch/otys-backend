using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/admin/memberships")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public class AdminMembershipsController(IMembershipService membershipService) : ControllerBase
{
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<MemberDto>> Cancel(
        int id,
        [FromBody] ReasonRequest request,
        CancellationToken ct)
    {
        var result = await membershipService.CancelMembershipAsync(User.GetUserId(), id, request.Reason, ct);
        return Ok(result);
    }
}
