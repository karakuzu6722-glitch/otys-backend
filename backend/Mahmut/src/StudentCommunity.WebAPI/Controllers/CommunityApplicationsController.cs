using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/communities")]
public class CommunityApplicationsController(IApplicationService applicationService) : ControllerBase
{
    [HttpPost("{id:int}/applications")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<ActionResult<MyApplicationDto>> Apply(int id, CancellationToken ct)
    {
        var result = await applicationService.ApplyAsync(User.GetUserId(), id, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }
}
