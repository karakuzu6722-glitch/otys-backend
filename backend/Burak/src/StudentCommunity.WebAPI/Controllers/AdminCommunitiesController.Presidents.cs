using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

public partial class AdminCommunitiesController
{
    [HttpGet("communities/{id:int}/president-candidates")]
    public async Task<ActionResult<IReadOnlyList<StudentOptionDto>>> ListPresidentCandidates(int id, CancellationToken ct)
    {
        var result = await communityAdminService.ListPresidentCandidatesAsync(id, ct);
        return Ok(result);
    }

    [HttpPost("communities/{id:int}/president")]
    public async Task<ActionResult<AdminCommunityDetailDto>> AssignPresident(
        int id,
        [FromBody] AssignPresidentRequest request,
        CancellationToken ct)
    {
        var result = await communityAdminService.AssignPresidentAsync(User.GetUserId(), id, request.UserId, ct);
        return Ok(result);
    }

    [HttpPost("communities/{id:int}/president/remove")]
    public async Task<ActionResult<AdminCommunityDetailDto>> RemovePresident(
        int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReasonRequest? request,
        CancellationToken ct)
    {
        var result = await communityAdminService.RemovePresidentAsync(User.GetUserId(), id, request?.Reason, ct);
        return Ok(result);
    }
}
