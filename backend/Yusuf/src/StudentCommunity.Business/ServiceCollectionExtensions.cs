using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.Business.Options;

namespace StudentCommunity.Business;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBusiness(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<FeatureOptions>(configuration.GetSection(FeatureOptions.SectionName));
        services.Configure<KvkkOptions>(configuration.GetSection(KvkkOptions.SectionName));
        services.Configure<EventOptions>(configuration.GetSection(EventOptions.SectionName));

        var assembly = typeof(ServiceCollectionExtensions).Assembly;
        foreach (var impl in assembly.GetTypes())
        {
            if (!impl.IsClass || impl.IsAbstract || impl.IsNested || impl.Namespace != "StudentCommunity.Business.Services")
            {
                continue;
            }

            foreach (var iface in impl.GetInterfaces())
            {
                if (iface.Assembly == assembly)
                {
                    services.AddScoped(iface, impl);
                }
            }
        }

        return services;
    }
}
