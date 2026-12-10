using MarginCalculator.Analysis;
using MarginCalculator.Application;

namespace MarginCalculator.Reporting;

public class ConsoleReport : IReportWriter
{
    public void Write(AnalysisResult result)
    {
        Console.WriteLine(
            $"Bukmacher: {result.Bookmaker} | mecze: {result.MatchesLoaded} (z kursami: {result.MatchesWithOdds}) | " +
            $"{result.GeneratedAt:yyyy-MM-dd HH:mm}");
        Console.WriteLine();

        if (result.Margins is not null) PrintMargins(result.Margins, result.Bookmaker);
        if (result.Calibration is not null) PrintCalibration(result.Calibration, result.Bookmaker);
        if (result.Roi is not null) PrintRoi(result.Roi, result.Bookmaker);
    }

    public void PrintMargins(MarginReport report, string bookmaker)
    {
        Header($"Marża bukmachera: {bookmaker} (grupowanie: {report.GroupBy})");
        Console.WriteLine($"{"Grupa",-22}{"Mecze",8}{"Śr. marża",12}{"Min",10}{"Max",10}");

        foreach (var (group, stat) in report.Groups)
            PrintMarginRow(group, stat);

        Console.WriteLine(new string('-', 62));
        PrintMarginRow("Razem", report.Overall);
        Console.WriteLine();
    }

    public void PrintCalibration(CalibrationReport report, string bookmaker)
    {
        Header($"Kalibracja: {bookmaker}, metoda: {report.Method}, przedziały: {report.BinCount}");
        Console.WriteLine($"{"Przedział p",-14}{"N",8}{"Przewidywane",14}{"Zaobserwowane",15}{"Różnica",11}{"±1 SE",9}");

        foreach (var bin in report.Bins)
        {
            // Błąd standardowy częstości: sqrt(f(1-f)/n) – różnica mniejsza niż ~2 SE to zwykle szum
            double se = Math.Sqrt(bin.ObservedFrequency * (1 - bin.ObservedFrequency) / bin.Count);
            double diffPp = (bin.ObservedFrequency - bin.AvgPredicted) * 100;
            string range = $"{bin.Lower:P0}-{bin.Upper:P0}";

            Console.WriteLine(
                $"{range,-14}{bin.Count,8}{bin.AvgPredicted,14:P2}{bin.ObservedFrequency,15:P2}" +
                $"{diffPp,8:+0.00;-0.00;0.00} pp{se * 100,6:0.00} pp");
        }

        Console.WriteLine();
        Console.WriteLine("Brier score wg metody (niżej = lepiej):");
        foreach (var (method, brier) in report.BrierByMethod)
        {
            string marker = string.Equals(method, report.Method, StringComparison.OrdinalIgnoreCase) ? "  <- wybrana" : "";
            Console.WriteLine($"  {method,-16}{brier,10:0.00000}{marker}");
        }
        Console.WriteLine($"  {"(1/3 na wynik)",-16}{report.BrierBaseline,10:0.00000}  <- punkt odniesienia");
        Console.WriteLine();
    }

    public void PrintRoi(IReadOnlyList<RoiBucket> buckets, string bookmaker)
    {
        Header($"Faworyt vs outsider: ROI przy stawce 1 na każdy wynik ({bookmaker})");
        Console.WriteLine($"{"Kursy",-14}{"Zakłady",9}{"Wygrane",9}{"Śr. kurs",10}{"Impl. p",10}{"Trafność",10}{"ROI",10}");

        foreach (var b in buckets)
        {
            string range = b.MaxOdds is null
                ? $"{b.MinOdds:0.00}+"
                : $"{b.MinOdds:0.00}-{b.MaxOdds.Value:0.00}";

            Console.WriteLine(
                $"{range,-14}{b.Bets,9}{b.Wins,9}{b.AvgOdds,10:0.00}{b.AvgImpliedProbability,10:P1}" +
                $"{b.WinRate,10:P1}{b.Roi,10:+0.0%;-0.0%;0.0%}");
        }

        Console.WriteLine();
        Console.WriteLine("Jeśli ROI spada wraz ze wzrostem kursów, widać efekt faworyt–outsider");
        Console.WriteLine("(na outsiderach bukmacher ma większą marżę niż na faworytach).");
        Console.WriteLine();
    }

    public void PrintConversion(ConversionResult result)
    {
        var odds = result.Odds;
        Header($"Kursy: 1 = {odds.Home:0.00}   X = {odds.Draw:0.00}   2 = {odds.Away:0.00}");
        Console.WriteLine($"Suma 1/kurs: {result.ImpliedSum:0.0000}   Marża: {result.Overround:P2}");
        Console.WriteLine();
        Console.WriteLine($"{"Metoda",-16}{"p(1)",9}{"p(X)",9}{"p(2)",9}   {"Kurs fair 1",12}{"X",8}{"2",8}");

        foreach (var method in result.Methods)
        {
            var p = method.Probabilities;
            var fair = method.FairOdds;
            Console.WriteLine(
                $"{method.Method,-16}{p.Home,9:P2}{p.Draw,9:P2}{p.Away,9:P2}   " +
                $"{fair.Home,12:0.00}{fair.Draw,8:0.00}{fair.Away,8:0.00}");

            if (method.InsiderShare is double z)
                Console.WriteLine($"{"",16}(udział insiderów wg Shina: z = {z:P2})");
        }
        Console.WriteLine();
    }

    public void PrintCoverage(IReadOnlyDictionary<string, int> coverage)
    {
        Header("Bukmacherzy w danych");
        foreach (var (bookmaker, count) in coverage)
            Console.WriteLine($"{bookmaker,-18}{count,8} meczów");
        Console.WriteLine();
    }

    private static void PrintMarginRow(string group, GroupStat stat) =>
        Console.WriteLine($"{group,-22}{stat.Count,8}{stat.Average,12:P2}{stat.Min,10:P2}{stat.Max,10:P2}");

    private static void Header(string title) => Console.WriteLine($"=== {title} ===");
}
