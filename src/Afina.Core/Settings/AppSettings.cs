using Afina.Core.Platform;

namespace Afina.Core.Settings;

public sealed class AppSettings
{
    /// <summary>Process names (without .exe) the Game Mode closes.</summary>
    public List<string> GameModeCloseApps { get; set; } = [];
    public bool GameModeReopen { get; set; } = true;
    public bool GameModeTimer { get; set; } = true;
    public DateTime? RestorePointAt { get; set; }

    public static AppSettings Load() => JsonFile.Load<AppSettings>(AppPaths.Settings);
    public void Save() => JsonFile.Save(AppPaths.Settings, this);
}
