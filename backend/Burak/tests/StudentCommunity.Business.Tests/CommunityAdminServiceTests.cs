using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class CommunityAdminServiceTests
{
    private static CommunityCreateRequest ValidCreateRequest(string name = "Robotik Topluluğu", int? presidentUserId = null) =>
        new(
            Name: name,
            FoundedYear: 2021,
            Description: "Robotik projeleri geliştiren öğrenci topluluğu.",
            AcademicAdvisor: "Prof. Dr. Kurgu Danışman",
            ContactInfo: "robotik@universite.example",
            PresidentUserId: presidentUserId);

    [Fact]
    public async Task Create_Valid_CreatesActiveCommunity_AndAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var service = host.Get<ICommunityAdminService>();

        var created = await service.CreateAsync(admin.Id, ValidCreateRequest("Yazılım ve Kodlama"));

        Assert.Equal("Yazılım ve Kodlama", created.Name);
        Assert.Equal(CommunityStatus.Active, created.Status);
        Assert.Null(created.President);

        var audit = await host.Db.AuditLogs.SingleAsync(a =>
            a.ActionType == AuditActionType.CommunityCreated &&
            a.TargetEntity == "Community" &&
            a.TargetId == created.Id);
        Assert.Equal(admin.Id, audit.ActorUserId);
    }

    [Fact]
    public async Task Create_WithPresident_CreatesMembershipAssignmentAndRole()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var student = await host.CreateStudentAsync("Başkan Adayı");
        var service = host.Get<ICommunityAdminService>();

        var created = await service.CreateAsync(admin.Id, ValidCreateRequest("Müzik Topluluğu", student.Id));

        Assert.NotNull(created.President);
        Assert.Equal(student.Id, created.President.UserId);
        Assert.Equal(1, created.ActiveMemberCount);
        Assert.True(await host.Users.IsInRoleAsync(student, AppRoles.CommunityPresident));
        Assert.True(await host.Users.IsInRoleAsync(student, AppRoles.Student));

        Assert.True(await host.Db.Memberships.AnyAsync(m =>
            m.CommunityId == created.Id && m.UserId == student.Id && m.Status == MembershipStatus.Active));
        Assert.True(await host.Db.AuditLogs.AnyAsync(a => a.ActionType == AuditActionType.CommunityCreated));
        Assert.True(await host.Db.AuditLogs.AnyAsync(a => a.ActionType == AuditActionType.PresidentAssigned));
    }

    [Fact]
    public async Task Create_DuplicateName_CaseInsensitiveTurkish_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        await host.CreateCommunityAsync("yazılım", CommunityStatus.Passive);

        var service = host.Get<ICommunityAdminService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(admin.Id, ValidCreateRequest("YAZILIM")));

        Assert.Equal(ErrorCodes.CommunityNameExists, ex.Code);
    }

    [Fact]
    public async Task Create_MissingRequiredFields_ReturnsAllFieldErrors()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var service = host.Get<ICommunityAdminService>();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(admin.Id, new CommunityCreateRequest(" ", null, "", "  ", null)));

        Assert.Equal(ErrorCodes.ValidationFailed, ex.Code);
        Assert.True(ex.Errors.ContainsKey("name"));
        Assert.True(ex.Errors.ContainsKey("foundedYear"));
        Assert.True(ex.Errors.ContainsKey("description"));
        Assert.True(ex.Errors.ContainsKey("academicAdvisor"));
        Assert.True(ex.Errors.ContainsKey("contactInfo"));
    }

    [Fact]
    public async Task Create_InvalidFoundedYear_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var service = host.Get<ICommunityAdminService>();

        var exLow = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(admin.Id, ValidCreateRequest() with { FoundedYear = 1899 }));
        Assert.True(exLow.Errors.ContainsKey("foundedYear"));

        var exFuture = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(admin.Id, ValidCreateRequest() with { FoundedYear = host.Clock.GetUtcNow().Year + 1 }));
        Assert.True(exFuture.Errors.ContainsKey("foundedYear"));
    }

    [Fact]
    public async Task Create_PresidentPassiveAccount_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var passiveStudent = await host.CreateStudentAsync("Pasif Öğrenci", active: false);
        var service = host.Get<ICommunityAdminService>();

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(admin.Id, ValidCreateRequest("Tiyatro Topluluğu", passiveStudent.Id)));

        Assert.Equal(ErrorCodes.PresidentNotEligible, ex.Code);
    }

    [Fact]
    public async Task Create_PresidentAlreadyPresidentElsewhere_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var student = await host.CreateStudentAsync();
        var existing = await host.CreateCommunityAsync("Mevcut Topluluk");
        await host.MakePresidentAsync(student.Id, existing.Id, admin.Id);

        var service = host.Get<ICommunityAdminService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(admin.Id, ValidCreateRequest("Yeni Topluluk", student.Id)));

        Assert.Equal(ErrorCodes.PresidentAlreadyAssigned, ex.Code);
    }

    [Fact]
    public async Task Update_ChangesFields_AndAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Eski Ad");
        var service = host.Get<ICommunityAdminService>();

        var updated = await service.UpdateAsync(admin.Id, community.Id, new CommunityUpsertRequest(
            "Yeni Ad",
            2019,
            "Güncel açıklama",
            "Doç. Dr. Yeni Danışman",
            "yeni@universite.example"));

        Assert.Equal("Yeni Ad", updated.Name);
        Assert.Equal(2019, updated.FoundedYear);
        Assert.Equal("Güncel açıklama", updated.Description);
        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.CommunityUpdated && a.TargetId == community.Id));
    }

    [Fact]
    public async Task Update_DuplicateName_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        await host.CreateCommunityAsync("Fotoğrafçılık");
        var other = await host.CreateCommunityAsync("Satranç");
        var service = host.Get<ICommunityAdminService>();

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateAsync(admin.Id, other.Id, new CommunityUpsertRequest(
                "fotoğrafçılık", 2020, "Açıklama", "Danışman", "iletisim@universite.example")));

        Assert.Equal(ErrorCodes.CommunityNameExists, ex.Code);
    }

    [Fact]
    public async Task ListAll_IncludesPassiveCommunitiesAndPresidentInfo()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var active = await host.CreateCommunityAsync("Aktif Topluluk", CommunityStatus.Active);
        var passive = await host.CreateCommunityAsync("Pasif Topluluk", CommunityStatus.Passive);
        var president = await host.CreateStudentAsync("Başkan Ali");
        await host.MakePresidentAsync(president.Id, active.Id, admin.Id);

        var service = host.Get<ICommunityAdminService>();
        var all = await service.ListAllAsync();

        Assert.Equal(2, all.Total);
        Assert.Equal(1, all.Active);
        Assert.Equal(1, all.Passive);
        Assert.Equal(2, all.Items.Count);

        var activeItem = all.Items.Single(i => i.Id == active.Id);
        Assert.NotNull(activeItem.President);
        Assert.Equal(president.FullName, activeItem.President.FullName);

        var passiveItem = all.Items.Single(i => i.Id == passive.Id);
        Assert.Null(passiveItem.President);
    }

    [Fact]
    public async Task GetDetail_IncludesEventsOfAllStatuses()
    {
        await using var host = await TestHost.CreateAsync();
        var community = await host.CreateCommunityAsync("Etkinlik Topluluğu");
        var student = await host.CreateStudentAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;

        await host.CreateEventAsync(community.Id, EventStatus.PendingApproval, now.AddDays(1), now.AddDays(1).AddHours(2), student.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddDays(2), now.AddDays(2).AddHours(2), student.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Rejected, now.AddDays(3), now.AddDays(3).AddHours(2), student.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Completed, now.AddDays(-2), now.AddDays(-2).AddHours(2), student.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Cancelled, now.AddDays(4), now.AddDays(4).AddHours(2), student.Id);

        var service = host.Get<ICommunityAdminService>();
        var detail = await service.GetDetailAsync(community.Id);

        Assert.Equal(5, detail.Events.Count);
        Assert.Contains(detail.Events, e => e.Status == EventStatus.PendingApproval);
        Assert.Contains(detail.Events, e => e.Status == EventStatus.Published);
        Assert.Contains(detail.Events, e => e.Status == EventStatus.Rejected);
        Assert.Contains(detail.Events, e => e.Status == EventStatus.Completed);
        Assert.Contains(detail.Events, e => e.Status == EventStatus.Cancelled);
    }

    [Fact]
    public async Task Dashboard_ReturnsCounts()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var comm1 = await host.CreateCommunityAsync("Topluluk 1", CommunityStatus.Active);
        await host.CreateCommunityAsync("Topluluk 2", CommunityStatus.Active);
        await host.CreateCommunityAsync("Topluluk 3", CommunityStatus.Passive);

        var president = await host.CreateStudentAsync();
        await host.MakePresidentAsync(president.Id, comm1.Id, admin.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        await host.CreateEventAsync(comm1.Id, EventStatus.PendingApproval, now.AddDays(1), now.AddDays(1).AddHours(2), president.Id);
        await host.CreateEventAsync(comm1.Id, EventStatus.Published, now.AddDays(2), now.AddDays(2).AddHours(2), president.Id);

        var service = host.Get<ICommunityAdminService>();
        var dashboard = await service.GetDashboardAsync();

        Assert.Equal(3, dashboard.TotalCommunities);
        Assert.Equal(2, dashboard.ActiveCommunities);
        Assert.Equal(1, dashboard.PassiveCommunities);
        Assert.Equal(1, dashboard.WithPresident);
        Assert.Equal(2, dashboard.WithoutPresident);
        Assert.Equal(1, dashboard.PendingEventApprovals);
        Assert.Equal(3, dashboard.RecentlyUpdated.Count);
    }
}
