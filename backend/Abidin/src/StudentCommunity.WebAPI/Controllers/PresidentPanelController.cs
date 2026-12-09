using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Common;
using StudentCommunity.Business.Dtos.President;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/president")]
[Authorize(Roles = AppRoles.CommunityPresident)]
public class PresidentPanelController(
    IPresidentAccessService presidentAccessService,
    IPresidentDashboardService dashboardService) : ControllerBase
{
    [HttpGet("community")]
    public async Task<ActionResult<ManagedCommunityDto>> GetManagedCommunity(CancellationToken ct)
    {
        var managed = await presidentAccessService.GetManagedCommunityAsync(User.GetUserId(), ct);
        if (managed is null)
        {
            throw new NotFoundException(ErrorCodes.NoManagedCommunity, ErrorMessages.NoManagedCommunity);
        }

        return Ok(managed);
    }

    [HttpGet("communities/{cid:int}/dashboard")]
    public async Task<ActionResult<PresidentDashboardDto>> GetDashboard(int cid, CancellationToken ct)
    {
        var result = await dashboardService.GetDashboardAsync(User.GetUserId(), cid, ct);
        return Ok(result);
    }
}
