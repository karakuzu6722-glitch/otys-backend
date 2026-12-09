using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

public partial class PresidentApplicationsController
{
    [HttpPost("communities/{cid:int}/applications/{aid:int}/approve")]
    public async Task<ActionResult<ApplicationReviewDto>> ApproveApplication(int cid, int aid, CancellationToken ct)
    {
        var result = await applicationService.ApproveAsync(User.GetUserId(), cid, aid, ct);
        return Ok(result);
    }

    [HttpPost("communities/{cid:int}/applications/{aid:int}/reject")]
    public async Task<ActionResult<ApplicationReviewDto>> RejectApplication(
        int cid,
        int aid,
        [FromBody] ReasonRequest request,
        CancellationToken ct)
    {
        var result = await applicationService.RejectAsync(User.GetUserId(), cid, aid, request.Reason, ct);
        return Ok(result);
    }
}
