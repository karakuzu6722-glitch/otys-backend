using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using StudentCommunity.Business;
using StudentCommunity.Business.Options;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;

namespace StudentCommunity.Business.Tests.Infrastructure;

public sealed class TestHost : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _rootProvider;
    private readonly IServiceScope _scope;

    public FakeTimeProvider Clock { get; }
    public IServiceProvider Services => _scope.ServiceProvider;
    public AppDbContext Db => Get<AppDbContext>();
    public UserManager<AppUser> Users => Get<UserManager<AppUser>>();
    public RoleManager<IdentityRole<int>> Roles => Get<RoleManager<IdentityRole<int>>>();
    public int DefaultDepartmentId { get; private set; }
    public int DefaultTermId { get; private set; }

    private TestHost(SqliteConnection connection, ServiceProvider rootProvider, IServiceScope scope, FakeTimeProvider clock)
    {
        _connection = connection;
        _rootProvider = rootProvider;
        _scope = scope;
        Clock = clock;
    }

    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    public static async Task<TestHost> CreateAsync(
        Action<FeatureOptions>? features = null,
        Action<IServiceCollection>? configureServices = null)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));

        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kvkk:Version"] = "1.0",
                ["Kvkk:Text"] = "Test KVKK aydınlatma metni.",
                ["Features:EventApprovalEnabled"] = "false",
                ["Features:ApplicationLimitEnabled"] = "false",
                ["Features:ApplicationLimitInitialValue"] = "3"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<TimeProvider>(clock);
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<AppUser>(IdentityConfiguration.Apply)
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddBusiness(config);

        if (features is not null)
        {
            services.Configure(features);
        }

        configureServices?.Invoke(services);

        var rootProvider = services.BuildServiceProvider();
        var scope = rootProvider.CreateScope();
        var host = new TestHost(connection, rootProvider, scope, clock);

        await host.Db.Database.EnsureCreatedAsync();

        foreach (var roleName in AppRoles.All)
        {
            if (!await host.Roles.RoleExistsAsync(roleName))
            {
                await host.Roles.CreateAsync(new IdentityRole<int>(roleName));
            }
        }

        var faculty = new Faculty { Name = "Mühendislik Fakültesi" };
        var department = new Department { Name = "Bilgisayar Mühendisliği", Faculty = faculty };
        host.Db.Faculties.Add(faculty);
        host.Db.Departments.Add(department);

        var prevTerm = new AcademicTerm
        {
            Name = "2025-2026 Bahar",
            StartDate = new DateOnly(2026, 2, 1),
            EndDate = new DateOnly(2026, 6, 30)
        };
        var currentTerm = new AcademicTerm
        {
            Name = "2026-2027 Güz",
            StartDate = new DateOnly(2026, 9, 14),
            EndDate = new DateOnly(2027, 1, 31)
        };
        host.Db.AcademicTerms.AddRange(prevTerm, currentTerm);

        var featureOpts = host.Get<IOptions<FeatureOptions>>().Value;
        if (featureOpts.ApplicationLimitEnabled)
        {
            host.Db.SystemSettings.Add(new SystemSetting
            {
                Key = SystemSettingKeys.ApplicationLimit,
                Value = featureOpts.ApplicationLimitInitialValue.ToString(CultureInfo.InvariantCulture),
                UpdatedAt = clock.GetUtcNow().UtcDateTime
            });
        }

        await host.Db.SaveChangesAsync();

        host.DefaultDepartmentId = department.Id;
        host.DefaultTermId = currentTerm.Id;

        return host;
    }

    public async ValueTask DisposeAsync()
    {
        _scope.Dispose();
        await _rootProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
