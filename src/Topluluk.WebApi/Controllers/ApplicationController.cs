using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Topluluk.Business.Common;
using Topluluk.Business.Dtos;
using Topluluk.Business.Services;

namespace Topluluk.WebApi.Controllers;

/// <summary>
/// FR-04, FR-05 (Öğrenci) ve FR-10, FR-11 (Topluluk Başkanı).
/// Rol kontrolü burada; topluluk bazlı başkan kontrolü servis katmanında (NFR-03, BR-09).
/// </summary>
[ApiController]
[Authorize]
public class ApplicationController(ApplicationService service) : ControllerBase
{
    // FR-04
    [HttpPost("api/communities/{communityId:int}/applications")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<ApplicationCreatedDto>> Apply(int communityId, CancellationToken ct)
    {
        var result = await service.ApplyAsync(communityId, ct);
        return CreatedAtAction(nameof(GetMineById), new { id = result.Id }, result);
    }

    // FR-05
    [HttpGet("api/applications/mine")]
    [Authorize(Roles = Roles.Student)]
    public Task<ListResult<MyApplicationDto>> GetMine(CancellationToken ct) => service.GetMineAsync(ct);

    // FR-05 (sahibi değilse 403)
    [HttpGet("api/applications/{id:int}")]
    [Authorize(Roles = Roles.Student)]
    public Task<MyApplicationDto> GetMineById(int id, CancellationToken ct) => service.GetMineByIdAsync(id, ct);

    // FR-10
    [HttpGet("api/president/communities/{communityId:int}/applications/pending")]
    [Authorize(Roles = Roles.President)]
    public Task<ListResult<PendingApplicationDto>> GetPending(int communityId, CancellationToken ct) =>
        service.GetPendingAsync(communityId, ct);

    // FR-11
    [HttpPost("api/president/applications/{id:int}/approve")]
    [Authorize(Roles = Roles.President)]
    public Task<DecisionResultDto> Approve(int id, CancellationToken ct) => service.ApproveAsync(id, ct);

    // FR-11 — gövde boş olsa da servise ulaşır ki Türkçe "Ret gerekçesi zorunludur" dönsün.
    [HttpPost("api/president/applications/{id:int}/reject")]
    [Authorize(Roles = Roles.President)]
    public Task<DecisionResultDto> Reject(int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RejectRequest? request, CancellationToken ct) =>
        service.RejectAsync(id, request?.Reason, ct);
}
