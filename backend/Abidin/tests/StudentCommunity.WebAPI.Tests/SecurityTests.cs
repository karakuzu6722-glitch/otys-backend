using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class SecurityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task HttpRequest_RedirectsToHttps()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/api/auth/kvkk");

        Assert.True(
            response.StatusCode is HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect,
            $"Beklenen durum 307/308, gelen: {(int)response.StatusCode}");
        Assert.NotNull(response.Headers.Location);
        Assert.StartsWith("https://", response.Headers.Location.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
