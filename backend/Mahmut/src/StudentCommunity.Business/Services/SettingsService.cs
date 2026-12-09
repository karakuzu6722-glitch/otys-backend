using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentCommunity.Business.Dtos.Settings;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Options;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface ISettingsService
{
    Task<ApplicationLimitDto> GetApplicationLimitAsync(CancellationToken ct = default);
    Task EnsureWithinApplicationLimitAsync(int userId, CancellationToken ct = default);
}

public sealed partial class SettingsService(
    AppDbContext db,
    IOptions<FeatureOptions> featureOptions,
    IAuditLogger auditLogger,
    TimeProvider timeProvider) : ISettingsService
{
    public async Task<ApplicationLimitDto> GetApplicationLimitAsync(CancellationToken ct = default)
    {
        if (!featureOptions.Value.ApplicationLimitEnabled)
        {
            return new ApplicationLimitDto(false, null, null);
        }

        var setting = await db.SystemSettings
            .AsNoTracking()
            .Where(s => s.Key == SystemSettingKeys.ApplicationLimit)
            .Select(s => new { s.Value, s.UpdatedAt })
            .FirstOrDefaultAsync(ct);

        if (setting is not null &&
            int.TryParse(setting.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return new ApplicationLimitDto(true, parsed, setting.UpdatedAt);
        }

        return new ApplicationLimitDto(true, featureOptions.Value.ApplicationLimitInitialValue, null);
    }

    public async Task EnsureWithinApplicationLimitAsync(int userId, CancellationToken ct = default)
    {
        if (!featureOptions.Value.ApplicationLimitEnabled)
        {
            return;
        }

        var settingValue = await db.SystemSettings
            .AsNoTracking()
            .Where(s => s.Key == SystemSettingKeys.ApplicationLimit)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);

        var limit = int.TryParse(settingValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : featureOptions.Value.ApplicationLimitInitialValue;

        var activeMemberships = await db.Memberships
            .AsNoTracking()
            .CountAsync(m => m.UserId == userId && m.Status == MembershipStatus.Active, ct);

        var pendingApplications = await db.MembershipApplications
            .AsNoTracking()
            .CountAsync(a => a.ApplicantId == userId && a.Status == ApplicationStatus.Pending, ct);

        // BR-01: Toplam başvuru/üyelik sınırı aşılamaz; yeni kayıt sayım >= limit ise reddedilir.
        if (activeMemberships + pendingApplications >= limit)
        {
            throw new ConflictException(ErrorCodes.ApplicationLimitReached, ErrorMessages.ApplicationLimitReached);
        }
    }
}
