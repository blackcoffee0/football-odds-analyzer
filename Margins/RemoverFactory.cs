using MarginCalculator.Errors;

namespace MarginCalculator.Margins;

public static class RemoverFactory
{
    private static readonly Lazy<IReadOnlyDictionary<string, IMarginRemover>> Registry = new(Discover);

    public static IEnumerable<string> Names => Registry.Value.Keys;

    public static bool Exists(string name) => Registry.Value.ContainsKey(name);

    public static IMarginRemover Create(string name) =>
        Registry.Value.TryGetValue(name, out var remover)
            ? remover
            : throw new InvalidConfigException(
                $"Nieznana metoda '{name}'. Dostępne: {string.Join(", ", Registry.Value.Keys)}");

    public static IReadOnlyList<IMarginRemover> All() => Registry.Value.Values.ToList();

    private static IReadOnlyDictionary<string, IMarginRemover> Discover()
    {
        var removers = typeof(IMarginRemover).Assembly.GetTypes()
            .Where(type => type.IsClass
                           && !type.IsAbstract
                           && typeof(IMarginRemover).IsAssignableFrom(type)
                           && type.GetConstructor(Type.EmptyTypes) is not null)
            .Select(type => (IMarginRemover)Activator.CreateInstance(type)!)
            .OrderBy(remover => remover.Name);

        // Metody są bezstanowe, więc wystarczy po jednej instancji każdej
        var registry = new Dictionary<string, IMarginRemover>(StringComparer.OrdinalIgnoreCase);
        foreach (var remover in removers)
            registry[remover.Name] = remover;
        return registry;
    }
}
