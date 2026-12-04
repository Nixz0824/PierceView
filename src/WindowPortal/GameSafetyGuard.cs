using System.Diagnostics;

namespace WindowPortal;

internal enum GameSafetyThreatKind
{
    None,
    ResidentAntiCheat,
    ActiveAntiCheatOrGame,
    D3DFullScreen,
}

internal readonly record struct GameSafetyDetection(
    GameSafetyThreatKind Kind,
    string SourceName)
{
    internal static GameSafetyDetection None { get; } =
        new(GameSafetyThreatKind.None, string.Empty);

    internal bool HasThreat => Kind != GameSafetyThreatKind.None;

    internal bool RequiresActiveAvoidance =>
        Kind is GameSafetyThreatKind.ActiveAntiCheatOrGame or
            GameSafetyThreatKind.D3DFullScreen;
}

/// <summary>
/// Non-invasive game &amp; anti-cheat safety detector. Reads only public OS
/// notification state (SHQueryUserNotificationState) and public process names
/// without opening target handles, injecting code, or touching process memory.
/// </summary>
internal static class GameSafetyGuard
{
    internal const string AutoExitMode = "auto-exit";
    internal const string AutoPauseMode = "auto-pause";
    internal const string NotifyOnlyMode = "notify-only";

    // On-demand anti-cheat services and game processes that indicate an active
    // game or anti-cheat session where PierceView should immediately step aside.
    private static readonly HashSet<string> ActiveAntiCheatAndGameProcesses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "EasyAntiCheat",
            "EasyAntiCheat_EOS",
            "BEService",
            "BEDaisy",
            "SGuard64",
            "SGuardSvc64",
            "ACE-Tray",
            "GameGuard",
            "RiotClientServices",
            "LeagueClient",
            "LeagueClientUx",
            "League of Legends",
            "VALORANT",
            "VALORANT-Win64-Shipping",
            "cs2",
            "csgo",
            "TslGame",
            "r5apex",
            "DeltaForceClient-Win64-Shipping",
            "NarakaBladepoint",
            "GenshinImpact",
            "YuanShen",
            "StarRail",
            "ZenlessZoneZero",
            "Client-Win64-Shipping",
            "b1-Win64-Shipping",
            "Overwatch",
            "dota2",
            "GTA5",
            "PlayGTAV",
            "Cyberpunk2077",
            "eldenring",
            "MonsterHunterWilds",
            "FortniteClient-Win64-Shipping",
            "RainbowSix",
            "EscapeFromTarkov",
        };

    // Always-resident kernel anti-cheat tray/services (e.g. Vanguard) that stay
    // loaded even during everyday office work. We warn once rather than locking
    // users out of PierceView when no game is actually running.
    private static readonly HashSet<string> ResidentAntiCheatProcesses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "vgc",
            "vgtray",
            "faceitservice",
            "faceitclient",
        };

    internal static string NormalizeMode(string? mode)
    {
        if (string.Equals(mode, AutoPauseMode, StringComparison.OrdinalIgnoreCase))
        {
            return AutoPauseMode;
        }

        if (string.Equals(mode, NotifyOnlyMode, StringComparison.OrdinalIgnoreCase))
        {
            return NotifyOnlyMode;
        }

        return AutoExitMode;
    }

    internal static GameSafetyDetection EvaluateEnvironment()
    {
        var isFullScreen = NativeMethods.IsRunningD3DFullScreen();
        string[] processNames;
        try
        {
            var processes = Process.GetProcesses();
            processNames = new string[processes.Length];
            for (var index = 0; index < processes.Length; index++)
            {
                try
                {
                    processNames[index] = processes[index].ProcessName;
                }
                catch
                {
                    processNames[index] = string.Empty;
                }
                finally
                {
                    processes[index].Dispose();
                }
            }
        }
        catch
        {
            processNames = [];
        }

        return EvaluateSnapshot(processNames, isFullScreen);
    }

    internal static GameSafetyDetection EvaluateWindow(nint window)
    {
        if (NativeMethods.IsRunningD3DFullScreen())
        {
            return new GameSafetyDetection(
                GameSafetyThreatKind.D3DFullScreen,
                "Direct3D Fullscreen");
        }

        if (window == nint.Zero || !NativeMethods.IsWindow(window))
        {
            return GameSafetyDetection.None;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0 || processId == Environment.ProcessId)
        {
            return GameSafetyDetection.None;
        }

        try
        {
            using var process = Process.GetProcessById(checked((int)processId));
            return EvaluateSnapshot([process.ProcessName], isD3DFullScreen: false);
        }
        catch
        {
            return GameSafetyDetection.None;
        }
    }

    internal static GameSafetyDetection EvaluateSnapshot(
        IEnumerable<string> processNames,
        bool isD3DFullScreen)
    {
        string? residentMatch = null;
        foreach (var rawName in processNames)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                continue;
            }

            var name = rawName.Trim();
            if (ActiveAntiCheatAndGameProcesses.Contains(name))
            {
                return new GameSafetyDetection(
                    GameSafetyThreatKind.ActiveAntiCheatOrGame,
                    name);
            }

            if (residentMatch is null && ResidentAntiCheatProcesses.Contains(name))
            {
                residentMatch = name;
            }
        }

        if (isD3DFullScreen)
        {
            return new GameSafetyDetection(
                GameSafetyThreatKind.D3DFullScreen,
                "Direct3D Fullscreen");
        }

        if (residentMatch is not null)
        {
            return new GameSafetyDetection(
                GameSafetyThreatKind.ResidentAntiCheat,
                residentMatch);
        }

        return GameSafetyDetection.None;
    }
}
