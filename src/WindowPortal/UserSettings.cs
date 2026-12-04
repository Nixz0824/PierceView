using System.Text.Json;

namespace WindowPortal;

internal static class HotkeyCatalog
{
    internal readonly record struct HotkeyChoice(
        int VirtualKey,
        string ChineseLabel,
        string EnglishLabel);

    internal static IReadOnlyList<HotkeyChoice> Presets { get; } =
    [
        new(NativeMethods.VkF8, "F8（默认）", "F8 (Default)"),
        new(NativeMethods.VkF7, "F7", "F7"),
        new(NativeMethods.VkF9, "F9", "F9"),
        new(NativeMethods.VkF6, "F6", "F6"),
        new(NativeMethods.VkF10, "F10", "F10"),
        new(NativeMethods.VkXButton1, "鼠标后退侧键 (X1)", "Mouse Side Button 1 (X1)"),
        new(NativeMethods.VkXButton2, "鼠标前进侧键 (X2)", "Mouse Side Button 2 (X2)"),
        new(NativeMethods.VkCapsLock, "CapsLock", "CapsLock"),
        new(NativeMethods.VkInsert, "Insert", "Insert"),
        new(NativeMethods.VkPause, "Pause / Break", "Pause / Break"),
        new(NativeMethods.VkScroll, "ScrollLock", "ScrollLock"),
    ];

    internal static bool IsSupportedVirtualKey(int virtualKey) =>
        virtualKey is >= 0x04 and <= 0xFE &&
        virtualKey is not NativeMethods.VkLButton and not NativeMethods.VkRButton;

    internal static string FormatVirtualKey(int virtualKey, string? language = null)
    {
        var english = Localizer.NormalizeLanguage(language) == Localizer.English;
        foreach (var preset in Presets)
        {
            if (preset.VirtualKey == virtualKey)
            {
                return english ? preset.EnglishLabel : preset.ChineseLabel;
            }
        }

        if (virtualKey == NativeMethods.VkXButton1)
        {
            return english ? "Mouse X1" : "鼠标侧键 X1";
        }

        if (virtualKey == NativeMethods.VkXButton2)
        {
            return english ? "Mouse X2" : "鼠标侧键 X2";
        }

        var key = (Keys)virtualKey;
        return key.ToString();
    }
}

internal sealed record UserSettings(
    int Radius,
    string Language,
    string? PortalMode = null,
    int RectangleWidth = 420,
    int RectangleHeight = 280,
    int FeatherWidth = 24,
    int HotkeyVirtualKey = NativeMethods.VkF8,
    string? ActivationMode = null,
    bool ShowReadyNotification = true,
    bool CheckUpdatesOnStartup = true,
    string? IgnoredUpdateVersion = null,
    string? GameSafetyMode = null)
{
    internal const string CircleMode = "circle";
    internal const string RectangleMode = "rectangle";
    internal const string HoldActivationMode = "hold";
    internal const string ToggleActivationMode = "toggle";
    internal const int DefaultRadius = 180;
    internal const int MinimumRadius = 64;
    internal const int MaximumRadius = 400;
    internal const int DefaultRectangleWidth = 420;
    internal const int DefaultRectangleHeight = 280;
    internal const int MinimumRectangleWidth = 160;
    internal const int MaximumRectangleWidth = 1000;
    internal const int MinimumRectangleHeight = 120;
    internal const int MaximumRectangleHeight = 800;
    internal const int DefaultFeatherWidth = 24;
    internal const int MinimumFeatherWidth = 0;
    internal const int MaximumFeatherWidth = 80;

    internal static UserSettings CreateDefault() =>
        new(
            DefaultRadius,
            Localizer.DefaultLanguage,
            RectangleMode,
            DefaultRectangleWidth,
            DefaultRectangleHeight,
            DefaultFeatherWidth,
            NativeMethods.VkF8,
            HoldActivationMode,
            ShowReadyNotification: true,
            CheckUpdatesOnStartup: true,
            IgnoredUpdateVersion: string.Empty,
            GameSafetyMode: GameSafetyGuard.AutoExitMode);

    internal UserSettings Normalize() =>
        this with
        {
            Radius = Math.Clamp(Radius, MinimumRadius, MaximumRadius),
            Language = Localizer.NormalizeLanguage(Language),
            PortalMode = NormalizePortalMode(PortalMode),
            RectangleWidth = NormalizeRectangleDimension(
                RectangleWidth,
                DefaultRectangleWidth,
                MinimumRectangleWidth,
                MaximumRectangleWidth),
            RectangleHeight = NormalizeRectangleDimension(
                RectangleHeight,
                DefaultRectangleHeight,
                MinimumRectangleHeight,
                MaximumRectangleHeight),
            FeatherWidth = NormalizeFeatherWidth(
                FeatherWidth,
                RectangleWidth,
                RectangleHeight),
            HotkeyVirtualKey = NormalizeHotkey(HotkeyVirtualKey),
            ActivationMode = NormalizeActivationMode(ActivationMode),
            IgnoredUpdateVersion = (IgnoredUpdateVersion ?? string.Empty).Trim(),
            GameSafetyMode = GameSafetyGuard.NormalizeMode(GameSafetyMode),
        };

    internal PortalGeometry CreateGeometry() =>
        string.Equals(PortalMode, RectangleMode, StringComparison.OrdinalIgnoreCase)
            ? PortalGeometry.Rectangle(RectangleWidth, RectangleHeight, FeatherWidth)
            : PortalGeometry.Circle(
                checked(Radius + FeatherWidth),
                FeatherWidth);

    /// <summary>
    /// Creates the active 2.3 multilayer rectangular geometry without discarding
    /// custom width, height, or feather settings when loading legacy profiles.
    /// </summary>
    internal PortalGeometry CreateMultilayerGeometry()
    {
        var normalized = Normalize();
        return PortalGeometry.Rectangle(
            normalized.RectangleWidth,
            normalized.RectangleHeight,
            normalized.FeatherWidth);
    }

    private static string NormalizePortalMode(string? mode) =>
        string.Equals(mode, RectangleMode, StringComparison.OrdinalIgnoreCase)
            ? RectangleMode
            : CircleMode;

    private static int NormalizeHotkey(int virtualKey) =>
        HotkeyCatalog.IsSupportedVirtualKey(virtualKey)
            ? virtualKey
            : NativeMethods.VkF8;

    private static string NormalizeActivationMode(string? mode) =>
        string.Equals(mode, ToggleActivationMode, StringComparison.OrdinalIgnoreCase)
            ? ToggleActivationMode
            : HoldActivationMode;

    private static int NormalizeRectangleDimension(
        int value,
        int defaultValue,
        int minimum,
        int maximum) =>
        value == 0 ? defaultValue : Math.Clamp(value, minimum, maximum);

    private static int NormalizeFeatherWidth(int value, int width, int height)
    {
        var normalizedWidth = NormalizeRectangleDimension(
            width,
            DefaultRectangleWidth,
            MinimumRectangleWidth,
            MaximumRectangleWidth);
        var normalizedHeight = NormalizeRectangleDimension(
            height,
            DefaultRectangleHeight,
            MinimumRectangleHeight,
            MaximumRectangleHeight);
        var geometryLimit = Math.Min(
            (normalizedWidth - 1) / 2,
            (normalizedHeight - 1) / 2);
        return Math.Clamp(
            value,
            MinimumFeatherWidth,
            Math.Min(MaximumFeatherWidth, geometryLimit));
    }
}

internal sealed class UserSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _path;

    internal UserSettingsStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PierceView",
            "settings.json");
    }

    internal bool Exists => File.Exists(_path);

    internal string PathForDiagnostics => _path;

    internal UserSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return UserSettings.CreateDefault();
            }

            var json = File.ReadAllText(_path);
            return (JsonSerializer.Deserialize<UserSettings>(json) ??
                    UserSettings.CreateDefault())
                .Normalize();
        }
        catch
        {
            return UserSettings.CreateDefault();
        }
    }

    internal void Save(UserSettings settings)
    {
        var normalized = settings.Normalize();
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{_path}.tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(normalized, JsonOptions));
        File.Move(temporaryPath, _path, overwrite: true);
    }
}
