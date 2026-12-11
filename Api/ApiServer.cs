using System.Text.Json.Serialization;
using MarginCalculator.Analysis;
using MarginCalculator.Application;
using MarginCalculator.Data;
using MarginCalculator.Domain;
using MarginCalculator.Errors;
using MarginCalculator.Logging;
using MarginCalculator.Margins;
using MarginCalculator.Persistence;

namespace MarginCalculator.Api;

public record ApiError(int Status, string Error, IReadOnlyList<string>? Details);

public static class ApiServer
{
    public static int Run(
        int port, IAppLogger logger, ConfigStore configStore, ResultStore resultStore, AnalysisService service)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://localhost:{port}");
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.WriteIndented = true;
            options.SerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
        });

        builder.Services.AddSingleton(logger);
        builder.Services.AddSingleton(configStore);
        builder.Services.AddSingleton(resultStore);
        builder.Services.AddSingleton(service);

        var app = builder.Build();
        app.Use(async (context, next) => await HandleErrors(context, next, logger));
        MapEndpoints(app);

        logger.Info($"Start API na porcie {port}");
        Console.WriteLine($"API działa: http://localhost:{port}/api   (Ctrl+C kończy)");
        app.Run();
        return 0;
    }

    private static void MapEndpoints(WebApplication app)
    {
        app.MapGet("/", () => Results.Redirect("/api"));

        app.MapGet("/api", () => Results.Ok(new
        {
            name = "MarginCalculator API",
            endpoints = new[]
            {
                "GET  /api/options                 – dostępne wartości parametrów",
                "GET  /api/config                  – aktualna konfiguracja eksperymentu",
                "PUT  /api/config                  – zmiana i zapis konfiguracji (JSON w body)",
                "POST /api/analysis                – uruchom analizę (body opcjonalne; bez body = zapisana konfiguracja)",
                "GET  /api/analysis/latest         – ostatni zapisany wynik",
                "GET  /api/convert?home=&draw=&away= – kalkulator dla jednego meczu",
                "GET  /api/bookmakers              – bukmacherzy w danych z aktualnej konfiguracji",
            }
        }));

        app.MapGet("/api/options", () => Results.Ok(new
        {
            sources = new[] { "web", "local" },
            bookmakers = FootballDataParser.KnownBookmakers,
            methods = RemoverFactory.All().Select(r => new { r.Name, r.Description }),
            groupings = MarginAnalyzer.GroupingNames,
            analyses = ExperimentConfig.KnownAnalyses,
            leagueExamples = new[] { "E0", "E1", "SP1", "D1", "I1", "F1", "N1", "P1" },
            seasons = new { first = SeasonFormat.FirstAvailable, last = SeasonFormat.Current() },
        }));

        app.MapGet("/api/config", (ConfigStore store) => Results.Ok(store.Load()));

        app.MapPut("/api/config", (ExperimentConfig config, ConfigStore store) =>
        {
            store.Save(config);
            return Results.Ok(config);
        });

        app.MapPost("/api/analysis", (ExperimentConfig? config, ConfigStore store, ResultStore results, AnalysisService analysis) =>
        {
            var result = analysis.Run(config ?? store.Load());
            results.SaveRun(result);
            return Results.Ok(result);
        });

        app.MapGet("/api/analysis/latest", (ResultStore results) =>
        {
            string? json = results.ReadLatestJson();
            return json is null
                ? Results.NotFound(new ApiError(404, "Brak zapisanych wyników – uruchom najpierw POST /api/analysis", null))
                : Results.Text(json, "application/json");
        });

        app.MapGet("/api/convert", (double home, double draw, double away, AnalysisService analysis) =>
            Results.Ok(analysis.ConvertOdds(new Odds(home, draw, away))));

        app.MapGet("/api/bookmakers", (ConfigStore store, AnalysisService analysis) =>
            Results.Ok(analysis.BookmakerCoverage(store.Load())));
    }

    private static async Task HandleErrors(HttpContext context, RequestDelegate next, IAppLogger logger)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            if (context.Response.HasStarted) throw;

            int status = ex switch
            {
                InvalidConfigException => StatusCodes.Status400BadRequest,
                InvalidOddsException => StatusCodes.Status400BadRequest,
                BadHttpRequestException badRequest => badRequest.StatusCode,
                NoDataException => StatusCodes.Status404NotFound,
                DataImportException => StatusCodes.Status422UnprocessableEntity,
                _ => StatusCodes.Status500InternalServerError
            };

            string message = ex is MarginCalculatorException or BadHttpRequestException
                ? ex.Message
                : "Wewnętrzny błąd serwera – szczegóły w logs/app.log";

            if (status >= 500)
                logger.Error($"{context.Request.Method} {context.Request.Path}: {ex.Message}", ex);
            else
                logger.Warning($"{context.Request.Method} {context.Request.Path} -> {status}: {ex.Message}");

            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(
                new ApiError(status, message, (ex as InvalidConfigException)?.Errors));
        }
    }
}
