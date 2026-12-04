using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Topluluk.Business.Abstractions;
using Topluluk.Business.Services;

namespace Topluluk.Business;

public static class MembershipModuleServiceCollectionExtensions
{
    /// <summary>
    /// Üyelik modülünü kaydeder. Abidin'in ICurrentUser / ICommunityAccessGuard / IAuditLogger kayıtları
    /// bu çağrıdan ÖNCE yapılırsa onlar kullanılır (TryAdd); yoksa GEÇİCİ uygulamalar devreye girer.
    /// ICurrentUser burada kaydedilmez: WebApi katmanı HttpContext'ten okur.
    /// </summary>
    public static IServiceCollection AddMembershipModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ICommunityAccessGuard, TemporaryCommunityAccessGuard>();
        services.TryAddScoped<IAuditLogger, TemporaryAuditLogger>();
        services.TryAddScoped<IApplicationLimitPolicy, NoApplicationLimitPolicy>();
        services.AddScoped<MembershipService>();
        services.AddScoped<ApplicationService>();
        return services;
    }
}
