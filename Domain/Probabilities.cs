namespace MarginCalculator.Domain;

public record Probabilities(double Home, double Draw, double Away)
{
    public double Of(Outcome outcome) => outcome switch
    {
        Outcome.Home => Home,
        Outcome.Draw => Draw,
        Outcome.Away => Away,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };
}
