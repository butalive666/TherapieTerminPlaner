using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    internal sealed record AppRelease(Version Version, string Tag, string Notes, string AssetName, long AssetId, long Size, string Digest);
    internal sealed record ReleaseHistoryEntry(string Tag, string Title, string Notes, DateTimeOffset? PublishedAt);

    internal sealed class ReleaseUpdater
    {
        private const long MaximumAssetSize = 512L * 1024 * 1024;
        private static readonly HttpClient Client = new(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        private readonly Uri _repositoryApi;
        private readonly Uri _repositoryPage;
        private readonly string? _token;

        internal static Version InstalledVersion { get; } = typeof(ReleaseUpdater).Assembly.GetName().Version!;
        internal static bool SupportsInstallation =>
            string.Equals(BuildSetting("PortableUpdatesEnabled"), "true", StringComparison.OrdinalIgnoreCase);

        internal ReleaseUpdater(bool privateChannel)
        {
            string channel = privateChannel ? "Private" : "Public";
            string repositoryVariable = $"TTP_UPDATE_{channel.ToUpperInvariant()}_REPO";
            string? repository = ReadLocalSetting(repositoryVariable) ?? BuildSetting($"{channel}UpdateRepository")?.Trim();
            if (string.IsNullOrEmpty(repository))
            {
                throw new InvalidOperationException(privateChannel
                    ? $"Das private Update-Repository fehlt. Trage bei {repositoryVariable} den Wert Eigentümer/Repository ein."
                    : "Der öffentliche Update-Kanal ist noch nicht eingerichtet.");
            }

            if (!Regex.IsMatch(repository, @"\A[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+\z") ||
                repository.EndsWith("/.") || repository.EndsWith("/.."))
            {
                throw new InvalidOperationException("Gib das Update-Repository als Eigentümer/Repository an.");
            }

            _repositoryApi = new Uri($"https://api.github.com/repos/{repository}/");
            _repositoryPage = new Uri($"https://github.com/{repository}/");
            if (privateChannel)
            {
                _token = ReadLocalSetting("TTP_UPDATE_GITHUB_TOKEN");
                if (string.IsNullOrEmpty(_token) || !Regex.IsMatch(_token, @"\A[A-Za-z0-9_]+\z"))
                {
                    throw new InvalidOperationException("Für den privaten Update-Kanal fehlt ein gültiger GitHub-Token in TTP_UPDATE_GITHUB_TOKEN.");
                }
            }
        }

        internal async Task<AppRelease?> CheckAsync(CancellationToken cancellationToken)
        {
            using HttpRequestMessage request = CreateApiRequest("releases/latest", "application/vnd.github+json");
            using HttpResponseMessage response = await Client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            EnsureGitHubSuccess(response);

            using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
            return ReadRelease(document.RootElement, InstalledVersion, RuntimeInformation.ProcessArchitecture);
        }

        internal async Task<IReadOnlyList<ReleaseHistoryEntry>> LoadHistoryAsync(CancellationToken cancellationToken)
        {
            const int pageSize = 100;
            List<ReleaseHistoryEntry> releases = new();
            for (int page = 1; ; page++)
            {
                using HttpRequestMessage request = CreateApiRequest($"releases?per_page={pageSize}&page={page}", "application/vnd.github+json");
                using HttpResponseMessage response = await Client.SendAsync(request, cancellationToken).ConfigureAwait(false);
                EnsureGitHubSuccess(response);

                using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using JsonDocument document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
                releases.AddRange(ReadHistoryPage(document.RootElement));
                if (document.RootElement.GetArrayLength() < pageSize) break;
            }

            return releases.OrderByDescending(release => release.PublishedAt).ToArray();
        }

        internal static IEnumerable<ReleaseHistoryEntry> ReadHistoryPage(JsonElement releases)
        {
            foreach (JsonElement release in releases.EnumerateArray())
            {
                if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) continue;
                string? tag = ReadString(release, "tag_name");
                if (string.IsNullOrWhiteSpace(tag)) continue;
                string? title = ReadString(release, "name");
                DateTimeOffset? publishedAt = release.TryGetProperty("published_at", out JsonElement date) &&
                    date.ValueKind == JsonValueKind.String && date.TryGetDateTimeOffset(out DateTimeOffset published) ? published : null;
                yield return new ReleaseHistoryEntry(tag, string.IsNullOrWhiteSpace(title) ? tag : title,
                    ReadString(release, "body") ?? "", publishedAt);
            }

            static string? ReadString(JsonElement release, string field) =>
                release.TryGetProperty(field, out JsonElement value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString() : null;
        }

        internal static AppRelease? ReadRelease(JsonElement release, Version installed, Architecture architecture)
        {
            if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean())
            {
                return null;
            }

            string? tag = release.GetProperty("tag_name").GetString();
            if (tag == null || !Regex.IsMatch(tag, @"\Av?[0-9]+\.[0-9]+\.[0-9]+\z") ||
                !Version.TryParse(tag.TrimStart('v'), out Version? version))
            {
                throw new InvalidDataException("Der GitHub-Release benötigt einen Versions-Tag wie v1.2.3.");
            }

            if (version <= new Version(installed.Major, installed.Minor, Math.Max(0, installed.Build)))
            {
                return null;
            }

            string assetName = $"TherapieTerminPlaner-win-{architecture.ToString().ToLowerInvariant()}.exe";
            foreach (JsonElement asset in release.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != assetName || asset.GetProperty("state").GetString() != "uploaded")
                {
                    continue;
                }

                long id = asset.GetProperty("id").GetInt64();
                long size = asset.GetProperty("size").GetInt64();
                string? digest = asset.TryGetProperty("digest", out JsonElement value) ? value.GetString() : null;
                if (id <= 0 || size <= 0 || size > MaximumAssetSize ||
                    digest == null || !Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z"))
                {
                    throw new InvalidDataException("GitHub meldet eine ungültige Paketgröße oder keinen gültigen SHA-256-Prüfwert.");
                }

                string? notes = release.TryGetProperty("body", out JsonElement body) ? body.GetString() : null;
                return new AppRelease(version, tag, notes ?? "", assetName, id, size, digest["sha256:".Length..]);
            }

            throw new InvalidDataException($"Der GitHub-Release enthält keine Datei namens {assetName}.");
        }

        internal async Task DownloadAsync(AppRelease release, string destination, CancellationToken cancellationToken)
        {
            using HttpRequestMessage request = _token == null
                ? new HttpRequestMessage(HttpMethod.Get, new Uri(_repositoryPage, $"releases/download/{release.Tag}/{release.AssetName}"))
                : CreateApiRequest($"releases/assets/{release.AssetId}", "application/octet-stream");
            using HttpResponseMessage response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Found)
            {
                Uri? location = response.Headers.Location;
                if (location == null || !location.IsAbsoluteUri || location.Scheme != Uri.UriSchemeHttps ||
                    !location.IsDefaultPort || location.UserInfo.Length != 0 ||
                    location.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com"))
                {
                    throw new InvalidDataException("GitHub hat keine gültige Download-Adresse geliefert.");
                }

                using HttpResponseMessage download = await Client.GetAsync(location, HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false);
                if (!download.IsSuccessStatusCode)
                {
                    throw new IOException($"Der GitHub-Download ist fehlgeschlagen (HTTP {(int)download.StatusCode}).");
                }
                await SaveDownloadAsync(download, release, destination, cancellationToken).ConfigureAwait(false);
                return;
            }

            EnsureGitHubSuccess(response);
            await SaveDownloadAsync(response, release, destination, cancellationToken).ConfigureAwait(false);
        }

        private static async Task SaveDownloadAsync(HttpResponseMessage response, AppRelease release, string destination,
            CancellationToken cancellationToken)
        {
            await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using FileStream output = new(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[81920];
            long total = 0;
            int count;
            while ((count = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) != 0)
            {
                total += count;
                if (total > release.Size)
                {
                    throw new InvalidDataException("Der Download ist größer als von GitHub angegeben.");
                }
                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            }

            if (total != release.Size || !string.Equals(Convert.ToHexString(hash.GetHashAndReset()), release.Digest,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Die heruntergeladene Datei stimmt nicht mit dem GitHub-Release überein.");
            }
        }

        private HttpRequestMessage CreateApiRequest(string relativePath, string accept)
        {
            HttpRequestMessage request = new(HttpMethod.Get, new Uri(_repositoryApi, relativePath));
            request.Headers.UserAgent.ParseAdd("TherapieTerminPlaner-Updater");
            request.Headers.Accept.ParseAdd(accept);
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            if (_token != null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            }
            return request;
        }

        private static void EnsureGitHubSuccess(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode) return;
            throw new IOException(response.StatusCode switch
            {
                HttpStatusCode.NotFound => "GitHub hat keinen veröffentlichten Release gefunden. Prüfe Repository und Zugriffsrechte.",
                HttpStatusCode.Unauthorized => "GitHub hat den Update-Token abgelehnt.",
                HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests =>
                    "GitHub verweigert den Zugriff oder hat das Anfragelimit erreicht.",
                _ => $"Die GitHub-Anfrage ist fehlgeschlagen (HTTP {(int)response.StatusCode})."
            });
        }

        private static string? ReadLocalSetting(string key)
        {
            string? value = Environment.GetEnvironmentVariable(key)?.Trim();
            if (!string.IsNullOrEmpty(value)) return value;

            value = Environment.GetEnvironmentVariable(key, EnvironmentVariableTarget.User)?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static string? BuildSetting(string key) => typeof(ReleaseUpdater).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(attribute => attribute.Key == key)?.Value;
    }
}
