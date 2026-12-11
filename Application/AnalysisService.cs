using MarginCalculator.Analysis;
using MarginCalculator.Data;
using MarginCalculator.Domain;
using MarginCalculator.Errors;
using MarginCalculator.Logging;
using MarginCalculator.Margins;

namespace MarginCalculator.Application;

public class AnalysisService
{
    private const double UniformBrier = 2.0 / 3.0;

    private readonly HttpClient http;
    private readonly IAppLogger logger;

    public AnalysisService(HttpClient http, IAppLogger logger)
    {
        this.http = http;
        this.logger = logger;
    }

    public AnalysisResult Run(ExperimentConfig config)
    {
        config.Validate();
        string bookmaker = FootballDataParser.CanonicalBookmaker(config.Bookmaker);

        var matches = LoadMatches(config);
        var withOdds = matches.Where(m => m.Odds.ContainsKey(bookmaker)).ToList();
        if (withOdds.Count == 0)
            throw new NoDataException(
                $"Brak meczów z kursami bukmachera {bookmaker}. Sprawdź dostępnych: komenda 'bookmakers' albo GET /api/bookmakers.");

        logger.Info($"Analiza: {withOdds.Count} meczów z kursami {bookmaker}, metoda {config.Method}");

        MarginReport? margins = config.Includes("margins")
            ? BuildMarginReport(withOdds, bookmaker, config.GroupBy)
            : null;

        CalibrationReport? calibration = config.Includes("calibration")
            ? BuildCalibrationReport(withOdds, bookmaker, config.Method, config.Bins)
            : null;

        IReadOnlyList<RoiBucket>? roi = config.Includes("roi")
            ? new LongshotBiasAnalyzer().RoiByOddsRange(withOdds, bookmaker)
            : null;

        return new AnalysisResult(DateTime.Now, config, bookmaker, matches.Count, withOdds.Count, margins, calibration, roi);
    }

    public ConversionResult ConvertOdds(Odds odds)
    {
        if (!odds.IsValid()) throw new InvalidOddsException(odds);

        var methods = RemoverFactory.All().Select(remover =>
        {
            var p = remover.Remove(odds);
            double? insiderShare = remover is ShinRemover shin ? shin.EstimateInsiderShare(odds) : null;
            return new MethodResult(remover.Name, p, new Odds(1 / p.Home, 1 / p.Draw, 1 / p.Away), insiderShare);
        }).ToList();

        return new ConversionResult(odds, odds.ImpliedSum(), odds.Overround(), methods);
    }

    public IReadOnlyDictionary<string, int> BookmakerCoverage(ExperimentConfig config)
    {
        config.Validate();
        return LoadMatches(config)
            .SelectMany(m => m.Odds.Keys)
            .GroupBy(name => name)
            .OrderByDescending(g => g.Count())
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public List<Match> LoadMatches(ExperimentConfig config)
    {
        var parser = new FootballDataParser(logger);

        IMatchSource source = config.IsLocal()
            ? new LocalCsvSource(config.DataPath!, parser, logger)
            : new WebCsvSource(http, config.Leagues, config.Seasons, config.CacheDir, parser, logger);

        var matches = source.Load().ToList();

        if (config.IsLocal())
        {
            if (config.Leagues is { Length: > 0 })
            {
                var leagues = config.Leagues.ToHashSet(StringComparer.OrdinalIgnoreCase);
                matches = matches.Where(m => leagues.Contains(m.League)).ToList();
            }
            if (config.Seasons is { Length: > 0 })
            {
                var seasons = config.Seasons.Select(SeasonFormat.Display).ToHashSet();
                matches = matches.Where(m => seasons.Contains(m.Season)).ToList();
            }
        }

        logger.Info($"Wczytano meczów: {matches.Count}");
        if (matches.Count == 0)
            throw new NoDataException("Nie wczytano żadnego meczu – sprawdź ligi, sezony albo ścieżkę (szczegóły w logs/app.log).");
        return matches;
    }

    private static MarginReport BuildMarginReport(List<Match> matches, string bookmaker, string groupBy)
    {
        var analyzer = new MarginAnalyzer();
        var groups = analyzer.AverageOverround(matches, bookmaker, MarginAnalyzer.Grouping(groupBy));
        var overall = analyzer.AverageOverround(matches, bookmaker, MarginAnalyzer.All).Values.Single();
        return new MarginReport(groupBy, groups, overall);
    }

    private static CalibrationReport BuildCalibrationReport(List<Match> matches, string bookmaker, string method, int bins)
    {
        var analyzer = new CalibrationAnalyzer(RemoverFactory.Create(method));

        var brierByMethod = RemoverFactory.All()
            .ToDictionary(r => r.Name, r => new CalibrationAnalyzer(r).Brier(matches, bookmaker));

        return new CalibrationReport(
            analyzer.MethodName,
            bins,
            analyzer.Bins(matches, bookmaker, bins),
            analyzer.Brier(matches, bookmaker),
            brierByMethod,
            UniformBrier);
    }
}
