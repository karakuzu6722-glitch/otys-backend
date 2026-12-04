using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Topluluk.Business.Common;
using Topluluk.DataAccess;

namespace Topluluk.Tests;

/// <summary>Uç seviyesinde yetki (401/403, NFR-03), HTTP eşlemesi ve BR-07 (DELETE ucu yok).</summary>
public sealed class ApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private HttpClient Client(int? userId = null, string roles = "")
    {
        var client = _factory.CreateClient();
        if (userId is not null) client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId.ToString());
        if (roles != "") client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, roles);
        return client;
    }

    private HttpClient Student(int id) => Client(id, "student");
    private HttpClient President(int id) => Client(id, "student,president");

    private static async Task<string?> MessageOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString();

    private static async Task<int> ApplyAsync(HttpClient client, int communityId)
    {
        var response = await client.PostAsync($"/api/communities/{communityId}/applications", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Apply_Unauthenticated_401()
    {
        var response = await Client().PostAsync($"/api/communities/{Ids.CommunityA}/applications", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Apply_WithoutStudentRole_403()
    {
        var response = await Client(Ids.Admin, "admin").PostAsync($"/api/communities/{Ids.CommunityA}/applications", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Apply_Student_201WithMessage_ThenDuplicate409()
    {
        var response = await Student(Ids.StudentEce).PostAsync($"/api/communities/{Ids.CommunityA}/applications", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(Messages.ApplicationReceived, await MessageOf(response));

        var duplicate = await Student(Ids.StudentEce).PostAsync($"/api/communities/{Ids.CommunityA}/applications", null);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(Messages.DuplicateApplication, await MessageOf(duplicate));
    }

    [Fact]
    public async Task Mine_Empty_ReturnsItemsAndMessage()
    {
        var body = await Student(Ids.StudentEce).GetFromJsonAsync<JsonElement>("/api/applications/mine");

        Assert.Equal(0, body.GetProperty("items").GetArrayLength());
        Assert.Equal(Messages.NoApplicationsYet, body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ApplicationById_OtherStudent_403()
    {
        var id = await ApplyAsync(Student(Ids.StudentEce), Ids.CommunityA);

        var response = await Student(Ids.StudentMehmet).GetAsync($"/api/applications/{id}");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Approve_OtherCommunitysPresident_403_AndStudent_403()
    {
        var id = await ApplyAsync(Student(Ids.StudentEce), Ids.CommunityA);

        var byOtherPresident = await President(Ids.PresidentB).PostAsync($"/api/president/applications/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, byOtherPresident.StatusCode);
        Assert.Equal(Messages.Forbidden, await MessageOf(byOtherPresident));

        var byStudent = await Student(Ids.StudentMehmet).PostAsync($"/api/president/applications/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, byStudent.StatusCode);
    }

    [Fact]
    public async Task Reject_EmptyBody_400WithTurkishMessage_ThenWithReason200()
    {
        var id = await ApplyAsync(Student(Ids.StudentEce), Ids.CommunityA);

        var empty = await President(Ids.PresidentA).PostAsync($"/api/president/applications/{id}/reject", null);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(Messages.RejectionReasonRequired, await MessageOf(empty));

        var ok = await President(Ids.PresidentA).PostAsJsonAsync($"/api/president/applications/{id}/reject", new { reason = "Kontenjan dolu" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task Approve_ThenMembersListShowsStudent()
    {
        var id = await ApplyAsync(Student(Ids.StudentEce), Ids.CommunityA);
        (await President(Ids.PresidentA).PostAsync($"/api/president/applications/{id}/approve", null)).EnsureSuccessStatusCode();

        var body = await President(Ids.PresidentA).GetFromJsonAsync<JsonElement>($"/api/president/communities/{Ids.CommunityA}/members");

        Assert.Contains(body.GetProperty("items").EnumerateArray(), m => m.GetProperty("fullName").GetString() == "Ece Yılmaz");
    }

    [Fact]
    public async Task Members_Student_403_OtherPresident_403()
    {
        var url = $"/api/president/communities/{Ids.CommunityA}/members";
        Assert.Equal(HttpStatusCode.Forbidden, (await Student(Ids.StudentEce).GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await President(Ids.PresidentB).GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Pending_OtherPresident_403()
    {
        var response = await President(Ids.PresidentB).GetAsync($"/api/president/communities/{Ids.CommunityA}/applications/pending");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public void NoDeleteEndpointExists()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;
        var methods = endpoints.SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? []);

        Assert.NotEmpty(methods);
        Assert.DoesNotContain("DELETE", methods); // BR-07
    }
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly TestDb _db = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureLogging(l => l.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_db.Connection));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedTime(TestDb.Now));
            services.AddAuthentication(o =>
                {
                    o.DefaultScheme = TestAuthHandler.Scheme;
                    o.DefaultChallengeScheme = TestAuthHandler.Scheme;
                    o.DefaultForbidScheme = TestAuthHandler.Scheme;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _db.Dispose();
    }
}

/// <summary>Başlıktan kullanıcı ve rol okuyan test kimlik doğrulaması (Türkçe rol adları başlığa yazılamadığı için anahtar kullanılır).</summary>
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme = "Test", UserHeader = "X-Test-User", RolesHeader = "X-Test-Roles";

    private static readonly Dictionary<string, string> RoleMap = new()
    {
        ["student"] = Roles.Student, ["president"] = Roles.President, ["admin"] = Roles.SuperAdmin,
    };

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserHeader, out var userId))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId.ToString()) };
        var roles = Request.Headers[RolesHeader].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries);
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, RoleMap[r])));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme)));
    }
}
