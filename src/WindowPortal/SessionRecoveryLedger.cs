using System.Text.Json;

namespace WindowPortal;

/// <summary>
/// Persists minimal metadata for windows temporarily modified during an active
/// portal session so a subsequent launch can restore orphaned regions, topmost
/// state, or WS_EX_NOACTIVATE flags if the previous process was force-killed.
/// </summary>
internal static class SessionRecoveryLedger
{
    private static readonly object Sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    private static string DefaultPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PierceView",
            "active-session.json");

    internal sealed record GuardedSourceEntry(
        long Handle,
        uint ProcessId,
        long OriginalExtendedStyle);

    internal sealed record ActiveSessionRecord(
        int OwnerProcessId,
        long HostHandle,
        uint HostProcessId,
        bool HostTopmostApplied,
        bool HostRegionApplied,
        GuardedSourceEntry[] Sources);

    internal static void WriteActiveSession(
        ActiveSessionRecord record,
        string? path = null)
    {
        var targetPath = path ?? DefaultPath;
        lock (Sync)
        {
            try
            {
                var directory = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var tempPath = $"{targetPath}.tmp";
                File.WriteAllText(
                    tempPath,
                    JsonSerializer.Serialize(record, JsonOptions));
                File.Move(tempPath, targetPath, overwrite: true);
            }
            catch
            {
                // Best-effort crash recovery ledger; never fail an active session.
            }
        }
    }

    internal static void ClearActiveSession(string? path = null)
    {
        var targetPath = path ?? DefaultPath;
        lock (Sync)
        {
            TryDeleteFile(targetPath);
            TryDeleteFile($"{targetPath}.tmp");
        }
    }

    internal static int RecoverOrphanedSessionIfAny(string? path = null)
    {
        var targetPath = path ?? DefaultPath;
        ActiveSessionRecord? record;
        lock (Sync)
        {
            if (!File.Exists(targetPath))
            {
                return 0;
            }

            try
            {
                var json = File.ReadAllText(targetPath);
                record = JsonSerializer.Deserialize<ActiveSessionRecord>(json);
            }
            catch
            {
                TryDeleteFile(targetPath);
                return 0;
            }
        }

        if (record is null)
        {
            ClearActiveSession(targetPath);
            return 0;
        }

        var restoredCount = 0;
        if (record.HostHandle != 0)
        {
            var host = new nint(record.HostHandle);
            if (IsSameWindow(host, record.HostProcessId))
            {
                if (record.HostRegionApplied)
                {
                    _ = NativeMethods.SetWindowRgn(host, nint.Zero, redraw: true);
                    restoredCount++;
                }

                if (record.HostTopmostApplied)
                {
                    _ = NativeMethods.SetWindowPos(
                        host,
                        NativeMethods.HwndNoTopMost,
                        0,
                        0,
                        0,
                        0,
                        NativeMethods.SwpNoMove |
                        NativeMethods.SwpNoSize |
                        NativeMethods.SwpNoActivate |
                        NativeMethods.SwpNoOwnerZOrder);
                    restoredCount++;
                }
            }
        }

        if (record.Sources is not null)
        {
            foreach (var entry in record.Sources)
            {
                var source = new nint(entry.Handle);
                if (!IsSameWindow(source, entry.ProcessId))
                {
                    continue;
                }

                _ = NativeMethods.SetWindowLongPtr(
                    source,
                    NativeMethods.GwlExStyle,
                    new nint(entry.OriginalExtendedStyle));
                _ = NativeMethods.SetWindowPos(
                    source,
                    nint.Zero,
                    0,
                    0,
                    0,
                    0,
                    NativeMethods.SwpNoMove |
                    NativeMethods.SwpNoSize |
                    NativeMethods.SwpNoZOrder |
                    NativeMethods.SwpNoActivate |
                    NativeMethods.SwpFrameChanged);
                restoredCount++;
            }
        }

        ClearActiveSession(targetPath);
        return restoredCount;
    }

    private static bool IsSameWindow(nint window, uint expectedProcessId)
    {
        if (window == nint.Zero || expectedProcessId == 0 || !NativeMethods.IsWindow(window))
        {
            return false;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var actualProcessId);
        return actualProcessId == expectedProcessId;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore cleanup failure.
        }
    }
}
