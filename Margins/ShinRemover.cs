using MarginCalculator.Domain;

namespace MarginCalculator.Margins;

public class ShinRemover : MarginRemoverBase
{
    private const int MaxIterations = 100;
    private const double Tolerance = 1e-12;

    public override string Name => "shin";

    public override string Description => "Model Shina – większa część marży przypada na outsiderów";

    protected override Probabilities RemoveCore(Odds odds)
    {
        double[] implied = { 1.0 / odds.Home, 1.0 / odds.Draw, 1.0 / odds.Away };
        double sum = implied.Sum();

        // Brak marży (np. najlepsze kursy z rynku) – model Shina nie ma sensu.
        if (sum <= 1.0) return new MultiplicativeRemover().Remove(odds);

        double z = Solve(odds);
        double[] p = implied.Select(pi => ShinProbability(pi, sum, z)).ToArray();
        double total = p.Sum(); // ≈ 1, normalizujemy tylko błąd numeryczny
        return new Probabilities(p[0] / total, p[1] / total, p[2] / total);
    }

    public double EstimateInsiderShare(Odds odds) => odds.ImpliedSum() <= 1.0 ? 0.0 : Solve(odds);

    private double Solve(Odds odds)
    {
        double[] implied = { 1.0 / odds.Home, 1.0 / odds.Draw, 1.0 / odds.Away };
        double sum = implied.Sum();

        // f(z) = suma p_i(z) - 1 maleje z z; f(0) = sqrt(S) - 1 > 0
        double SumMinusOne(double z) => implied.Sum(pi => ShinProbability(pi, sum, z)) - 1.0;

        double low = 0.0, high = 0.99;
        if (SumMinusOne(high) > 0) return high; // ekstremalna marża – nie powinno się zdarzyć

        for (int i = 0; i < MaxIterations && high - low > Tolerance; i++)
        {
            double mid = (low + high) / 2.0;
            if (SumMinusOne(mid) > 0) low = mid;
            else high = mid;
        }
        return (low + high) / 2.0;
    }

    private static double ShinProbability(double pi, double sum, double z) =>
        (Math.Sqrt(z * z + 4.0 * (1.0 - z) * pi * pi / sum) - z) / (2.0 * (1.0 - z));
}
