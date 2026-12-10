using MarginCalculator.Domain;

namespace MarginCalculator.Margins;

public interface IMarginRemover
{
    string Name { get; }
    string Description { get; }
    Probabilities Remove(Odds odds);
}
