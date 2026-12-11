using System.Globalization;
using MarginCalculator.Data;
using MarginCalculator.Errors;

namespace MarginCalculator.Cli;

public class CliOptions
{
    private readonly Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);

    public string Command { get; private set; } = "help";
    public List<string> Positional { get; } = new();

    public static CliOptions Parse(string[] args)
    {
        var options = new CliOptions();
        bool commandSet = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            if (arg.StartsWith("--"))
            {
                string key = arg[2..];
                string value = "true";

                int eq = key.IndexOf('=');
                if (eq >= 0)
                {
                    value = key[(eq + 1)..];
                    key = key[..eq];
                }
                else if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                {
                    value = args[++i];
                }

                options.values[key] = value;
            }
            else if (!commandSet)
            {
                options.Command = arg.ToLowerInvariant();
                commandSet = true;
            }
            else
            {
                options.Positional.Add(arg);
            }
        }

        return options;
    }

    public bool Has(string key) => values.ContainsKey(key);

    public string Get(string key, string defaultValue) =>
        values.TryGetValue(key, out var value) ? value : defaultValue;

    public int GetInt(string key, int defaultValue)
    {
        if (!values.TryGetValue(key, out var text)) return defaultValue;
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : throw new InvalidConfigException($"opcja --{key} musi być liczbą całkowitą, podano '{text}'");
    }

    public string[] GetList(string key) =>
        Get(key, "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public int[] GetSeasons(string key)
    {
        var seasons = new List<int>();
        foreach (var part in GetList(key))
        {
            var range = part.Split('-');
            if (range.Length == 2)
            {
                int from = ParseYear(range[0]);
                int to = ParseYear(range[1]);
                for (int year = from; year <= to; year++) seasons.Add(year);
            }
            else
            {
                seasons.Add(ParseYear(part));
            }
        }
        return seasons.Distinct().OrderBy(y => y).ToArray();
    }

    private static int ParseYear(string text)
    {
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int year)
            && year >= SeasonFormat.FirstAvailable && year <= 2100)
            return year;
        throw new InvalidConfigException(
            $"niepoprawny sezon '{text}' – podaj rok startu sezonu, np. 2023 (= sezon 2023/24)");
    }
}
