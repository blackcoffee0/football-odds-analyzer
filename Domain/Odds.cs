namespace MarginCalculator.Domain;

public record Odds(double Home, double Draw, double Away)
{
    public double ImpliedSum() => 1.0 / Home + 1.0 / Draw + 1.0 / Away;

    public double Overround() => ImpliedSum() - 1.0;

    public double Of(Outcome outcome) => outcome switch
    {
        Outcome.Home => Home,
        Outcome.Draw => Draw,
        Outcome.Away => Away,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };

    public bool IsValid() => Home > 1.0 && Draw > 1.0 && Away > 1.0;
}
