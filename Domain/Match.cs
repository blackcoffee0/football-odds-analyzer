namespace MarginCalculator.Domain;

public class Match
{
    public required string League { get; init; }
    public required string Season { get; init; }
    public DateTime Date { get; init; }
    public required string HomeTeam { get; init; }
    public required string AwayTeam { get; init; }
    public Outcome Result { get; init; }

    public IReadOnlyDictionary<string, Odds> Odds { get; init; } =
        new Dictionary<string, Odds>(StringComparer.OrdinalIgnoreCase);

    public override string ToString() =>
        $"{Date:yyyy-MM-dd} {League} {HomeTeam} - {AwayTeam} ({Result})";
}
