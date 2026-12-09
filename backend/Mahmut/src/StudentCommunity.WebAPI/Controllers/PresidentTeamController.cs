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
public class PresidentTeamController(IManagementTeamService managementTeamService) : ControllerBase
{
    [HttpGet("communities/{cid:int}/management-team")]
    public async Task<ActionResult<ManagementTeamDto>> ListManagementTeam(int cid, CancellationToken ct)
    {
        var result = await managementTeamService.ListAsync(User.GetUserId(), cid, ct);
        return Ok(result);
    }

    [HttpPost("communities/{cid:int}/management-team")]
    public async Task<ActionResult<TeamRoleDto>> AddManagementTeamMember(
        int cid,
        [FromBody] AddTeamRoleRequest request,
        CancellationToken ct)
    {
        var result = await managementTeamService.AddAsync(
            User.GetUserId(),
            cid,
            request.MembershipId,
            request.Title,
            ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("communities/{cid:int}/management-team/{roleId:int}/end")]
    public async Task<ActionResult<TeamRoleDto>> EndManagementTeamRole(int cid, int roleId, CancellationToken ct)
    {
        var result = await managementTeamService.EndAsync(User.GetUserId(), cid, roleId, ct);
        return Ok(result);
    }
}
