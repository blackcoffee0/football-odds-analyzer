namespace MarginCalculator.Logging;

public sealed class FileLogger : IAppLogger
{
    private readonly string path;
    private readonly Severity consoleLevel;
    private readonly object sync = new();

    public FileLogger(string path, Severity consoleLevel = Severity.Warning)
    {
        this.path = path;
        this.consoleLevel = consoleLevel;

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
    }

    public void Info(string message) => Write(Severity.Info, message, null);

    public void Warning(string message) => Write(Severity.Warning, message, null);

    public void Error(string message, Exception? exception = null) => Write(Severity.Error, message, exception);

    private void Write(Severity severity, string message, Exception? exception)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{severity.ToString().ToUpperInvariant()}] {message}";
        if (exception is not null)
            line += Environment.NewLine + exception;

        lock (sync)
        {
            try
            {
                File.AppendAllText(path, line + Environment.NewLine);
            }
            catch (IOException)
            {
            }
        }

        if (severity >= consoleLevel)
            Console.Error.WriteLine(severity == Severity.Info ? message : $"[{severity}] {message}");
    }
}
