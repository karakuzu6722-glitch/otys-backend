using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;

namespace StudentCommunity.Business.Tests;

public class PendingApplicationsTests
{
    [Fact]
    public async Task ListPending_OrderedOldestFirst_WithMinimalStudentInfo()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync("Başkan");
        var student1 = await host.CreateStudentAsync("Birinci Öğrenci");
        var student2 = await host.CreateStudentAsync("İkinci Öğrenci");
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var t0 = host.Clock.GetUtcNow().UtcDateTime;
        await host.CreatePendingApplicationAsync(student2.Id, community.Id, t0.AddHours(2));
        await host.CreatePendingApplicationAsync(student1.Id, community.Id, t0.AddHours(1));

        var service = host.Get<IApplicationService>();
        var list = await service.ListForCommunityAsync(president.Id, community.Id);

        Assert.Equal(2, list.Count);
        Assert.Equal(student1.Id, list[0].ApplicantUserId);
        Assert.Equal("Birinci Öğrenci", list[0].ApplicantName);
        Assert.Equal(student1.StudentNumber, list[0].StudentNumber);
        Assert.Equal("Mühendislik Fakültesi", list[0].FacultyName);
        Assert.Equal("Bilgisayar Mühendisliği", list[0].DepartmentName);
        Assert.Equal(student2.Id, list[1].ApplicantUserId);
    }

    [Fact]
    public async Task ListPending_OtherPresident_Forbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var presidentA = await host.CreateStudentAsync();
        var communityA = await host.CreateCommunityAsync("A");
        var communityB = await host.CreateCommunityAsync("B");
        await host.MakePresidentAsync(presidentA.Id, communityA.Id);
        var service = host.Get<IApplicationService>();

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.ListForCommunityAsync(presidentA.Id, communityB.Id));
    }
}
