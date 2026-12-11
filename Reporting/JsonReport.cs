using MarginCalculator.Application;
using MarginCalculator.Persistence;

namespace MarginCalculator.Reporting;

public class JsonReport : IReportWriter
{
    private readonly string path;

    public JsonReport(string path)
    {
        this.path = path;
    }

    public void Write(AnalysisResult result)
    {
        JsonFiles.Save(path, result);
        Console.Error.WriteLine($"Wynik w formacie JSON: {Path.GetFullPath(path)}");
    }
}
