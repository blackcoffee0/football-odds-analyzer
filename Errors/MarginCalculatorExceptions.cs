using MarginCalculator.Domain;

namespace MarginCalculator.Errors;

public abstract class MarginCalculatorException : Exception
{
    protected MarginCalculatorException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

public class DataImportException : MarginCalculatorException
{
    public DataImportException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

public class InvalidOddsException : MarginCalculatorException
{
    public Odds Odds { get; }

    public InvalidOddsException(Odds odds)
        : base($"Niepoprawne kursy {odds.Home} / {odds.Draw} / {odds.Away} – każdy kurs musi być większy od 1.")
    {
        Odds = odds;
    }
}

public class InvalidConfigException : MarginCalculatorException
{
    public IReadOnlyList<string> Errors { get; }

    public InvalidConfigException(string error) : this(new List<string> { error })
    {
    }

    public InvalidConfigException(IEnumerable<string> errors) : this(errors.ToList())
    {
    }

    private InvalidConfigException(List<string> errors)
        : base("Niepoprawna konfiguracja: " + string.Join("; ", errors))
    {
        Errors = errors;
    }
}

public class NoDataException : MarginCalculatorException
{
    public NoDataException(string message) : base(message)
    {
    }
}

public class StorageException : MarginCalculatorException
{
    public StorageException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}
