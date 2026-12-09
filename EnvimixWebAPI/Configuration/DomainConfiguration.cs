using EnvimixWebAPI.Models;
using EnvimixWebAPI.Services;
using System.Threading.Channels;

namespace EnvimixWebAPI.Configuration;

public static class DomainConfiguration
{
    public static void AddDomainServices(this IServiceCollection services)
    {
        services.AddHostedService<InitiateZonesBackgroundService>();
        services.AddHostedService<SessionTimeoutBackgroundService>();
        services.AddHostedService<ValidationWebhookProcessor>();
        services.AddHostedService<WorldRecordWebhookProcessor>();
        services.AddHostedService<PendingGhostProcessor>();
        services.AddHostedService<PendingReplayProcessor>();
        services.AddHostedService<RestoreRecordsScheduler>();
        services.AddHostedService<IpRemovalBackfillService>();

        services.AddScoped<IEnvimaniaService, EnvimaniaService>();
        services.AddScoped<IGhostSubmissionService, GhostSubmissionService>();
        services.AddScoped<IReplaySubmissionService, ReplaySubmissionService>();
        services.AddScoped<ISessionReplaySubmissionService, SessionReplaySubmissionService>();
        services.AddScoped<ISessionRecordRestorationService, SessionRecordRestorationService>();
        services.AddScoped<IHistoricRecordService, HistoricRecordService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IMapService, MapService>();
        services.AddScoped<IModService, ModService>();
        services.AddScoped<IZoneService, ZoneService>();
        services.AddScoped<IRatingService, RatingService>();
        services.AddScoped<IStarService, StarService>();
        services.AddScoped<IInsiderService, InsiderService>();
        services.AddScoped<ITotdService, TotdService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<ITitleService, TitleService>();

        services.AddSingleton(_ => Channel.CreateUnbounded<ValidationWebhookDispatch>());
        services.AddSingleton(_ => Channel.CreateUnbounded<WorldRecordWebhookDispatch>());
        services.AddSingleton(_ => Channel.CreateBounded<PendingGhostSubmission>(new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true
        }));
        services.AddSingleton(_ => Channel.CreateBounded<PendingReplaySubmission>(new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true
        }));
    }
}
