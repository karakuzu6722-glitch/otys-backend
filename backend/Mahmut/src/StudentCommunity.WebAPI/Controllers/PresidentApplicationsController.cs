using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/president")]
[Authorize(Roles = AppRoles.CommunityPresident)]
public partial class PresidentApplicationsController(IApplicationService applicationService) : ControllerBase
{
    [HttpGet("communities/{cid:int}/applications")]
    public async Task<ActionResult<IReadOnlyList<ApplicationReviewDto>>> ListApplications(
        int cid,
        [FromQuery] ApplicationStatus status = ApplicationStatus.Pending,
        CancellationToken ct = default)
    {
        var result = await applicationService.ListForCommunityAsync(User.GetUserId(), cid, status, ct);
        return Ok(result);
    }

    [HttpGet("communities/{cid:int}/applications/counts")]
    public async Task<ActionResult<ApplicationCountsDto>> GetApplicationCounts(int cid, CancellationToken ct)
    {
        var result = await applicationService.GetCountsAsync(User.GetUserId(), cid, ct);
        return Ok(result);
    }
}
