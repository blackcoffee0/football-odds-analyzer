using System.Globalization;
using System.Text;
using MarginCalculator.Api;
using MarginCalculator.Application;
using MarginCalculator.Data;
using MarginCalculator.Domain;
using MarginCalculator.Errors;
using MarginCalculator.Logging;
using MarginCalculator.Margins;
using MarginCalculator.Persistence;
using MarginCalculator.Reporting;

namespace MarginCalculator.Cli;

public static class App
{
    private const string ConfigFile = "config.json";
    private const string LogFile = "logs/app.log";
    private const string ResultsDir = "results";

    private static readonly HttpClient Http = CreateHttpClient();

    public static int Run(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch (Exception) { }

        var options = CliOptions.Parse(args);
        bool serverMode = options.Command == "serve";

        IAppLogger logger = new FileLogger(LogFile, serverMode ? Severity.Warning : Severity.Info);
        var configStore = new ConfigStore(ConfigFile, logger);
        var resultStore = new ResultStore(ResultsDir);
        var service = new AnalysisService(Http, logger);

        logger.Info($"Uruchomienie: {(args.Length == 0 ? "help" : string.Join(' ', args))}");

        try
        {
            if (options.Has("help")) return PrintHelp();

            return options.Command switch
            {
                "help" => PrintHelp(),
                "convert" => RunConvert(options, service),
                "bookmakers" => RunBookmakers(options, configStore, service),
                "config" => RunConfig(options, configStore),
                "margins" or "calibration" or "roi" or "report" => RunAnalysis(options, configStore, resultStore, service),
                "serve" => ApiServer.Run(options.GetInt("port", 5000), logger, configStore, resultStore, service),
                _ => UnknownCommand(options.Command)
            };
        }
        catch (MarginCalculatorException ex)
        {
            logger.Error(ex.Message, ex);
            return 1;
        }
        catch (Exception ex)
        {
            logger.Error($"Nieoczekiwany błąd: {ex.Message}", ex);
            return 2;
        }
    }

    private static int RunConvert(CliOptions options, AnalysisService service)
    {
        if (options.Positional.Count != 3)
            throw new InvalidConfigException("podaj trzy kursy: convert <kurs 1> <kurs X> <kurs 2>, np. convert 1.90 3.60 4.20");

        var odds = new Odds(
            ParseOdd(options.Positional[0]),
            ParseOdd(options.Positional[1]),
            ParseOdd(options.Positional[2]));

        var result = service.ConvertOdds(odds);
        new ConsoleReport().PrintConversion(result);

        if (options.Has("output"))
        {
            string path = options.Get("output", "convert.json");
            JsonFiles.Save(path, result);
            Console.Error.WriteLine($"Wynik w formacie JSON: {Path.GetFullPath(path)}");
        }
        return 0;
    }

    private static int RunBookmakers(CliOptions options, ConfigStore configStore, AnalysisService service)
    {
        var coverage = service.BookmakerCoverage(BuildConfig(options, configStore));
        new ConsoleReport().PrintCoverage(coverage);
        return 0;
    }

    private static int RunConfig(CliOptions options, ConfigStore configStore)
    {
        var config = BuildConfig(options, configStore);
        config.Validate();

        if (options.Has("save"))
        {
            configStore.Save(config);
            Console.WriteLine($"Zapisano do {Path.GetFullPath(configStore.FilePath)}");
        }
        else
        {
            Console.WriteLine($"Plik: {Path.GetFullPath(configStore.FilePath)} " +
                              $"({(File.Exists(configStore.FilePath) ? "istnieje" : "jeszcze nie ma – wartości domyślne")})");
        }

        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(config, JsonFiles.Options));
        return 0;
    }

    private static int RunAnalysis(CliOptions options, ConfigStore configStore, ResultStore resultStore, AnalysisService service)
    {
        string[] analyses = options.Command == "report"
            ? ExperimentConfig.KnownAnalyses.ToArray()
            : new[] { options.Command };

        var config = BuildConfig(options, configStore) with { Analyses = analyses };
        var result = service.Run(config);

        var writers = new List<IReportWriter> { new ConsoleReport() };
        if (options.Has("output"))
            writers.Add(new JsonReport(options.Get("output", "wyniki.json")));

        foreach (var writer in writers)
            writer.Write(result);

        string saved = resultStore.SaveRun(result);
        Console.Error.WriteLine($"Historia wyników: {Path.GetFullPath(saved)}");
        return 0;
    }

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Nieznana komenda: {command}");
        PrintHelp();
        return 1;
    }

    private static ExperimentConfig BuildConfig(CliOptions options, ConfigStore store)
    {
        var config = store.Load();

        if (options.Has("path"))
        {
            config = config with
            {
                Source = "local",
                DataPath = options.Get("path", ""),
                Leagues = options.Has("leagues") ? options.GetList("leagues") : Array.Empty<string>(),
                Seasons = options.Has("seasons") ? options.GetSeasons("seasons") : Array.Empty<int>(),
            };
        }
        else
        {
            config = config with
            {
                Source = options.Get("source", config.Source),
                Leagues = options.Has("leagues") ? options.GetList("leagues") : config.Leagues,
                Seasons = options.Has("seasons") ? options.GetSeasons("seasons") : config.Seasons,
            };
        }

        return config with
        {
            CacheDir = options.Get("cache", config.CacheDir),
            Bookmaker = options.Get("bookmaker", config.Bookmaker),
            Method = options.Get("method", config.Method),
            Bins = options.GetInt("bins", config.Bins),
            GroupBy = options.Get("group", config.GroupBy),
        };
    }

    private static double ParseOdd(string text)
    {
        if (double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            return value;
        throw new InvalidConfigException($"'{text}' nie jest poprawnym kursem");
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MarginCalculator/2.0");
        return client;
    }

    private static int PrintHelp()
    {
        Console.WriteLine("""
            Kalkulator marży bukmachera – dane z football-data.co.uk

            Użycie:
              dotnet run -- <komenda> [opcje]

            Komendy:
              convert <1> <X> <2>   prawdziwe prawdopodobieństwa dla jednego meczu (wszystkie metody)
              bookmakers            którzy bukmacherzy są w danych i dla ilu meczów
              margins               średnia marża w grupach (liga / sezon)
              calibration           kalibracja + Brier score metod usuwania marży
              roi                   ROI wg przedziałów kursów (efekt faworyt–outsider)
              report                margins + calibration + roi naraz
              config [--save]       pokaż konfigurację; z --save zapisz ją do config.json
              serve [--port 5000]   uruchom REST API
              help                  ta pomoc

            Opcje danych (nadpisują config.json):
              --leagues E0,SP1      kody lig (domyślnie E0 = Premier League)
              --seasons 2019-2025   lata startu sezonów: 2023 albo 2021,2023 albo 2019-2025
                                    (domyślnie 3 ostatnie zakończone sezony)
              --path <folder|plik>  użyj lokalnych CSV zamiast pobierania
              --cache <folder>      gdzie zapisywać pobrane pliki (domyślnie ./cache)

            Opcje analizy:
              --bookmaker <nazwa>   domyślnie Pinnacle; inne: Bet365, Average, PinnacleClosing, ...
              --method <nazwa>      shin (domyślnie), multiplicative, additive
              --bins <n>            liczba przedziałów kalibracji (domyślnie 10)
              --group <rodzaj>      league, season, league-season (domyślnie)
              --output <plik.json>  dodatkowo zapisz wynik jako JSON

            Pliki tworzone przez program:
              config.json           zapisana konfiguracja eksperymentu
              cache/                pobrane CSV
              results/              historia wyników (JSON), results/latest.json = ostatni
              logs/app.log          log działania i błędów

            Przykłady:
              dotnet run -- convert 1.90 3.60 4.20
              dotnet run -- report --leagues E0,SP1,D1 --seasons 2019-2025 --output wyniki.json
              dotnet run -- calibration --bookmaker PinnacleClosing --method multiplicative --bins 20
              dotnet run -- config --leagues E0,SP1 --method additive --save
              dotnet run -- serve --port 5000
            """);
        Console.WriteLine($"Znani bukmacherzy: {string.Join(", ", FootballDataParser.KnownBookmakers)}");
        Console.WriteLine($"Metody: {string.Join(", ", RemoverFactory.Names)}");
        return 0;
    }
}
