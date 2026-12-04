using System.Diagnostics;
using System.Text;

namespace WindowPortal;

/// <summary>
/// Builds privacy-safe environment diagnostics (no window titles, no user
/// names, no local file paths) and opens official PierceView URLs in the
/// user's default browser.
/// </summary>
internal static class FeedbackHelper
{
    private const string OfficialRepositoryPrefix =
        "https://github.com/Nixz0824/PierceView";

    internal const string NewIssueBaseUrl =
        "https://github.com/Nixz0824/PierceView/issues/new";

    internal static string BuildSanitizedDiagnostics(
        string version,
        string backendStatus,
        UserSettings settings)
    {
        var screenCount = Screen.AllScreens.Length;
        var primary = Screen.PrimaryScreen?.Bounds ?? SystemInformation.VirtualScreen;
        var virtualBounds = SystemInformation.VirtualScreen;
        var builder = new StringBuilder();
        builder.AppendLine($"PierceView Version: {version}");
        builder.AppendLine($"OS: {Environment.OSVersion.VersionString} ({(Environment.Is64BitOperatingSystem ? "x64" : "x86")})");
        builder.AppendLine($"Renderer Backend: {backendStatus}");
        builder.AppendLine($"Monitors: {screenCount} (Primary {primary.Width}x{primary.Height}, Virtual {virtualBounds.Width}x{virtualBounds.Height})");
        builder.AppendLine($"Portal Settings: {settings.RectangleWidth}x{settings.RectangleHeight}, Feather={settings.FeatherWidth}px, Hotkey={HotkeyCatalog.FormatVirtualKey(settings.HotkeyVirtualKey)}, Mode={settings.ActivationMode}, GameSafety={settings.GameSafetyMode}");
        return builder.ToString().TrimEnd();
    }

    internal static string BuildFeedbackIssueUrl(
        string version,
        string backendStatus,
        UserSettings settings,
        string language)
    {
        var diagnostics = BuildSanitizedDiagnostics(version, backendStatus, settings);
        var isEnglish = Localizer.NormalizeLanguage(language) == Localizer.English;
        var title = isEnglish
            ? $"[Feedback] PierceView {version}"
            : $"[问题反馈] 寸镜 PierceView {version}";
        var body = isEnglish
            ? $"### Environment (auto-filled, sanitized)\n```\n{diagnostics}\n```\n\n### Issue or suggestion\n(Please describe steps to reproduce or your suggestion. Do not attach private screenshots.)\n"
            : $"### 运行环境（已自动脱敏）\n```\n{diagnostics}\n```\n\n### 问题描述或优化建议\n（请填写复现步骤、涉及的应用类型或建议；请勿上传包含私人信息的截图。）\n";
        return $"{NewIssueBaseUrl}?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";
    }

    internal static bool TryOpenStartupFolder()
    {
        try
        {
            var startupDirectory = Environment.GetFolderPath(
                Environment.SpecialFolder.Startup);
            if (string.IsNullOrWhiteSpace(startupDirectory) ||
                !Directory.Exists(startupDirectory))
            {
                return false;
            }

            _ = Process.Start(new ProcessStartInfo(startupDirectory)
            {
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static bool TryOpenOfficialUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            !url.StartsWith(OfficialRepositoryPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            _ = Process.Start(new ProcessStartInfo(url)
            {
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
