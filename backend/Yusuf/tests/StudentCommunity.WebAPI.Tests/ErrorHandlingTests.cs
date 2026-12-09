using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentCommunity.Business.Dtos.Auth;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class ErrorHandlingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task UnhandledException_Returns500_GenericMessage_NoStackTrace()
    {
        using var customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAuthService>();
                services.AddScoped<IAuthService, ThrowingAuthService>();
            });
        });

        using var client = customFactory.CreateClient();
        var response = await client.GetAsync("/api/auth/kvkk");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.Equal(500, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(ErrorCodes.InternalError, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(ErrorMessages.InternalError, doc.RootElement.GetProperty("message").GetString());

        Assert.DoesNotContain("Exception", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("at ", body, StringComparison.Ordinal);
        Assert.DoesNotContain("System.", body, StringComparison.Ordinal);
        Assert.DoesNotContain(".cs", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gizli-ic-hata", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MalformedJson_Returns400_TurkishMessage()
    {
        using var client = factory.CreateClient();
        using var content = new StringContent("{ \"identifier\": ", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(ErrorCodes.ValidationFailed, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(ErrorMessages.ValidationFailed, doc.RootElement.GetProperty("message").GetString());

        // NFR-08: JSON ayrıştırıcısının teknik (İngilizce) ayrıntısı yanıta sızmamalı.
        var body = doc.RootElement.GetRawText();
        Assert.DoesNotContain("LineNumber", body);
        Assert.DoesNotContain("BytePosition", body);
        Assert.DoesNotContain("Path:", body);
    }

    [Fact]
    public async Task ValidationError_ReturnsFieldErrors_CamelCase()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            identifier = "",
            password = ""
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(ErrorCodes.ValidationFailed, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(ErrorMessages.ValidationFailed, doc.RootElement.GetProperty("message").GetString());

        var errors = doc.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("identifier", out var idErrors));
        Assert.True(idErrors.GetArrayLength() > 0);
        Assert.True(errors.TryGetProperty("password", out var pwdErrors));
        Assert.True(pwdErrors.GetArrayLength() > 0);
    }

    private sealed class ThrowingAuthService : IAuthService
    {
        public KvkkInfoDto GetKvkkInfo() => throw new InvalidOperationException("gizli-ic-hata");
        public Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
            throw new InvalidOperationException("gizli-ic-hata");
        public Task<MeDto> GetMeAsync(int userId, CancellationToken ct = default) =>
            throw new InvalidOperationException("gizli-ic-hata");
    }
}
