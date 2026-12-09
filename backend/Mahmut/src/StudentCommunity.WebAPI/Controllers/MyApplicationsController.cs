using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Business.Services;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/me")]
public class MyApplicationsController(IApplicationService applicationService) : ControllerBase
{
    [HttpGet("applications")]
    public async Task<ActionResult<IReadOnlyList<MyApplicationDto>>> ListMyApplications(CancellationToken ct)
    {
        var result = await applicationService.ListMyApplicationsAsync(User.GetUserId(), ct);
        return Ok(result);
    }
}
