using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Dtos.Auth;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Extensions;

namespace StudentCommunity.WebAPI.Controllers;

[ApiController]
[Route("api/auth")]
public class PasswordController(
    IPasswordService passwordService,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager) : ControllerBase
{
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        await passwordService.ChangePasswordAsync(userId, request, ct);

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is not null)
        {
            await signInManager.RefreshSignInAsync(user);
        }

        return NoContent();
    }
}
