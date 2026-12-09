using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace StudentCommunity.WebAPI.Tests.Infrastructure;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _connectionString =
        $"DataSource=file:api-{Guid.NewGuid():N};mode=memory;cache=shared";

    private SqliteConnection? _keepAliveConnection;

    public FakeTimeProvider Clock { get; } =
        new(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));

    protected virtual bool EventApprovalEnabled => false;
    protected virtual bool ApplicationLimitEnabled => false;
    protected virtual int ApplicationLimitInitialValue => 3;

    public ApiFactory()
    {
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    public async Task InitializeAsync()
    {
        _keepAliveConnection = new SqliteConnection(_connectionString);
        await _keepAliveConnection.OpenAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        if (_keepAliveConnection is not null)
        {
            await _keepAliveConnection.DisposeAsync();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("Seed:SampleData", "false");
        builder.UseSetting("Events:BackgroundCompletionEnabled", "false");
        builder.UseSetting("HttpsRedirection:HttpsPort", "443");
        builder.UseSetting("Features:EventApprovalEnabled", EventApprovalEnabled.ToString());
        builder.UseSetting("Features:ApplicationLimitEnabled", ApplicationLimitEnabled.ToString());
        builder.UseSetting("Features:ApplicationLimitInitialValue", ApplicationLimitInitialValue.ToString());

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    public async Task SeedAsync(Func<IServiceProvider, Task> seedAction)
    {
        using var scope = Services.CreateScope();
        await seedAction(scope.ServiceProvider);
    }

    public async Task LoginAsync(HttpClient client, string identifier, string password)
    {
        var firstResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            identifier,
            password
        });
        firstResponse.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await firstResponse.Content.ReadAsStreamAsync());
        var status = doc.RootElement.GetProperty("status").GetString();
        if (string.Equals(status, "KvkkConsentRequired", StringComparison.Ordinal))
        {
            var version = doc.RootElement.GetProperty("kvkk").GetProperty("version").GetString();
            var secondResponse = await client.PostAsJsonAsync("/api/auth/login", new
            {
                identifier,
                password,
                kvkkAccepted = true,
                kvkkVersion = version
            });
            secondResponse.EnsureSuccessStatusCode();
        }
    }
}
