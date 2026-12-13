using Amtsblick.Core;
using Amtsblick.Core.Http;
using Amtsblick.Modules.Lawinen;
using Amtsblick.Modules.Wahlen;
using Amtsblick.Modules.Wasser;
using Amtsblick.Modules.Wetter;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Protocol;

namespace Amtsblick.Server;

public static class ServerRegistrierung
{
    public const string Kurzbeschreibung =
        "Amtliche österreichische Daten nach Ort: Wetter (GeoSphere Austria), Pegel (eHYD), Lawinenberichte (Tirol, Kärnten) und Wahlergebnisse (BMI). "
        + ToolAntwort.Pflichthinweis;

    /// <summary>
    /// Kern und alle Module, die in der Konfiguration nicht abgeschaltet sind
    /// (<c>Amtsblick:Module:&lt;Name&gt;:Aktiv</c>, Standard an). Ein abgeschaltetes Modul wird nicht
    /// registriert: seine Tools erscheinen nicht und es ruft nichts ab.
    /// </summary>
    public static IMcpServerBuilder AddAmtsblick(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddAmtsblickKern(konfiguration);
        var mcp = services
            .AddMcpServer(o =>
            {
                o.ServerInfo = new Implementation
                {
                    Name = "amtsblick",
                    Title = "Amtsblick",
                    Version = UserAgent.Version,
                    Description = Kurzbeschreibung,
                    WebsiteUrl = "https://github.com/haraldrohan/Amtsblick",
                };
                o.ServerInstructions =
                    ToolAntwort.Pflichthinweis
                    + " Amtliche österreichische Daten nach Ort: Wetter (GeoSphere Austria), Pegel (eHYD) und Lawinenberichte "
                    + "der Lawinenwarndienste Tirol und Kärnten (lawinen.report), dazu Ergebnisse der Nationalratswahlen (BMI). "
                    + "Orte sind Gemeinden; mehrdeutige Namen beantwortet der Server mit der Liste der Kandidaten. "
                    + "Jede Antwort endet in der Zusammenfassung mit dem Quellenvermerk des Datengebers samt Lizenz "
                    + "CC BY 4.0; die Lizenz verlangt, ihn bei Weitergabe der Daten wörtlich zu nennen. "
                    + "Die Daten ersetzen keine amtlichen Warnungen und Lawinenberichte; maßgeblich sind die "
                    + "Warndienste der GeoSphere Austria und der Länder.";
            })
            .WithTools<KernTools>();

        if (konfiguration.GetValue("Amtsblick:Module:Wetter:Aktiv", true))
        {
            services.AddWetterModul();
            mcp.WithTools<WetterTools>().WithTools<SchneeTools>().WithTools<LageTools>();
        }

        if (konfiguration.GetValue(WasserOptionen.Abschnitt + ":Aktiv", true))
        {
            services.AddWasserModul(konfiguration);
            mcp.WithTools<WasserTools>();
        }

        if (konfiguration.GetValue(LawinenOptionen.Abschnitt + ":Aktiv", true))
        {
            services.AddLawinenModul(konfiguration);
            mcp.WithTools<LawinenTools>();
        }

        if (konfiguration.GetValue(WahlenOptionen.Abschnitt + ":Aktiv", true))
        {
            services.AddWahlenModul(konfiguration);
            mcp.WithTools<WahlTools>();
        }

        return mcp;
    }

    /// <summary>Der Server für Streamable HTTP mit Schutzschicht, MCP-Endpunkt /mcp und /health.</summary>
    public static WebApplication ErzeugeHttpApp(string[] args, Action<WebApplicationBuilder>? anpassen = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });
        anpassen?.Invoke(builder);
        builder.Services.AddAmtsblick(builder.Configuration)
            .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless);
        builder.Services.AddAmtsblickHttpSchutz(builder.Configuration);

        var app = builder.Build();
        app.UseAmtsblickHttpSchutz();
        app.MapMcp("/mcp").RequireRateLimiting(HttpSchutz.Richtlinie);
        app.MapGet("/health", Gesundheit.Antwort);
        app.MapGet("/", Seiten.Start);
        app.MapGet("/datenschutz", Seiten.Datenschutz);
        app.MapGet("/favicon.ico", Seiten.Symbol);
        app.MapGet("/icon.png", Seiten.Symbol);
        return app;
    }
}
