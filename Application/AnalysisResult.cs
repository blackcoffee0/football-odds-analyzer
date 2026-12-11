using MarginCalculator.Analysis;
using MarginCalculator.Domain;

namespace MarginCalculator.Application;

public record MarginReport(
    string GroupBy,
    IReadOnlyDictionary<string, GroupStat> Groups,
    GroupStat Overall);

public record CalibrationReport(
    string Method,
    int BinCount,
    IReadOnlyList<CalibrationBin> Bins,
    double Brier,
    IReadOnlyDictionary<string, double> BrierByMethod,
    double BrierBaseline);

public record AnalysisResult(
    DateTime GeneratedAt,
    ExperimentConfig Config,
    string Bookmaker,
    int MatchesLoaded,
    int MatchesWithOdds,
    MarginReport? Margins,
    CalibrationReport? Calibration,
    IReadOnlyList<RoiBucket>? Roi);

public record MethodResult(
    string Method,
    Probabilities Probabilities,
    Odds FairOdds,
    double? InsiderShare);

public record ConversionResult(
    Odds Odds,
    double ImpliedSum,
    double Overround,
    IReadOnlyList<MethodResult> Methods);
