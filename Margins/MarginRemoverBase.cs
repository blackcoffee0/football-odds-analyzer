using MarginCalculator.Domain;
using MarginCalculator.Errors;

namespace MarginCalculator.Margins;

public abstract class MarginRemoverBase : IMarginRemover
{
    public abstract string Name { get; }

    public abstract string Description { get; }

    public Probabilities Remove(Odds odds)
    {
        if (!odds.IsValid()) throw new InvalidOddsException(odds);
        return RemoveCore(odds);
    }

    protected abstract Probabilities RemoveCore(Odds odds);
}
