using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Settings;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface ISettingsService
{
    Task<ApplicationLimitDto> UpdateApplicationLimitAsync(int adminId, int? value, CancellationToken ct = default);
}

public sealed partial class SettingsService
{
    public async Task<ApplicationLimitDto> UpdateApplicationLimitAsync(
        int adminId,
        int? value,
        CancellationToken ct = default)
    {
        if (!featureOptions.Value.ApplicationLimitEnabled)
        {
            throw new FeatureDisabledException();
        }

        if (!value.HasValue || value.Value < 1)
        {
            throw new ValidationFailedException(
                "value",
                ErrorMessages.InvalidLimit,
                ErrorCodes.InvalidLimit,
                ErrorMessages.InvalidLimit);
        }

        var newLimit = value.Value;

        // BR-01 & FR-21: Tüm topluluklardaki Pending başvuru + Active üyelik toplamı yeni değerden büyük öğrenci varsa reddet.
        var activeByUser = await db.Memberships
            .AsNoTracking()
            .Where(m => m.Status == MembershipStatus.Active)
            .GroupBy(m => m.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var pendingByUser = await db.MembershipApplications
            .AsNoTracking()
            .Where(a => a.Status == ApplicationStatus.Pending)
            .GroupBy(a => a.ApplicantId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var totals = new Dictionary<int, int>();
        foreach (var item in activeByUser)
        {
            totals[item.UserId] = item.Count;
        }

        foreach (var item in pendingByUser)
        {
            totals[item.UserId] = totals.GetValueOrDefault(item.UserId) + item.Count;
        }

        var exceedingStudentCount = totals.Values.Count(total => total > newLimit);
        if (exceedingStudentCount > 0)
        {
            throw new ConflictException(
                ErrorCodes.LimitBelowCurrentUsage,
                ErrorMessages.LimitBelowCurrentUsage(exceedingStudentCount));
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var existing = await db.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == SystemSettingKeys.ApplicationLimit, ct);

        var oldValue = existing is not null &&
                       int.TryParse(existing.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedOld)
            ? parsedOld
            : featureOptions.Value.ApplicationLimitInitialValue;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        if (existing is null)
        {
            existing = new SystemSetting
            {
                Key = SystemSettingKeys.ApplicationLimit,
                Value = newLimit.ToString(CultureInfo.InvariantCulture),
                UpdatedById = adminId,
                UpdatedAt = now
            };
            db.SystemSettings.Add(existing);
            await db.SaveChangesAsync(ct);
        }
        else
        {
            existing.Value = newLimit.ToString(CultureInfo.InvariantCulture);
            existing.UpdatedById = adminId;
            existing.UpdatedAt = now;
        }

        auditLogger.Add(
            adminId,
            AuditActionType.ApplicationLimitChanged,
            "SystemSetting",
            existing.Id,
            details: $"{oldValue} → {newLimit}");

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new ApplicationLimitDto(true, newLimit, now);
    }
}
