using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = AppRoles.SuperAdmin)]
public partial class AdminCommunitiesController(ICommunityAdminService communityAdminService) : ControllerBase
{
    [HttpGet("communities")]
    public async Task<ActionResult<AdminCommunityListDto>> ListAll(
        [FromQuery] CommunityStatus? status,
        CancellationToken ct)
    {
        var result = await communityAdminService.ListAllAsync(status, ct);
        return Ok(result);
    }

    [HttpGet("communities/{id:int}")]
    public async Task<ActionResult<AdminCommunityDetailDto>> GetDetail(int id, CancellationToken ct)
    {
        var result = await communityAdminService.GetDetailAsync(id, ct);
        return Ok(result);
    }

    [HttpPost("communities")]
    public async Task<ActionResult<AdminCommunityDetailDto>> Create(
        [FromBody] CommunityCreateRequest request,
        CancellationToken ct)
    {
        var result = await communityAdminService.CreateAsync(User.GetUserId(), request, ct);
        return CreatedAtAction(nameof(GetDetail), new { id = result.Id }, result);
    }

    [HttpPut("communities/{id:int}")]
    public async Task<ActionResult<AdminCommunityDetailDto>> Update(
        int id,
        [FromBody] CommunityUpsertRequest request,
        CancellationToken ct)
    {
        var result = await communityAdminService.UpdateAsync(User.GetUserId(), id, request, ct);
        return Ok(result);
    }

    [HttpGet("students")]
    public async Task<ActionResult<IReadOnlyList<StudentOptionDto>>> SearchStudents(
        [FromQuery] string? search,
        CancellationToken ct)
    {
        var result = await communityAdminService.SearchStudentsAsync(search, ct);
        return Ok(result);
    }
}
