using MarginCalculator.Errors;
using MarginCalculator.Logging;

namespace MarginCalculator.Data;

public class LocalCsvSource : CsvMatchSource
{
    private readonly string rootPath;

    public LocalCsvSource(string rootPath, FootballDataParser parser, IAppLogger logger)
        : base(parser, logger)
    {
        this.rootPath = rootPath;
    }

    protected override IEnumerable<CsvFile> ReadFiles()
    {
        IEnumerable<string> files;
        if (File.Exists(rootPath))
            files = new[] { rootPath };
        else if (Directory.Exists(rootPath))
            files = Directory.EnumerateFiles(rootPath, "*.csv", SearchOption.AllDirectories).OrderBy(f => f);
        else
            throw new DataImportException($"Nie znaleziono pliku ani folderu: {Path.GetFullPath(rootPath)}");

        foreach (var file in files)
        {
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logger.Warning($"Nie można odczytać {file}: {ex.Message}");
                continue;
            }

            var (league, season) = GuessLeagueAndSeason(file);
            yield return new CsvFile(file, FootballDataParser.Decode(bytes), league, season);
        }
    }

    private static (string League, string Season) GuessLeagueAndSeason(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        var parentDir = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(file))) ?? "";

        var parts = name.Split('_', '-', ' ');
        if (parts.Length >= 2 && SeasonFormat.IsCode(parts[^1]))
            return (parts[0], SeasonFormat.FromCode(parts[^1]));

        if (SeasonFormat.IsCode(parentDir))
            return (name, SeasonFormat.FromCode(parentDir));

        return (name, "?"); // parser ustali sezon z dat
    }
}
