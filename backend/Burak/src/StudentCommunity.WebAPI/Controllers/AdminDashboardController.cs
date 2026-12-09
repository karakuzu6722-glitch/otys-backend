using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/admin/dashboard")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public class AdminDashboardController(ICommunityAdminService communityAdminService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard(CancellationToken ct)
    {
        var result = await communityAdminService.GetDashboardAsync(ct);
        return Ok(result);
    }
}
