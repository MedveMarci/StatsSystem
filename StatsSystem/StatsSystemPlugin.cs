using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using LabApi.Events.CustomHandlers;
using LabApi.Features;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Paths;
using LabApi.Loader.Features.Plugins;
using MEC;
using StatsSystem.API;
using StatsSystem.ApiFeatures;
using StatsSystem.Migration;
using StatsSystem.Storage;
using EventHandler = StatsSystem.Events.EventHandler;
using Version = System.Version;

namespace StatsSystem;

internal sealed class StatsSystemPlugin : Plugin<Config>
{
    private static IStorageProvider _activeProvider;

    private CoroutineHandle _autoSaveHandle;
    private EventHandler _eventHandler;
    private string _statsDirectory;

    public override string Name => "StatsSystem";

    public override string Description => "Professional player-statistics tracking for SCP:SL servers.";

    public override string Author => "MedveMarci";

    public override Version Version { get; } = new(3, 0, 0, 1);

    public override Version RequiredApiVersion => new(LabApiProperties.CompiledVersion);

    public override bool IsTransparent => true;

    public static StatsSystemPlugin Singleton { get; private set; }

    public static IStatsProvider Stats { get; private set; }

    internal static string StatsDirectory { get; private set; }

    public static void UseStorageProvider(IStorageProvider provider)
    {
        if (provider == null) throw new ArgumentNullException(nameof(provider));
        if (Stats is not StatsRepository repo) return;

        Stats.Save();
        _activeProvider?.Dispose();
        _activeProvider = provider;
        repo.SetStorageProvider(provider);
        Stats.Reload();
        LogManager.Info($"Storage provider switched to {provider.GetType().Name}.");
    }

    public override void Enable()
    {
        Singleton = this;

        string rootDirectory = Path.Combine(PathManager.Configs.FullName, Config.StatsDataFolder);
        _statsDirectory = Config.SeparateByPort ? Path.Combine(rootDirectory, Server.Port.ToString()) : rootDirectory;
        StatsDirectory = _statsDirectory;
        if (!Directory.Exists(_statsDirectory))
        {
            LogManager.Warn($"Stats directory not found — creating '{_statsDirectory}'.");
            Directory.CreateDirectory(_statsDirectory);
            if (Config.SeparateByPort) CopyLegacyFiles(rootDirectory);
        }

        AutoConvertIfNeeded();

        _activeProvider = CreateProvider();
        string defaultId = "player_stats";

        if (Config.StorageProvider == StorageProviderType.Json)
        {
            string jsonPath = Path.Combine(_statsDirectory, "player_stats.json");
            if (!File.Exists(jsonPath)) File.WriteAllText(jsonPath, "{}");
        }

        LogManager.Info($"Stats stored at '{_statsDirectory}' using {Config.StorageProvider} provider.");

        Stats = new StatsRepository(defaultId, _activeProvider);

        string migrateResult = V1Migrator.Repair(Stats.GetAllStatsSnapshot());
        if (!migrateResult.StartsWith("Migration check complete"))
        {
            LogManager.Info("[V1Migrator] Auto-migration applied, saving...");
            Stats.Save();
        }

        _eventHandler = new EventHandler();
        Shutdown.OnQuit += EventHandler.OnQuit;
        CustomHandlersManager.RegisterEventsHandler(_eventHandler);

        int interval = Math.Max(10, Config.AutoSaveIntervalSeconds);
        _autoSaveHandle = Timing.RunCoroutine(AutoSaveCoroutine(interval));

        LogManager.Info($"StatsSystem v{Version} enabled. Auto-save every {interval}s.");
    }

    public override void Disable()
    {
        Timing.KillCoroutines(_autoSaveHandle);
        Shutdown.OnQuit -= EventHandler.OnQuit;
        CustomHandlersManager.UnregisterEventsHandler(_eventHandler);

        Stats?.Save();
        LogManager.Info("Stats saved. StatsSystem disabled.");

        _activeProvider?.Dispose();
        _activeProvider = null;
        Stats = null;
        Singleton = null;
    }

    private void AutoConvertIfNeeded()
    {
        if (Config.StorageProvider == StorageProviderType.Binary)
            foreach (string jsonFile in Directory.GetFiles(_statsDirectory, "*.json"))
            {
                string baseName = Path.GetFileNameWithoutExtension(jsonFile);
                string binPath = Path.Combine(_statsDirectory, baseName + ".bin");
                if (File.Exists(binPath)) continue;

                LogManager.Info($"Auto-converting '{baseName}.json' -> '{baseName}.bin'...");
                IReadOnlyDictionary<string, PlayerStats> data = new JsonStorageProvider(_statsDirectory).Load(baseName);
                new BinaryStorageProvider(_statsDirectory).Save(baseName, data);
                File.Delete(jsonFile);
                string bakPath = jsonFile + ".bak";
                if (File.Exists(bakPath)) File.Delete(bakPath);
                LogManager.Info($"Converted {data.Count} player records, removed old JSON file.");
            }
        else
            foreach (string binFile in Directory.GetFiles(_statsDirectory, "*.bin"))
            {
                string baseName = Path.GetFileNameWithoutExtension(binFile);
                string jsonPath = Path.Combine(_statsDirectory, baseName + ".json");
                if (File.Exists(jsonPath)) continue;

                LogManager.Info($"Auto-converting '{baseName}.bin' -> '{baseName}.json'...");
                IReadOnlyDictionary<string, PlayerStats> data = new BinaryStorageProvider(_statsDirectory).Load(baseName);
                new JsonStorageProvider(_statsDirectory).Save(baseName, data);
                File.Delete(binFile);
                string bakPath = binFile + ".bak";
                if (File.Exists(bakPath)) File.Delete(bakPath);
                LogManager.Info($"Converted {data.Count} player records, removed old Binary file.");
            }
    }

    private void CopyLegacyFiles(string rootDirectory)
    {
        foreach (string file in Directory.GetFiles(rootDirectory))
        {
            string extension = Path.GetExtension(file);
            if (!extension.Equals(".json", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".bin", StringComparison.OrdinalIgnoreCase)) continue;

            string target = Path.Combine(_statsDirectory, Path.GetFileName(file));
            File.Copy(file, target, false);
            LogManager.Info($"Copied legacy stats file '{Path.GetFileName(file)}' into '{_statsDirectory}'.");
        }
    }

    private IStorageProvider CreateProvider()
    {
        return Config.StorageProvider switch
        {
            StorageProviderType.Binary => new BinaryStorageProvider(_statsDirectory),
            _ => new JsonStorageProvider(_statsDirectory)
        };
    }

    private static IEnumerator<float> AutoSaveCoroutine(int intervalSeconds)
    {
        while (true)
        {
            yield return Timing.WaitForSeconds(intervalSeconds);
            if (Stats == null) yield break;
            Task.Run(() => Stats.Save());
            LogManager.Debug("Auto-save triggered.");
        }
    }
}