using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class CommunityListTests
{
    [Fact]
    public async Task ListActive_ReturnsOnlyActiveCommunities()
    {
        await using var host = await TestHost.CreateAsync();
        var activeB = await host.CreateCommunityAsync("Müzik Topluluğu", CommunityStatus.Active);
        var activeA = await host.CreateCommunityAsync("Bilim Topluluğu", CommunityStatus.Active);
        await host.CreateCommunityAsync("Pasif Topluluk", CommunityStatus.Passive);

        var student = await host.CreateStudentAsync();
        await host.AddMemberAsync(student.Id, activeA.Id);

        var service = host.Get<ICommunityQueryService>();
        var list = await service.ListActiveAsync();

        Assert.Equal(2, list.Count);
        Assert.Equal(activeA.Id, list[0].Id);
        Assert.Equal(1, list[0].ActiveMemberCount);
        Assert.Equal(activeB.Id, list[1].Id);
        Assert.Equal(0, list[1].ActiveMemberCount);
    }

    [Fact]
    public async Task ListActive_NoActive_ReturnsEmpty()
    {
        await using var host = await TestHost.CreateAsync();
        await host.CreateCommunityAsync("Pasif Topluluk", CommunityStatus.Passive);

        var service = host.Get<ICommunityQueryService>();
        var list = await service.ListActiveAsync();

        Assert.Empty(list);
    }
}
