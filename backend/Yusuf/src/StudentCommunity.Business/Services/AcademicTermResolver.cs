using Microsoft.EntityFrameworkCore;
using StudentCommunity.DataAccess;

namespace StudentCommunity.Business.Services;

public interface IAcademicTermResolver
{
    Task<(int TermId, bool IsFallback)> ResolveAsync(DateTime utcNow, CancellationToken ct = default);
}

public sealed class AcademicTermResolver(AppDbContext db) : IAcademicTermResolver
{
    public async Task<(int TermId, bool IsFallback)> ResolveAsync(DateTime utcNow, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(utcNow);

        var coveringTerm = await db.AcademicTerms
            .AsNoTracking()
            .Where(t => t.StartDate <= today && today <= t.EndDate)
            .OrderByDescending(t => t.StartDate)
            .Select(t => new { t.Id })
            .FirstOrDefaultAsync(ct);

        if (coveringTerm is not null)
        {
            return (coveringTerm.Id, false);
        }

        var fallbackTerm = await db.AcademicTerms
            .AsNoTracking()
            .OrderByDescending(t => t.StartDate)
            .Select(t => new { t.Id })
            .FirstOrDefaultAsync(ct);

        if (fallbackTerm is not null)
        {
            return (fallbackTerm.Id, true);
        }

        throw new InvalidOperationException("Sistemde tanımlı akademik dönem bulunmamaktadır.");
    }
}
