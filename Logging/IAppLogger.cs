namespace MarginCalculator.Logging;

public enum Severity
{
    Info,
    Warning,
    Error
}

public interface IAppLogger
{
    void Info(string message);
    void Warning(string message);
    void Error(string message, Exception? exception = null);
}
