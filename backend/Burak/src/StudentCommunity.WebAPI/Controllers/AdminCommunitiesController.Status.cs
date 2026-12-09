using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

public partial class AdminCommunitiesController
{
    [HttpPost("communities/{id:int}/deactivate")]
    public async Task<ActionResult<AdminCommunityDetailDto>> Deactivate(
        int id,
        [FromBody] ReasonRequest request,
        CancellationToken ct)
    {
        var result = await communityAdminService.DeactivateAsync(User.GetUserId(), id, request.Reason, ct);
        return Ok(result);
    }

    [HttpPost("communities/{id:int}/activate")]
    public async Task<ActionResult<AdminCommunityDetailDto>> Activate(int id, CancellationToken ct)
    {
        var result = await communityAdminService.ActivateAsync(User.GetUserId(), id, ct);
        return Ok(result);
    }
}
