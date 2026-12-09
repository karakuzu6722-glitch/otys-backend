using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Settings;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/admin/settings")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public class AdminSettingsController(ISettingsService settingsService) : ControllerBase
{
    [HttpGet("application-limit")]
    public async Task<ActionResult<ApplicationLimitDto>> GetApplicationLimit(CancellationToken ct)
    {
        var result = await settingsService.GetApplicationLimitAsync(ct);
        return Ok(result);
    }

    [HttpPut("application-limit")]
    public async Task<ActionResult<ApplicationLimitDto>> UpdateApplicationLimit(
        [FromBody] UpdateApplicationLimitRequest request,
        CancellationToken ct)
    {
        var result = await settingsService.UpdateApplicationLimitAsync(User.GetUserId(), request.Value, ct);
        return Ok(result);
    }
}
