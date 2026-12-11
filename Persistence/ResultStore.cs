using MarginCalculator.Application;
using MarginCalculator.Errors;

namespace MarginCalculator.Persistence;

public class ResultStore
{
    private readonly string directory;

    public ResultStore(string directory)
    {
        this.directory = directory;
    }

    private string LatestPath => Path.Combine(directory, "latest.json");

    public string SaveRun(AnalysisResult result)
    {
        string path = Path.Combine(directory, $"analysis-{result.GeneratedAt:yyyyMMdd-HHmmss}.json");
        JsonFiles.Save(path, result);
        JsonFiles.Save(LatestPath, result);
        return path;
    }

    public string? ReadLatestJson()
    {
        if (!File.Exists(LatestPath)) return null;
        try
        {
            return File.ReadAllText(LatestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageException($"Nie udało się odczytać {LatestPath}: {ex.Message}", ex);
        }
    }
}
