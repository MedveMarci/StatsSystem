using System.Collections.Generic;
using System.ComponentModel;

namespace StatsSystem;

internal sealed class Config
{
    [Description("Enable verbose debug logging to the server console.")]
    public bool Debug { get; set; } = false;

    [Description("Track total playtime per player (stored as 'TotalPlayTime' duration).")]
    public bool PlaytimeTracking { get; set; } = true;

    [Description("Track total kills per player.")]
    public bool KillsTracking { get; set; } = true;

    [Description("Track total deaths per player.")]
    public bool DeathsTracking { get; set; } = true;

    [Description("Track kills made while the attacker is Class D.")]
    public bool KillsAsClassDTracking { get; set; } = true;

    [Description("Track kills where the victim is Class D.")]
    public bool ClassDKillsTracking { get; set; } = true;

    [Description("Track kills where the victim is an SCP.")]
    public bool ScpKillsTracking { get; set; } = true;

    [Description("Track kills made with the MicroHID.")]
    public bool MicroHidKillsTracking { get; set; } = true;

    [Description("Historical time windows (in days) shown in /getstat and /getleaderboard. E.g. [7, 30, 90].")]
    public List<int> LastDays { get; set; } = [7, 30, 90];

    [Description("Folder (relative to plugin configs path) where stats files are stored.")]
    public string StatsDataFolder { get; set; } = "StatsSystem";

    [Description("Store stats in a separate subfolder per server port (StatsSystem/<port>/), so multiple servers on the same machine and user don't share data. Existing shared files are copied into the port folder on first start.")]
    public bool SeparateByPort { get; set; } = true;

    [Description("How often (in seconds) stats are automatically saved to disk. Minimum: 10.")]
    public int AutoSaveIntervalSeconds { get; set; } = 60;

    [Description("Storage backend: Json (default, human-readable, v1 compatible) or Binary (smaller, faster, not human-readable). Switching formats auto-converts existing files on the next server start.")]
    public StorageProviderType StorageProvider { get; set; } = StorageProviderType.Json;
}

public enum StorageProviderType
{
    Json,
    Binary
}