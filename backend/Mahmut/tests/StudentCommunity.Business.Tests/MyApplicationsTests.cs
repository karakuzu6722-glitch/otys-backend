using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class MyApplicationsTests
{
    [Fact]
    public async Task MyApplications_ReturnsOnlyOwn_WithRejectionReason()
    {
        await using var host = await TestHost.CreateAsync();
        var studentA = await host.CreateStudentAsync("Öğrenci A");
        var studentB = await host.CreateStudentAsync("Öğrenci B");
        var president = await host.CreateStudentAsync("Başkan");
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var service = host.Get<IApplicationService>();

        var appA = await service.ApplyAsync(studentA.Id, community.Id);
        await service.ApplyAsync(studentB.Id, community.Id);

        var appAEntity = await host.Db.MembershipApplications.SingleAsync(a => a.Id == appA.Id);
        appAEntity.Status = ApplicationStatus.Rejected;
        appAEntity.RejectionReason = "Kontenjan dolu";
        appAEntity.DecidedById = president.Id;
        appAEntity.DecidedAt = host.Clock.GetUtcNow().UtcDateTime;
        await host.Db.SaveChangesAsync();

        var listA = await service.ListMyApplicationsAsync(studentA.Id);

        var item = Assert.Single(listA);
        Assert.Equal(appA.Id, item.Id);
        Assert.Equal(ApplicationStatus.Rejected, item.Status);
        Assert.Equal("Kontenjan dolu", item.RejectionReason);
        Assert.NotNull(item.DecidedAt);
    }
}
