using MarginCalculator.Domain;
using MarginCalculator.Errors;
using MarginCalculator.Logging;

namespace MarginCalculator.Data;

public record CsvFile(string Origin, string Text, string League, string Season);

public abstract class CsvMatchSource : IMatchSource
{
    private readonly FootballDataParser parser;

    protected CsvMatchSource(FootballDataParser parser, IAppLogger logger)
    {
        this.parser = parser;
        Logger = logger;
    }

    protected IAppLogger Logger { get; }

    public IEnumerable<Match> Load()
    {
        foreach (var file in ReadFiles())
        {
            List<Match> matches;
            try
            {
                matches = parser.Parse(file.Text, file.League, file.Season);
            }
            catch (DataImportException ex)
            {
                Logger.Warning($"Pominięto {file.Origin}: {ex.Message}");
                continue;
            }

            Logger.Info($"{file.Origin}: {matches.Count} meczów");
            foreach (var match in matches)
                yield return match;
        }
    }

    protected abstract IEnumerable<CsvFile> ReadFiles();
}
