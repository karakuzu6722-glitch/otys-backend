using System.Net;
using System.Text.Json;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class StartupTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Startup_AnonymousRequestToProtectedEndpoint_Returns401Json()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal(401, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(ErrorCodes.Unauthorized, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(ErrorMessages.Unauthorized, doc.RootElement.GetProperty("message").GetString());
    }
}
