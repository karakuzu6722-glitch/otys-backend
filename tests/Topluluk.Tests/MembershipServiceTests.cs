using Microsoft.EntityFrameworkCore;
using Topluluk.Business.Common;
using Topluluk.Entities.Membership;

namespace Topluluk.Tests;

/// <summary>TC-04: FR-12 aktif üye listesi.</summary>
public sealed class MembershipServiceTests : IDisposable
{
    private readonly TestDb _testDb = new();
    private readonly FixedTime _time = new(TestDb.Now);

    public void Dispose() => _testDb.Dispose();

    private Actor As(int userId, string[] roles) => new(_testDb.NewContext(), _time, userId, roles);
    private Actor PresidentA => As(Ids.PresidentA, Actor.President);

    [Fact]
    public async Task Members_OnlyPresident_ReturnsMessage()
    {
        var result = await PresidentA.Memberships.GetActiveMembersAsync(Ids.CommunityA);

        Assert.Equal(Messages.NoOtherActiveMembers, result.Message);
        Assert.Equal(Ids.PresidentA, Assert.Single(result.Items).UserId);
    }

    [Fact]
    public async Task Members_OnlyActiveListedWithFields_AndApprovedAppearsImmediately()
    {
        await using (var db = _testDb.NewContext())
        {
            // Geçmiş döneme ait pasif üyelik listede görünmemeli.
            db.Memberships.Add(new CommunityMembership
            {
                UserId = Ids.StudentMehmet, CommunityId = Ids.CommunityA, AcademicTermId = Ids.OlderTerm,
                StartDate = new(2026, 2, 15), EndDate = new(2026, 6, 30), Status = MembershipStatus.Passive,
            });
            await db.SaveChangesAsync();
        }
        var applicationId = (await As(Ids.StudentEce, Actor.Student).Applications.ApplyAsync(Ids.CommunityA)).Id;
        await PresidentA.Applications.ApproveAsync(applicationId);

        var result = await PresidentA.Memberships.GetActiveMembersAsync(Ids.CommunityA);

        Assert.Null(result.Message);
        Assert.Equal([Ids.PresidentA, Ids.StudentEce], result.Items.Select(m => m.UserId));
        var ece = result.Items[1];
        Assert.Equal(("Ece Yılmaz", "4567890123", "Mühendislik Fakültesi", "Bilgisayar Mühendisliği", TestDb.Now.UtcDateTime),
            (ece.FullName, ece.StudentNumber, ece.Faculty, ece.Department, ece.StartDate));
    }

    [Fact]
    public async Task Members_OtherPresidentOrStudent_Forbidden()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            As(Ids.PresidentB, Actor.President).Memberships.GetActiveMembersAsync(Ids.CommunityA));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            As(Ids.StudentEce, Actor.Student).Memberships.GetActiveMembersAsync(Ids.CommunityA));
    }

    [Fact]
    public async Task Members_UnknownCommunity_NotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => PresidentA.Memberships.GetActiveMembersAsync(999));
    }

    [Fact]
    public async Task Database_SecondActiveMembershipInSameCommunity_IsBlockedByFilteredUniqueIndex()
    {
        await using var db = _testDb.NewContext();
        db.Memberships.Add(new CommunityMembership
        {
            UserId = Ids.PresidentA, CommunityId = Ids.CommunityA, AcademicTermId = Ids.CurrentTerm,
            StartDate = TestDb.Now.UtcDateTime, Status = MembershipStatus.Active,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
