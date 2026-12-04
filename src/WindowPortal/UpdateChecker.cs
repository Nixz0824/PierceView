using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace WindowPortal;

internal sealed record ReleaseInfo(
    string TagName,
    string NormalizedVersion,
    string ReleaseUrl,
    string ReleaseNotes,
    DateTimeOffset? PublishedAt);

internal sealed record UpdateCheckResult(
    bool Succeeded,
    bool UpdateAvailable,
    ReleaseInfo? LatestRelease,
    string? ErrorMessage);

/// <summary>
/// Read-only update checker restricted to the official PierceView GitHub
/// Releases API endpoint. Performs zero telemetry, zero POST uploads, and
/// never downloads or executes remote binaries.
/// </summary>
internal static class UpdateChecker
{
    internal const string LatestReleaseApiUrl =
        "https://api.github.com/repos/Nixz0824/PierceView/releases/latest";

    internal const string ReleasesPageUrl =
        "https://github.com/Nixz0824/PierceView/releases/latest";

    private static readonly HttpClient ReadOnlyClient = CreateReadOnlyClient();

    internal static async Task<UpdateCheckResult> CheckLatestReleaseAsync(
        string currentVersion,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await ReadOnlyClient
                .GetAsync(LatestReleaseApiUrl, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    Succeeded: false,
                    UpdateAvailable: false,
                    LatestRelease: null,
                    ErrorMessage: $"HTTP {(int)response.StatusCode}");
            }

            var json = await response.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!TryParseLatestReleaseJson(json, out var release) || release is null)
            {
                return new UpdateCheckResult(
                    Succeeded: false,
                    UpdateAvailable: false,
                    LatestRelease: null,
                    ErrorMessage: "Invalid release metadata.");
            }

            var updateAvailable = IsNewerVersion(
                currentVersion,
                release.NormalizedVersion);
            return new UpdateCheckResult(
                Succeeded: true,
                UpdateAvailable: updateAvailable,
                LatestRelease: release,
                ErrorMessage: null);
        }
        catch (OperationCanceledException)
        {
            return new UpdateCheckResult(
                Succeeded: false,
                UpdateAvailable: false,
                LatestRelease: null,
                ErrorMessage: "Request timed out.");
        }
        catch (Exception exception)
        {
            return new UpdateCheckResult(
                Succeeded: false,
                UpdateAvailable: false,
                LatestRelease: null,
                ErrorMessage: exception.Message);
        }
    }

    internal static bool TryParseLatestReleaseJson(
        string json,
        out ReleaseInfo? release)
    {
        release = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var tagName = root.TryGetProperty("tag_name", out var tagProp)
                ? tagProp.GetString()?.Trim() ?? string.Empty
                : string.Empty;
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return false;
            }

            var htmlUrl = root.TryGetProperty("html_url", out var urlProp)
                ? urlProp.GetString()?.Trim() ?? ReleasesPageUrl
                : ReleasesPageUrl;
            if (!htmlUrl.StartsWith(
                    "https://github.com/Nixz0824/PierceView",
                    StringComparison.OrdinalIgnoreCase))
            {
                htmlUrl = ReleasesPageUrl;
            }

            var body = root.TryGetProperty("body", out var bodyProp)
                ? bodyProp.GetString()?.Trim() ?? string.Empty
                : string.Empty;
            DateTimeOffset? publishedAt = null;
            if (root.TryGetProperty("published_at", out var pubProp) &&
                pubProp.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(pubProp.GetString(), out var parsedDate))
            {
                publishedAt = parsedDate;
            }

            release = new ReleaseInfo(
                tagName,
                NormalizeVersionTag(tagName),
                htmlUrl,
                TruncateNotes(body, 600),
                publishedAt);
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static string NormalizeVersionTag(string? versionText)
    {
        if (string.IsNullOrWhiteSpace(versionText))
        {
            return "0.0.0";
        }

        var trimmed = versionText.Trim();
        if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[1..];
        }

        var buildMetadataIndex = trimmed.IndexOf('+');
        if (buildMetadataIndex >= 0)
        {
            trimmed = trimmed[..buildMetadataIndex];
        }

        return trimmed;
    }

    internal static bool IsNewerVersion(
        string? currentVersion,
        string? candidateVersion)
    {
        var current = ParseSemanticVersion(currentVersion);
        var candidate = ParseSemanticVersion(candidateVersion);
        var coreComparison = candidate.Core.CompareTo(current.Core);
        if (coreComparison != 0)
        {
            return coreComparison > 0;
        }

        // Stable release is newer than a prerelease of the same core version.
        if (current.IsPrerelease && !candidate.IsPrerelease)
        {
            return true;
        }

        if (!current.IsPrerelease && candidate.IsPrerelease)
        {
            return false;
        }

        return string.Compare(
            candidate.Prerelease,
            current.Prerelease,
            StringComparison.OrdinalIgnoreCase) > 0;
    }

    private static (Version Core, bool IsPrerelease, string Prerelease) ParseSemanticVersion(
        string? raw)
    {
        var normalized = NormalizeVersionTag(raw);
        var dashIndex = normalized.IndexOf('-');
        var corePart = dashIndex >= 0 ? normalized[..dashIndex] : normalized;
        var prereleasePart = dashIndex >= 0 ? normalized[(dashIndex + 1)..] : string.Empty;

        var segments = corePart.Split('.');
        var major = segments.Length > 0 && int.TryParse(segments[0], out var m) ? m : 0;
        var minor = segments.Length > 1 && int.TryParse(segments[1], out var n) ? n : 0;
        var patch = segments.Length > 2 && int.TryParse(segments[2], out var p) ? p : 0;
        return (new Version(major, minor, patch), dashIndex >= 0, prereleasePart);
    }

    private static string TruncateNotes(string notes, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return string.Empty;
        }

        var normalized = notes.Replace("\r\n", "\n").Trim();
        if (normalized.Length <= maxLength)
        {
            return normalized;
        }

        return normalized[..maxLength].TrimEnd() + "…";
    }

    private static HttpClient CreateReadOnlyClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("PierceView", Program.GetProductVersion()));
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }
}
