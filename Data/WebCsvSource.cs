using MarginCalculator.Logging;

namespace MarginCalculator.Data;

public class WebCsvSource : CsvMatchSource
{
    private const string BaseUrl = "https://www.football-data.co.uk/mmz4281";

    private readonly HttpClient http;
    private readonly string[] leagues;
    private readonly int[] seasons;
    private readonly string cacheDir;

    public WebCsvSource(
        HttpClient http, string[] leagues, int[] seasons, string cacheDir,
        FootballDataParser parser, IAppLogger logger)
        : base(parser, logger)
    {
        this.http = http;
        this.leagues = leagues;
        this.seasons = seasons;
        this.cacheDir = cacheDir;
    }

    protected override IEnumerable<CsvFile> ReadFiles()
    {
        foreach (var season in seasons)
        {
            foreach (var league in leagues)
            {
                string origin = $"{league} {SeasonFormat.Display(season)}";
                string text;
                try
                {
                    text = Download(league, season);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
                {
                    // Brak jednej ligi/sezonu nie przerywa całej analizy – tylko ostrzeżenie w logu
                    Logger.Warning($"Nie udało się pobrać {origin}: {ex.Message}");
                    continue;
                }

                yield return new CsvFile(origin, text, league, SeasonFormat.Display(season));
            }
        }
    }

    private string Download(string league, int season)
    {
        var code = SeasonFormat.Code(season);
        var cacheFile = Path.Combine(cacheDir, code, league + ".csv");

        // Zakończone sezony się nie zmieniają; bieżący odświeżamy co 12 godzin.
        bool cacheIsFresh = File.Exists(cacheFile) &&
            (season < SeasonFormat.Current() || File.GetLastWriteTime(cacheFile) > DateTime.Now.AddHours(-12));
        if (cacheIsFresh)
            return FootballDataParser.Decode(File.ReadAllBytes(cacheFile));

        var url = $"{BaseUrl}/{code}/{league}.csv";
        Logger.Info($"Pobieram {url} ...");
        var bytes = http.GetByteArrayAsync(url).GetAwaiter().GetResult();

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(cacheFile))!);
        File.WriteAllBytes(cacheFile, bytes);
        return FootballDataParser.Decode(bytes);
    }
}
