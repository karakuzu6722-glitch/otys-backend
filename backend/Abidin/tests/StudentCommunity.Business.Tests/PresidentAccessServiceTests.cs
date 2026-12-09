using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class PresidentAccessServiceTests
{
    [Fact]
    public async Task EnsureActivePresident_ActiveAssignment_DoesNotThrow()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync("Yazılım Topluluğu");
        await host.MakePresidentAsync(student.Id, community.Id);

        var service = host.Get<IPresidentAccessService>();
        await service.EnsureActivePresidentAsync(student.Id, community.Id);
    }

    [Fact]
    public async Task EnsureActivePresident_NoAssignment_ThrowsForbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();

        var service = host.Get<IPresidentAccessService>();
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.EnsureActivePresidentAsync(student.Id, community.Id));
    }

    [Fact]
    public async Task EnsureActivePresident_EndedAssignment_ThrowsForbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;

        host.Db.PresidentAssignments.Add(new PresidentAssignment
        {
            UserId = student.Id,
            CommunityId = community.Id,
            AssignedById = admin.Id,
            StartDate = now.AddMonths(-6),
            EndDate = now.AddDays(-1),
            Status = AssignmentStatus.Passive
        });
        await host.Db.SaveChangesAsync();

        var service = host.Get<IPresidentAccessService>();
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.EnsureActivePresidentAsync(student.Id, community.Id));
    }

    [Fact]
    public async Task GetManagedCommunity_ActiveAssignment_ReturnsCommunity()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync("Robotik Topluluğu");
        await host.MakePresidentAsync(student.Id, community.Id);

        var service = host.Get<IPresidentAccessService>();
        var managed = await service.GetManagedCommunityAsync(student.Id);

        Assert.NotNull(managed);
        Assert.Equal(community.Id, managed.Id);
        Assert.Equal("Robotik Topluluğu", managed.Name);
    }
}
