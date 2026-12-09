using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;

namespace StudentCommunity.Business.Tests;

public class ApplicationTimingTests
{
    [Fact]
    public async Task Approve_AfterTwoDays_RecordsUtcAppliedAndDecidedAtWithTwoDayDelta()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var service = host.Get<IApplicationService>();
        var applied = await service.ApplyAsync(student.Id, community.Id);

        host.Clock.Advance(TimeSpan.FromDays(2));

        var approved = await service.ApproveAsync(president.Id, community.Id, applied.Id);

        Assert.NotNull(approved.DecidedAt);
        Assert.Equal(DateTimeKind.Utc, approved.AppliedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, approved.DecidedAt.Value.Kind);
        Assert.Equal(TimeSpan.FromDays(2), approved.DecidedAt.Value - approved.AppliedAt);

        host.Db.ChangeTracker.Clear();
        var stored = await host.Db.MembershipApplications.AsNoTracking().SingleAsync(a => a.Id == applied.Id);
        Assert.Equal(DateTimeKind.Utc, stored.AppliedAt.Kind);
        Assert.NotNull(stored.DecidedAt);
        Assert.Equal(DateTimeKind.Utc, stored.DecidedAt.Value.Kind);
        Assert.Equal(TimeSpan.FromDays(2), stored.DecidedAt.Value - stored.AppliedAt);
    }

    [Fact]
    public async Task Reject_AfterTwoDays_RecordsUtcDecisionTimeAndReason()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var service = host.Get<IApplicationService>();
        var applied = await service.ApplyAsync(student.Id, community.Id);

        host.Clock.Advance(TimeSpan.FromDays(2));

        var rejected = await service.RejectAsync(president.Id, community.Id, applied.Id, "Dönem kontenjanı doldu.");

        Assert.NotNull(rejected.DecidedAt);
        Assert.Equal(DateTimeKind.Utc, rejected.AppliedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, rejected.DecidedAt.Value.Kind);
        Assert.Equal(TimeSpan.FromDays(2), rejected.DecidedAt.Value - rejected.AppliedAt);
        Assert.Equal("Dönem kontenjanı doldu.", rejected.RejectionReason);
    }
}
