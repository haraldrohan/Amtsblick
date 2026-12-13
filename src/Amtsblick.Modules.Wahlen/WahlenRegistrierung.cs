using Amtsblick.Core.Quellen;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Amtsblick.Modules.Wahlen;

/// <summary>Konfigurationsabschnitt "Amtsblick:Module:Wahlen".</summary>
public static class WahlenOptionen
{
    public const string Abschnitt = "Amtsblick:Module:Wahlen";
}

public static class WahlenRegistrierung
{
    public static IServiceCollection AddWahlenModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddSingleton(_ => Wahlergebnisse.Eingebettet);
        services.AddSingleton<WahlAuskunft>();
        services.AddSingleton<IQuellenAnbieter>(sp => sp.GetRequiredService<WahlAuskunft>());
        return services;
    }
}
