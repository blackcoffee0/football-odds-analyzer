using MarginCalculator.Application;

namespace MarginCalculator.Reporting;

public interface IReportWriter
{
    void Write(AnalysisResult result);
}
