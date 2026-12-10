using MarginCalculator.Domain;

namespace MarginCalculator.Margins;

public class MultiplicativeRemover : MarginRemoverBase
{
    public override string Name => "multiplicative";

    public override string Description => "Normalizacja proporcjonalna: p = (1/kurs) / suma(1/kurs)";

    protected override Probabilities RemoveCore(Odds odds)
    {
        double sum = odds.ImpliedSum();
        return new Probabilities(
            1.0 / odds.Home / sum,
            1.0 / odds.Draw / sum,
            1.0 / odds.Away / sum);
    }
}
