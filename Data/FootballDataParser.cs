using System.Globalization;
using System.Text;
using MarginCalculator.Domain;
using MarginCalculator.Errors;
using MarginCalculator.Logging;

namespace MarginCalculator.Data;

public class FootballDataParser
{
    // Nazwa bukmachera -> możliwe prefiksy kolumn (w starszych sezonach nazwy bywają inne).
    private static readonly Dictionary<string, string[]> AliasMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bet365"] = new[] { "B365" },
        ["Bwin"] = new[] { "BW" },
        ["Interwetten"] = new[] { "IW" },
        ["Pinnacle"] = new[] { "PS" },
        ["WilliamHill"] = new[] { "WH" },
        ["VCBet"] = new[] { "VC" },
        ["Ladbrokes"] = new[] { "LB" },
        ["1xBet"] = new[] { "1XB" },
        ["Average"] = new[] { "Avg", "BbAv" },   // średnia rynkowa
        ["Max"] = new[] { "Max", "BbMx" },       // najlepszy kurs na rynku
        // Kursy zamknięcia (tuż przed meczem)
        ["Bet365Closing"] = new[] { "B365C" },
        ["PinnacleClosing"] = new[] { "PSC" },
        ["AverageClosing"] = new[] { "AvgC" },
        ["MaxClosing"] = new[] { "MaxC" },
    };

    private static readonly string[] DateFormats = { "dd/MM/yy", "dd/MM/yyyy", "d/M/yy", "d/M/yyyy" };

    private readonly IAppLogger logger;

    public FootballDataParser(IAppLogger logger)
    {
        this.logger = logger;
    }

    public static IEnumerable<string> KnownBookmakers => AliasMap.Keys;

    public static bool IsKnownBookmaker(string name) => AliasMap.ContainsKey(name);

    public static string CanonicalBookmaker(string name)
    {
        foreach (var key in AliasMap.Keys)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return key;
        }
        throw new InvalidConfigException(
            $"Nieznany bukmacher '{name}'. Dostępni: {string.Join(", ", AliasMap.Keys)}");
    }

    public static string Decode(byte[] bytes)
    {
        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    public List<Match> Parse(string csvText, string league, string season)
    {
        var lines = csvText.Replace("\r", "").Split('\n');
        if (lines.Length < 2 || string.IsNullOrWhiteSpace(lines[0]))
            throw new DataImportException("plik jest pusty");

        // Nagłówek: nazwa kolumny -> indeks
        var headerCells = SplitLine(lines[0].TrimStart('﻿'));
        var header = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headerCells.Length; i++)
        {
            var name = headerCells[i].Trim();
            if (name.Length > 0 && !header.ContainsKey(name)) header[name] = i;
        }

        if (!header.ContainsKey("FTR"))
            throw new DataImportException("brak kolumny FTR – to nie wygląda na plik z football-data.co.uk");

        var matches = new List<Match>();
        int skipped = 0;

        for (int lineNo = 1; lineNo < lines.Length; lineNo++)
        {
            var line = lines[lineNo];
            if (line.Replace(",", "").Trim().Length == 0) continue; // pusta linia

            var row = SplitLine(line);
            var resultText = Cell(row, header, "FTR");
            if (resultText is null) continue; // mecz jeszcze nierozegrany

            Outcome? result = resultText switch
            {
                "H" => Outcome.Home,
                "D" => Outcome.Draw,
                "A" => Outcome.Away,
                _ => null
            };

            // Stare pliki używają HT/AT zamiast HomeTeam/AwayTeam
            var homeTeam = Cell(row, header, "HomeTeam") ?? Cell(row, header, "HT");
            var awayTeam = Cell(row, header, "AwayTeam") ?? Cell(row, header, "AT");

            if (result is null || homeTeam is null || awayTeam is null)
            {
                skipped++;
                continue;
            }

            var date = ParseDate(Cell(row, header, "Date"));

            var odds = new Dictionary<string, Odds>(StringComparer.OrdinalIgnoreCase);
            foreach (var bookmaker in AliasMap.Keys)
            {
                var o = ReadOdds(row, header, bookmaker);
                if (o is not null) odds[bookmaker] = o;
            }

            matches.Add(new Match
            {
                League = Cell(row, header, "Div") ?? league,
                Season = season != "?" || date is null ? season : SeasonFormat.Display(SeasonFormat.StartYearOf(date.Value)),
                Date = date ?? DateTime.MinValue,
                HomeTeam = homeTeam,
                AwayTeam = awayTeam,
                Result = result.Value,
                Odds = odds
            });
        }

        if (skipped > 0)
            logger.Warning($"{league} {season}: pominięto {skipped} uszkodzonych wierszy");

        return matches;
    }

    private Odds? ReadOdds(string[] row, Dictionary<string, int> header, string bookmaker)
    {
        if (!AliasMap.TryGetValue(bookmaker, out var prefixes)) return null;

        foreach (var prefix in prefixes)
        {
            var home = ParseDouble(Cell(row, header, prefix + "H"));
            var draw = ParseDouble(Cell(row, header, prefix + "D"));
            var away = ParseDouble(Cell(row, header, prefix + "A"));
            if (home is null || draw is null || away is null) continue;

            var odds = new Odds(home.Value, draw.Value, away.Value);
            if (odds.IsValid()) return odds;
        }
        return null;
    }

    private static string? Cell(string[] row, Dictionary<string, int> header, string column)
    {
        if (!header.TryGetValue(column, out int index) || index >= row.Length) return null;
        var value = row[index].Trim();
        return value.Length == 0 ? null : value;
    }

    private static double? ParseDouble(string? text)
    {
        if (text is null) return null;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static DateTime? ParseDate(string? text)
    {
        if (text is null) return null;
        return DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
    }

    private static string[] SplitLine(string line)
    {
        if (!line.Contains('"')) return line.Split(',');

        var cells = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;
        foreach (char c in line)
        {
            if (c == '"') inQuotes = !inQuotes;
            else if (c == ',' && !inQuotes)
            {
                cells.Add(current.ToString());
                current.Clear();
            }
            else current.Append(c);
        }
        cells.Add(current.ToString());
        return cells.ToArray();
    }
}
