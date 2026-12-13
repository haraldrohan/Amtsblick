using Amtsblick.Core.Http;
using Amtsblick.Core.Quellen;
using Amtsblick.Modules.Lawinen.Caaml;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Amtsblick.Modules.Lawinen;

/// <summary>Konfigurationsabschnitt "Amtsblick:Module:Lawinen".</summary>
public sealed class LawinenOptionen
{
    public const string Abschnitt = "Amtsblick:Module:Lawinen";

    /// <summary>Aus: das Modul ruft keine Lawinenberichte mehr ab; wirkt bei Änderung der appsettings.json sofort.</summary>
    public bool Aktiv { get; set; } = true;
}

public static class LawinenRegistrierung
{
    public static IServiceCollection AddLawinenModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.Configure<LawinenOptionen>(konfiguration.GetSection(LawinenOptionen.Abschnitt));
        services.AddAmtsblickHttpClient(LawinenClient.Quelle, TimeSpan.FromSeconds(30), wiederholungen: 1);
        services.AddSingleton<LawinenClient>();
        services.AddSingleton(_ => Lawinenregionen.Eingebettet);
        services.AddSingleton(sp =>
        {
            var optionen = sp.GetRequiredService<IOptionsMonitor<LawinenOptionen>>();
            return new LawinenDienst(
                sp.GetRequiredService<LawinenClient>(),
                sp.GetRequiredService<TimeProvider>(),
                () => optionen.CurrentValue.Aktiv,
                sp.GetService<ILogger<LawinenDienst>>());
        });
        services.AddSingleton<LawinenAuskunft>();
        services.AddSingleton<IQuellenAnbieter>(sp => sp.GetRequiredService<LawinenAuskunft>());
        return services;
    }
}
