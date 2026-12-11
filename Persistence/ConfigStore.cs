using MarginCalculator.Application;
using MarginCalculator.Errors;
using MarginCalculator.Logging;

namespace MarginCalculator.Persistence;

public class ConfigStore
{
    private readonly IAppLogger logger;

    public ConfigStore(string filePath, IAppLogger logger)
    {
        FilePath = filePath;
        this.logger = logger;
    }

    public string FilePath { get; }

    public ExperimentConfig Load()
    {
        if (!File.Exists(FilePath)) return new ExperimentConfig();

        try
        {
            return JsonFiles.Load<ExperimentConfig>(FilePath) ?? new ExperimentConfig();
        }
        catch (StorageException ex)
        {
            logger.Error($"Uszkodzony {FilePath} – używam konfiguracji domyślnej", ex);
            return new ExperimentConfig();
        }
    }

    public void Save(ExperimentConfig config)
    {
        config.Validate();
        JsonFiles.Save(FilePath, config);
        logger.Info($"Zapisano konfigurację do {FilePath}");
    }
}
