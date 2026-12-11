using MarginCalculator.Analysis;
using MarginCalculator.Data;
using MarginCalculator.Errors;
using MarginCalculator.Margins;

namespace MarginCalculator.Application;

public record ExperimentConfig
{
    public static readonly string[] KnownAnalyses = { "margins", "calibration", "roi" };

    public string Source { get; init; } = "web";

    public string? DataPath { get; init; }

    public string CacheDir { get; init; } = "cache";

    public string[] Leagues { get; init; } = { "E0" };

    public int[] Seasons { get; init; } = SeasonFormat.LastCompleted();

    public string Bookmaker { get; init; } = "Pinnacle";

    public string Method { get; init; } = "shin";

    public int Bins { get; init; } = 10;

    public string GroupBy { get; init; } = "league-season";

    public string[] Analyses { get; init; } = KnownAnalyses.ToArray();

    public bool IsLocal() => string.Equals(Source, "local", StringComparison.OrdinalIgnoreCase);

    public bool Includes(string analysis) => Analyses.Contains(analysis, StringComparer.OrdinalIgnoreCase);

    public void Validate()
    {
        var errors = new List<string>();

        if (!IsLocal() && !string.Equals(Source, "web", StringComparison.OrdinalIgnoreCase))
            errors.Add($"source musi być 'web' albo 'local' (podano '{Source}')");

        if (IsLocal() && string.IsNullOrWhiteSpace(DataPath))
            errors.Add("przy source = 'local' trzeba podać dataPath");

        if (!IsLocal() && (Leagues is null || Leagues.Length == 0))
            errors.Add("podaj co najmniej jedną ligę");

        if (!IsLocal() && (Seasons is null || Seasons.Length == 0))
            errors.Add("podaj co najmniej jeden sezon");

        foreach (var year in Seasons ?? Array.Empty<int>())
        {
            if (year < SeasonFormat.FirstAvailable || year > SeasonFormat.Current())
                errors.Add($"sezon {year} poza zakresem {SeasonFormat.FirstAvailable}–{SeasonFormat.Current()}");
        }

        if (!FootballDataParser.IsKnownBookmaker(Bookmaker ?? ""))
            errors.Add($"nieznany bukmacher '{Bookmaker}' (dostępni: {string.Join(", ", FootballDataParser.KnownBookmakers)})");

        if (!RemoverFactory.Exists(Method ?? ""))
            errors.Add($"nieznana metoda '{Method}' (dostępne: {string.Join(", ", RemoverFactory.Names)})");

        if (!MarginAnalyzer.IsKnownGrouping(GroupBy ?? ""))
            errors.Add($"nieznane grupowanie '{GroupBy}' (dostępne: {string.Join(", ", MarginAnalyzer.GroupingNames)})");

        if (Bins < 2 || Bins > 100)
            errors.Add($"bins musi być w zakresie 2–100 (podano {Bins})");

        if (Analyses is null || Analyses.Length == 0)
            errors.Add("podaj co najmniej jedną analizę");
        else
        {
            foreach (var analysis in Analyses.Where(a => !KnownAnalyses.Contains(a, StringComparer.OrdinalIgnoreCase)))
                errors.Add($"nieznana analiza '{analysis}' (dostępne: {string.Join(", ", KnownAnalyses)})");
        }

        if (errors.Count > 0)
            throw new InvalidConfigException(errors);
    }
}
