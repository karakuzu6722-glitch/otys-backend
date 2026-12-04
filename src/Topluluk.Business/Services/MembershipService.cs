using Microsoft.EntityFrameworkCore;
using Topluluk.Business.Abstractions;
using Topluluk.Business.Common;
using Topluluk.Business.Dtos;
using Topluluk.DataAccess;
using Topluluk.Entities.Membership;

namespace Topluluk.Business.Services;

/// <summary>Üyelik oluşturma (DR-04, DR-10) ve FR-12 aktif üye listesi. Üye çıkarma yoktur (BR-05).</summary>
public class MembershipService(
    AppDbContext db,
    ICurrentUser currentUser,
    ICommunityAccessGuard accessGuard,
    IAuditLogger audit)
{
    // shortcut: Türkiye 2016'dan beri sabit UTC+3; saat dilimi kuralı değişirse TimeZoneInfo("Europe/Istanbul") kullan.
    private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <summary>
    /// Onaylanan başvuru için aktif üyeliği bağlama ekler; SaveChanges çağıran tarafındır (aynı transaction).
    /// Üyelik işlem tarihini kapsayan döneme, yoksa son tanımlı döneme bağlanır ve uyarı günlüğe yazılır (DR-10).
    /// </summary>
    public async Task AddFromApplicationAsync(MembershipApplication application, int actorId, DateTime nowUtc,
        CancellationToken ct = default)
    {
        var today = (nowUtc + TurkeyOffset).Date;
        var terms = db.AcademicTerms.AsNoTracking();

        var termId = await terms.Where(t => t.StartDate <= today && t.EndDate >= today)
            .OrderByDescending(t => t.StartDate).Select(t => (int?)t.Id).FirstOrDefaultAsync(ct);

        if (termId is null)
        {
            var last = await terms.OrderByDescending(t => t.StartDate).ThenByDescending(t => t.Id)
                .Select(t => new { t.Id, t.Name }).FirstOrDefaultAsync(ct)
                ?? throw new BusinessRuleException(Messages.NoAcademicTerm);
            termId = last.Id;
            audit.Add(actorId, AuditActions.MembershipTermWarning, nameof(MembershipApplication), application.Id, "Uyarı",
                $"İşlem tarihini ({today:yyyy-MM-dd}) kapsayan akademik dönem bulunamadı; üyelik son tanımlı döneme ({last.Name}) bağlandı.");
        }

        db.Memberships.Add(new CommunityMembership
        {
            UserId = application.ApplicantId,
            CommunityId = application.CommunityId,
            AcademicTermId = termId.Value,
            StartDate = nowUtc,
            Status = MembershipStatus.Active,
            Application = application,
        });
    }

    // FR-12
    public async Task<ListResult<MemberDto>> GetActiveMembersAsync(int communityId, CancellationToken ct = default)
    {
        if (!await db.Communities.AnyAsync(c => c.Id == communityId, ct))
            throw new NotFoundException(Messages.CommunityNotFound);
        if (!await accessGuard.IsActivePresidentAsync(communityId, ct))
            throw new ForbiddenException(); // BR-02, BR-09

        var items = await db.Memberships.AsNoTracking()
            .Where(m => m.CommunityId == communityId && m.Status == MembershipStatus.Active)
            .OrderBy(m => m.StartDate).ThenBy(m => m.Id)
            .Select(m => new MemberDto(
                m.Id,
                m.UserId,
                m.User.FullName,
                m.User.StudentNumber,
                m.User.Department!.Faculty.Name,
                m.User.Department!.Name,
                m.StartDate))
            .ToListAsync(ct);

        // Listeyi açan kişi bu topluluğun aktif başkanıdır; ondan başka aktif üye yoksa mesaj gösterilir.
        var presidentId = currentUser.UserId;
        var message = items.All(m => m.UserId == presidentId) ? Messages.NoOtherActiveMembers : null;
        return new ListResult<MemberDto>(items, message);
    }
}
