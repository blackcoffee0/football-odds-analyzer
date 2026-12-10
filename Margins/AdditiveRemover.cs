using MarginCalculator.Domain;

namespace MarginCalculator.Margins;

public class AdditiveRemover : MarginRemoverBase
{
    public override string Name => "additive";

    public override string Description => "Od każdego 1/kurs odejmowana jest równa część marży (marża / 3)";

    protected override Probabilities RemoveCore(Odds odds)
    {
        double share = odds.Overround() / 3.0;

        double home = Math.Max(1.0 / odds.Home - share, 0.0);
        double draw = Math.Max(1.0 / odds.Draw - share, 0.0);
        double away = Math.Max(1.0 / odds.Away - share, 0.0);

        double sum = home + draw + away;
        return new Probabilities(home / sum, draw / sum, away / sum);
    }
}
