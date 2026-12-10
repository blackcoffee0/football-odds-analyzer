using MarginCalculator.Domain;
using MarginCalculator.Errors;

namespace MarginCalculator.Analysis;

public record GroupStat(double Average, double Min, double Max, int Count);

public class MarginAnalyzer
{
    private static readonly Dictionary<string, Func<Match, string>> Groupings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["league"] = ByLeague,
        ["season"] = BySeason,
        ["league-season"] = ByLeagueSeason,
    };

    public static IEnumerable<string> GroupingNames => Groupings.Keys;

    public static bool IsKnownGrouping(string name) => Groupings.ContainsKey(name);

    public static Func<Match, string> Grouping(string name) =>
        Groupings.TryGetValue(name, out var groupBy)
            ? groupBy
            : throw new InvalidConfigException(
                $"Nieznane grupowanie '{name}'. Dostępne: {string.Join(", ", Groupings.Keys)}");

    public Dictionary<string, GroupStat> AverageOverround(
        IEnumerable<Match> matches, string bookmaker, Func<Match, string> groupBy)
    {
        return matches
            .Where(m => m.Odds.ContainsKey(bookmaker))
            .GroupBy(groupBy)
            .OrderBy(g => g.Key)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var margins = g.Select(m => m.Odds[bookmaker].Overround()).ToList();
                    return new GroupStat(margins.Average(), margins.Min(), margins.Max(), margins.Count);
                });
    }

    // Gotowe sposoby grupowania
    public static string ByLeague(Match m) => m.League;
    public static string BySeason(Match m) => m.Season;
    public static string ByLeagueSeason(Match m) => $"{m.League} {m.Season}";
    public static string All(Match m) => "Razem";
}
