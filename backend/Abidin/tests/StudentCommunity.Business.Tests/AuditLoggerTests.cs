using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class AuditLoggerTests
{
    [Fact]
    public async Task Add_PersistsAllAuditFieldsWithTimeProviderTimestamp()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var logger = host.Get<IAuditLogger>();

        var expectedTime = host.Clock.GetUtcNow().UtcDateTime;
        logger.Add(
            actorUserId: admin.Id,
            type: AuditActionType.CommunityCreated,
            targetEntity: "Community",
            targetId: 42,
            reason: "Yeni kuruluş",
            details: "Yazılım Topluluğu",
            result: "Basarili");

        await host.Db.SaveChangesAsync();

        var saved = await host.Db.AuditLogs.AsNoTracking().SingleAsync();
        Assert.Equal(admin.Id, saved.ActorUserId);
        Assert.Equal(AuditActionType.CommunityCreated, saved.ActionType);
        Assert.Equal("Community", saved.TargetEntity);
        Assert.Equal(42, saved.TargetId);
        Assert.Equal(expectedTime, saved.Timestamp);
        Assert.Equal("Basarili", saved.Result);
        Assert.Equal("Yeni kuruluş", saved.Reason);
        Assert.Equal("Yazılım Topluluğu", saved.Details);
    }
}
