using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentCommunity.Business.Dtos.Auth;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Options;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface IAuthService
{
    KvkkInfoDto GetKvkkInfo();
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<MeDto> GetMeAsync(int userId, CancellationToken ct = default);
}

public sealed class AuthService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    IStudentVerificationService verificationService,
    IPresidentAccessService presidentAccessService,
    IOptions<KvkkOptions> kvkkOptions,
    TimeProvider timeProvider) : IAuthService
{
    public KvkkInfoDto GetKvkkInfo()
    {
        var opts = kvkkOptions.Value;
        return new KvkkInfoDto(opts.Version, opts.Text);
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Identifier))
        {
            errors["identifier"] = ["E-posta veya öğrenci numarası zorunludur."];
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            errors["password"] = ["Parola zorunludur."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors);
        }

        var verification = await verificationService.VerifyAsync(
            request.Identifier!.Trim(),
            request.Password!,
            ct);

        // NFR-08: Hatalı bilgi, pasif hesap, bilinmeyen kullanıcı ve kilitlenme aynı hata ile döner.
        if (!verification.Succeeded || !verification.UserId.HasValue)
        {
            throw new AuthenticationFailedException();
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == verification.UserId.Value, ct);
        if (user is null || user.AccountStatus != AccountStatus.Active)
        {
            throw new AuthenticationFailedException();
        }

        var kvkk = kvkkOptions.Value;
        var needsKvkkConsent = user.KvkkConsentAt is null ||
            !string.Equals(user.KvkkTextVersion, kvkk.Version, StringComparison.Ordinal);

        if (needsKvkkConsent)
        {
            if (request.KvkkAccepted == true &&
                string.Equals(request.KvkkVersion, kvkk.Version, StringComparison.Ordinal))
            {
                user.KvkkConsentAt = timeProvider.GetUtcNow().UtcDateTime;
                user.KvkkTextVersion = kvkk.Version;
                await db.SaveChangesAsync(ct);
            }
            else
            {
                return new LoginResult(
                    LoginStatus.KvkkConsentRequired,
                    UserId: null,
                    User: null,
                    Kvkk: new KvkkInfoDto(kvkk.Version, kvkk.Text));
            }
        }

        var me = await GetMeAsync(user.Id, ct);
        return new LoginResult(LoginStatus.Succeeded, user.Id, me, Kvkk: null);
    }

    public async Task<MeDto> GetMeAsync(int userId, CancellationToken ct = default)
    {
        var info = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                Email = u.Email ?? string.Empty,
                u.StudentNumber,
                FacultyName = u.Department != null ? u.Department.Faculty.Name : null,
                DepartmentName = u.Department != null ? u.Department.Name : null
            })
            .FirstOrDefaultAsync(ct);

        if (info is null)
        {
            throw new NotFoundException(ErrorCodes.UserNotFound, ErrorMessages.UserNotFound);
        }

        var appUser = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException(ErrorCodes.UserNotFound, ErrorMessages.UserNotFound);

        var roles = await userManager.GetRolesAsync(appUser);
        var managedCommunity = await presidentAccessService.GetManagedCommunityAsync(userId, ct);

        return new MeDto(
            info.Id,
            info.FullName,
            info.Email,
            info.StudentNumber,
            info.FacultyName,
            info.DepartmentName,
            roles.ToArray(),
            managedCommunity);
    }
}
