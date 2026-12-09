using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;

namespace StudentCommunity.Business.Tests;

public class AcademicTermResolverTests
{
    [Fact]
    public async Task Resolve_DateCoveredByTerm_ReturnsCoveringTermWithoutFallback()
    {
        await using var host = await TestHost.CreateAsync();
        var resolver = host.Get<IAcademicTermResolver>();

        var (termId, isFallback) = await resolver.ResolveAsync(host.Clock.GetUtcNow().UtcDateTime);

        Assert.Equal(host.DefaultTermId, termId);
        Assert.False(isFallback);
    }

    [Fact]
    public async Task Resolve_DateNotCoveredByAnyTerm_ReturnsLatestTermWithFallback()
    {
        await using var host = await TestHost.CreateAsync();
        var resolver = host.Get<IAcademicTermResolver>();

        var outsideDate = new DateTime(2028, 5, 10, 12, 0, 0, DateTimeKind.Utc);
        var (termId, isFallback) = await resolver.ResolveAsync(outsideDate);

        Assert.Equal(host.DefaultTermId, termId);
        Assert.True(isFallback);
    }

    [Fact]
    public async Task Resolve_NoTermsInDatabase_ThrowsInvalidOperationException()
    {
        await using var host = await TestHost.CreateAsync();
        await host.Db.Database.ExecuteSqlRawAsync("DELETE FROM AcademicTerms");

        var resolver = host.Get<IAcademicTermResolver>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            resolver.ResolveAsync(host.Clock.GetUtcNow().UtcDateTime));
    }
}
