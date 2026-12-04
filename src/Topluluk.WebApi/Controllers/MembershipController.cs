using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Topluluk.Business.Common;
using Topluluk.Business.Dtos;
using Topluluk.Business.Services;

namespace Topluluk.WebApi.Controllers;

/// <summary>FR-12. Salt okunur: üye çıkarma ucu yoktur (BR-05).</summary>
[ApiController]
[Authorize(Roles = Roles.President)]
public class MembershipController(MembershipService service) : ControllerBase
{
    [HttpGet("api/president/communities/{communityId:int}/members")]
    public Task<ListResult<MemberDto>> GetActiveMembers(int communityId, CancellationToken ct) =>
        service.GetActiveMembersAsync(communityId, ct);
}
