using MarginCalculator.Domain;

namespace MarginCalculator.Data;

public interface IMatchSource
{
    IEnumerable<Match> Load();
}
