using MarginCalculator.Domain;

namespace MarginCalculator.Analysis;

public record RoiBucket(
    double MinOdds,
    double? MaxOdds,   // null = "i więcej" (ostatni przedział)
    int Bets,
    int Wins,
    double AvgOdds,
    double AvgImpliedProbability,
    double WinRate,
    double Roi);

public class LongshotBiasAnalyzer
{
    public static readonly double[] DefaultEdges = { 1.0, 1.5, 2.0, 2.5, 3.0, 4.0, 6.0, 10.0, double.PositiveInfinity };

    public List<RoiBucket> RoiByOddsRange(IEnumerable<Match> matches, string bookmaker, double[]? edges = null)
    {
        edges ??= DefaultEdges;
        int bucketCount = edges.Length - 1;

        var bets = new int[bucketCount];
        var wins = new int[bucketCount];
        var profit = new double[bucketCount];
        var oddsSum = new double[bucketCount];
        var impliedSum = new double[bucketCount];

        foreach (var match in matches)
        {
            if (!match.Odds.TryGetValue(bookmaker, out var odds)) continue;

            foreach (var outcome in Enum.GetValues<Outcome>())
            {
                double price = odds.Of(outcome);
                int bucket = FindBucket(edges, price);
                if (bucket < 0) continue;

                bets[bucket]++;
                oddsSum[bucket] += price;
                impliedSum[bucket] += 1.0 / price;

                if (match.Result == outcome)
                {
                    wins[bucket]++;
                    profit[bucket] += price - 1.0; // wygrana: zysk = kurs - stawka
                }
                else
                {
                    profit[bucket] -= 1.0;         // przegrana: tracimy stawkę
                }
            }
        }

        var result = new List<RoiBucket>();
        for (int i = 0; i < bucketCount; i++)
        {
            if (bets[i] == 0) continue;
            result.Add(new RoiBucket(
                MinOdds: edges[i],
                MaxOdds: double.IsPositiveInfinity(edges[i + 1]) ? null : (double?)edges[i + 1],
                Bets: bets[i],
                Wins: wins[i],
                AvgOdds: oddsSum[i] / bets[i],
                AvgImpliedProbability: impliedSum[i] / bets[i],
                WinRate: (double)wins[i] / bets[i],
                Roi: profit[i] / bets[i]));
        }
        return result;
    }

    private static int FindBucket(double[] edges, double price)
    {
        for (int i = 0; i < edges.Length - 1; i++)
        {
            if (price >= edges[i] && price < edges[i + 1]) return i;
        }
        return -1;
    }
}
