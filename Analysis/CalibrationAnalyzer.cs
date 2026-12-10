using MarginCalculator.Domain;
using MarginCalculator.Margins;

namespace MarginCalculator.Analysis;

public record CalibrationBin(double Lower, double Upper, int Count, double AvgPredicted, double ObservedFrequency);

public class CalibrationAnalyzer
{
    private readonly IMarginRemover remover;

    public CalibrationAnalyzer(IMarginRemover remover)
    {
        this.remover = remover;
    }

    public string MethodName => remover.Name;

    public List<CalibrationBin> Bins(IEnumerable<Match> matches, string bookmaker, int count)
    {
        var predictedSum = new double[count];
        var hits = new int[count];
        var totals = new int[count];

        foreach (var match in matches)
        {
            if (!match.Odds.TryGetValue(bookmaker, out var odds)) continue;
            var probabilities = remover.Remove(odds);

            foreach (var outcome in Enum.GetValues<Outcome>())
            {
                double p = probabilities.Of(outcome);
                int bin = Math.Min((int)(p * count), count - 1);
                totals[bin]++;
                predictedSum[bin] += p;
                if (match.Result == outcome) hits[bin]++;
            }
        }

        var bins = new List<CalibrationBin>();
        for (int i = 0; i < count; i++)
        {
            if (totals[i] == 0) continue;
            bins.Add(new CalibrationBin(
                Lower: (double)i / count,
                Upper: (double)(i + 1) / count,
                Count: totals[i],
                AvgPredicted: predictedSum[i] / totals[i],
                ObservedFrequency: (double)hits[i] / totals[i]));
        }
        return bins;
    }

    public double Brier(IEnumerable<Match> matches, string bookmaker)
    {
        double total = 0.0;
        int n = 0;

        foreach (var match in matches)
        {
            if (!match.Odds.TryGetValue(bookmaker, out var odds)) continue;
            var probabilities = remover.Remove(odds);

            foreach (var outcome in Enum.GetValues<Outcome>())
            {
                double actual = match.Result == outcome ? 1.0 : 0.0;
                double diff = probabilities.Of(outcome) - actual;
                total += diff * diff;
            }
            n++;
        }

        return n == 0 ? double.NaN : total / n;
    }
}
