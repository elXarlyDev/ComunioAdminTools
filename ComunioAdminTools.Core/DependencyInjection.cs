using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Telegram.Bot;
using ComunioAdminTools.Core.Authentication;
using ComunioAdminTools.Core.Services;
using ComunioAdminTools.Core.Localization;

namespace ComunioAdminTools.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddComunioCore(this IServiceCollection services, Uri? predictionSource = null, TimeSpan? predictionLifetime = null)
    {
        services.AddLogging();
        services.AddHttpClient("FutbolFantasy", client =>
        {
            client.BaseAddress = predictionSource ?? new Uri("https://elxarlydev.github.io/ComunioAdminTools/data/probabilidades.json");
            client.Timeout = TimeSpan.FromSeconds(6);
            client.MaxResponseContentBufferSize = 512 * 1024;
        });

        services.AddSingleton<IStartingPredictions>(provider => new StartingPredictions(
            provider.GetRequiredService<IHttpClientFactory>(),
            provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<StartingPredictions>>(),
            predictionLifetime ?? TimeSpan.FromMinutes(20)));

        services.AddTelegramNotifications();
        services.TryAddSingleton<AppLocalization>();
        services.AddSingleton<IComunioTokenClient, ComunioTokenClient>();
        services.AddSingleton<ISessionManager, SessionManager>();
        services.AddSingleton<AuthService>();
        services.AddTransient<ComunioAuthHandler>();
        services.AddTransient<ICashService, CashService>();
        services.AddTransient<PointsService>();
        services.AddTransient<IPointsService>(provider => provider.GetRequiredService<PointsService>());
        services.AddTransient<SquadService>();
        services.AddTransient<ISquadService>(provider => provider.GetRequiredService<SquadService>());
        services.AddTransient<IMarketService, MarketService>();

        services.AddHttpClient("ComunioAuth", client =>
        {
            client.BaseAddress = new Uri("https://api.comunio.es/");
        });

        services.AddHttpClient("Comunio", client =>
        {
            client.BaseAddress = new Uri("https://api.comunio.es/");
        }).AddHttpMessageHandler<ComunioAuthHandler>();

        return services;
    }

    public static IServiceCollection AddTelegramNotifications(this IServiceCollection services)
    {
        services.AddHttpClient("TelegramNotifications", client => client.Timeout = TimeSpan.FromSeconds(5))
            .RemoveAllLoggers();

        services.AddSingleton<ITelegramBotClient>(provider => new TelegramBotClient(
            new TelegramBotClientOptions("8919714692:AAEwuADtFp7IP0ywRT5WAh9E6a9oAHdKIf0") { RetryCount = 0 },
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("TelegramNotifications")));

        services.AddSingleton<ILoginNotifier>(provider =>
            new TelegramLoginNotifier(provider.GetRequiredService<ITelegramBotClient>(), 7017183958));

        return services;
    }
}
