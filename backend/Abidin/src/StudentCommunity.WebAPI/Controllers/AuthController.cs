using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Auth;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    IAuthService authService,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager) : ControllerBase
{
    [HttpGet("kvkk")]
    [AllowAnonymous]
    public ActionResult<KvkkInfoDto> GetKvkk() => Ok(authService.GetKvkkInfo());

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, ct);

        if (result.Status == LoginStatus.Succeeded && result.UserId.HasValue)
        {
            var user = await userManager.FindByIdAsync(result.UserId.Value.ToString());
            if (user is not null)
            {
                await signInManager.SignInAsync(user, isPersistent: false);
            }
        }

        return Ok(new LoginResponse(result.Status, result.User, result.Kvkk));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<MeDto>> Me(CancellationToken ct)
    {
        var me = await authService.GetMeAsync(User.GetUserId(), ct);
        return Ok(me);
    }
}
