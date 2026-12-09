using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests.Infrastructure;

public static class TestData
{
    private static int _counter;

    public static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    public static async Task<AppUser> CreateStudentAsync(
        this TestHost host,
        string? name = null,
        bool active = true,
        string? password = null)
    {
        var seq = Interlocked.Increment(ref _counter);
        var studentNo = $"2026{seq:D6}";
        var email = $"{studentNo}@universite.example";

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = name ?? $"Test Öğrenci {seq}",
            StudentNumber = studentNo,
            DepartmentId = host.DefaultDepartmentId,
            AccountStatus = active ? AccountStatus.Active : AccountStatus.Passive,
            CreatedAt = host.Clock.GetUtcNow().UtcDateTime
        };

        var result = await host.Users.CreateAsync(user, password ?? GeneratePassword());
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Description)));

        var roleResult = await host.Users.AddToRoleAsync(user, AppRoles.Student);
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(e => e.Description)));

        return user;
    }

    public static async Task<AppUser> CreateAdminAsync(this TestHost host, string? password = null)
    {
        var seq = Interlocked.Increment(ref _counter);
        var email = $"admin{seq}@universite.example";

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = $"Sistem Yöneticisi {seq}",
            AccountStatus = AccountStatus.Active,
            CreatedAt = host.Clock.GetUtcNow().UtcDateTime
        };

        var result = await host.Users.CreateAsync(user, password ?? GeneratePassword());
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Description)));

        var roleResult = await host.Users.AddToRoleAsync(user, AppRoles.SuperAdmin);
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(e => e.Description)));

        return user;
    }

    public static async Task<Community> CreateCommunityAsync(
        this TestHost host,
        string? name = null,
        CommunityStatus status = CommunityStatus.Active)
    {
        var seq = Interlocked.Increment(ref _counter);
        var communityName = name ?? $"Test Topluluğu {seq}";
        var now = host.Clock.GetUtcNow().UtcDateTime;

        var community = new Community
        {
            Name = communityName,
            NormalizedName = CommunityNameNormalizer.Normalize(communityName),
            FoundedYear = 2020,
            Description = "Test topluluğu açıklaması.",
            AcademicAdvisor = "Dr. Öğr. Üyesi Test Danışman",
            ContactInfo = $"topluluk{seq}@universite.example",
            Status = status,
            CreatedAt = now,
            UpdatedAt = now
        };

        host.Db.Communities.Add(community);
        await host.Db.SaveChangesAsync();
        return community;
    }

    public static async Task<Membership> AddMemberAsync(
        this TestHost host,
        int userId,
        int communityId,
        MembershipStatus status = MembershipStatus.Active,
        int? termId = null)
    {
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var membership = new Membership
        {
            UserId = userId,
            CommunityId = communityId,
            AcademicTermId = termId ?? host.DefaultTermId,
            StartDate = now,
            EndDate = status == MembershipStatus.Active ? null : now,
            Status = status
        };

        host.Db.Memberships.Add(membership);
        await host.Db.SaveChangesAsync();
        return membership;
    }

    public static async Task<PresidentAssignment> MakePresidentAsync(
        this TestHost host,
        int userId,
        int communityId,
        int? assignedById = null)
    {
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var actorId = assignedById ?? (await host.CreateAdminAsync()).Id;

        var assignment = new PresidentAssignment
        {
            UserId = userId,
            CommunityId = communityId,
            AssignedById = actorId,
            StartDate = now,
            Status = AssignmentStatus.Active
        };
        host.Db.PresidentAssignments.Add(assignment);
        await host.Db.SaveChangesAsync();

        var hasActiveMembership = await host.Db.Memberships.AnyAsync(m =>
            m.UserId == userId &&
            m.CommunityId == communityId &&
            m.Status == MembershipStatus.Active);

        if (!hasActiveMembership)
        {
            host.Db.Memberships.Add(new Membership
            {
                UserId = userId,
                CommunityId = communityId,
                AcademicTermId = host.DefaultTermId,
                StartDate = now,
                Status = MembershipStatus.Active,
                SourcePresidentAssignmentId = assignment.Id
            });
            await host.Db.SaveChangesAsync();
        }

        var user = await host.Users.FindByIdAsync(userId.ToString());
        Assert.NotNull(user);
        if (!await host.Users.IsInRoleAsync(user, AppRoles.CommunityPresident))
        {
            var roleResult = await host.Users.AddToRoleAsync(user, AppRoles.CommunityPresident);
            Assert.True(roleResult.Succeeded);
        }

        return assignment;
    }

    public static async Task<MembershipApplication> CreatePendingApplicationAsync(
        this TestHost host,
        int userId,
        int communityId,
        DateTime? appliedAt = null)
    {
        var application = new MembershipApplication
        {
            ApplicantId = userId,
            CommunityId = communityId,
            AppliedAt = appliedAt ?? host.Clock.GetUtcNow().UtcDateTime,
            Status = ApplicationStatus.Pending
        };

        host.Db.MembershipApplications.Add(application);
        await host.Db.SaveChangesAsync();
        return application;
    }

    public static async Task<Event> CreateEventAsync(
        this TestHost host,
        int communityId,
        EventStatus status,
        DateTime start,
        DateTime end,
        int? createdById = null)
    {
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var creatorId = createdById ?? (await host.CreateStudentAsync()).Id;

        var ev = new Event
        {
            CommunityId = communityId,
            Name = "Test Etkinliği",
            Description = "Test etkinlik açıklaması.",
            Location = "Konferans Salonu A",
            StartTime = start,
            EndTime = end,
            Status = status,
            CreatedById = creatorId,
            CreatedAt = now,
            UpdatedAt = now
        };

        host.Db.Events.Add(ev);
        await host.Db.SaveChangesAsync();
        return ev;
    }
}
