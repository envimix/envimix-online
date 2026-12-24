using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using System.Net;
using EnvimixWebsite.Services;
using ManiaAPI.ManiaPlanetAPI.Extensions.Hosting;
using Octokit;
using Reuniverse.Razor;

namespace EnvimixWebsite.Configuration;

public static class WebConfiguration
{
    public static void AddWebServices(this IServiceCollection services, IConfiguration config)
    {
        services.AddRazorComponents()
            .AddInteractiveServerComponents()
            .AddInteractiveWebAssemblyComponents();

        services.AddReuDialogs();

        services.AddAuthorizationBuilder()
            .AddDefaultPolicy(Policies.UserPolicy, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireRole(Roles.User);
            })
            .AddPolicy(Policies.AdminPolicy, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireRole(Roles.Admin);
            });

        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
        });

        services.AddManiaPlanetIngameAPI();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IGitHubClient>(_ => new GitHubClient(new ProductHeaderValue("envimix-gbx-tools")));

        services.AddHttpContextAccessor();
        services.AddHttpClient<IIdentityService, IdentityService>();
        services.AddHttpClient<IEnvimixService, EnvimixService>();
        services.AddHttpClient<ITitleDownloadService, TitleDownloadService>();

        // Figures out HTTPS behind proxies
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            foreach (var knownProxy in config.GetSection("KnownProxies").Get<string[]>() ?? [])
            {
                if (IPAddress.TryParse(knownProxy, out var ipAddress))
                {
                    options.KnownProxies.Add(ipAddress);
                    continue;
                }

                foreach (var hostIpAddress in Dns.GetHostAddresses(knownProxy))
                {
                    options.KnownProxies.Add(hostIpAddress);
                }
            }
        });
    }
}
