using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    internal sealed record AppRelease(Version Version, UpdateTarget Target, long AssetId, long Size, string Digest, string Notes)
    {
        internal string FileName => Target.FileName(Version);
    }

    internal sealed record UpdateCheckResult(Version? LatestVersion, AppRelease? Release);

    internal sealed class ReleaseUpdater
    {
        private const int PageSize = 100;
        private static readonly HttpClient Client = new(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        private readonly Uri _repositoryApi;
        private readonly string? _token;
        private readonly HttpClient _client;

        internal ReleaseUpdater(string repository, string? token = null, HttpClient? client = null)
        {
            if (!Regex.IsMatch(repository, @"\A[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+\z") ||
                repository.EndsWith("/.") || repository.EndsWith("/.."))
            {
                throw new InvalidOperationException("Gib das Update-Repository als Eigentümer/Repository an.");
            }

            if (token != null && !Regex.IsMatch(token, @"\A[A-Za-z0-9_]+\z"))
                throw new InvalidOperationException("Der GitHub-Token in TTP_UPDATE_GITHUB_TOKEN hat ein ungültiges Format.");

            _repositoryApi = new Uri($"https://api.github.com/repos/{repository}/");
            _token = token;
            _client = client ?? Client;
        }

        internal static ReleaseUpdater FromConfiguration(Assembly appAssembly)
        {
            string? token = ReadLocalSetting("TTP_UPDATE_GITHUB_TOKEN");
            string? repository = ReadLocalSetting("TTP_UPDATE_REPOSITORY") ??
                appAssembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(attribute => attribute.Key == "UpdateRepository")?.Value?.Trim() ??
                ReadLocalSetting(token == null ? "TTP_UPDATE_PUBLIC_REPO" : "TTP_UPDATE_PRIVATE_REPO");
            if (string.IsNullOrWhiteSpace(repository))
            {
                throw new InvalidOperationException("Für diesen Build ist kein GitHub-Repository hinterlegt. " +
                    "Setze TTP_UPDATE_REPOSITORY auf Eigentümer/Repository.");
            }

            return new ReleaseUpdater(repository, token);
        }

        internal async Task<UpdateCheckResult> CheckAsync(Version installed, UpdateTarget target, CancellationToken cancellationToken)
        {
            Version? latestVersion = null;
            JsonElement latestRelease = default;
            for (int page = 1; ; page++)
            {
                using HttpRequestMessage request = CreateApiRequest($"releases?per_page={PageSize}&page={page}", "application/vnd.github+json");
                using HttpResponseMessage response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
                EnsureGitHubSuccess(response);
                await using Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using JsonDocument document = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken).ConfigureAwait(false);
                JsonElement releases = document.RootElement;
                if (releases.ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("GitHub hat keine gültige Release-Liste geliefert.");

                foreach (JsonElement candidate in releases.EnumerateArray())
                {
                    if (candidate.ValueKind != JsonValueKind.Object || !candidate.TryGetProperty("draft", out JsonElement draft) ||
                        draft.ValueKind != JsonValueKind.False || !candidate.TryGetProperty("prerelease", out JsonElement prerelease) ||
                        prerelease.ValueKind != JsonValueKind.False)
                    {
                        continue;
                    }

                    string? tag = ReadString(candidate, "tag_name");
                    if (tag == null || !Version.TryParse(tag.TrimStart('v'), out Version? version) ||
                        version.Major < 2 || version.Build < 0 || version.Revision >= 0 ||
                        latestVersion != null && version <= latestVersion)
                    {
                        continue;
                    }

                    latestVersion = version;
                    latestRelease = candidate.Clone();
                }
                if (releases.GetArrayLength() < PageSize) break;
            }

            if (latestVersion == null || latestVersion <= installed)
                return new UpdateCheckResult(latestVersion, null);

            return new UpdateCheckResult(latestVersion, ReadPackage(latestRelease, latestVersion, target));
        }

        private static AppRelease? ReadPackage(JsonElement release, Version version, UpdateTarget target)
        {
            if (!release.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
                return null;

            string expected = target.FileName(version);
            foreach (JsonElement asset in assets.EnumerateArray())
            {
                if (ReadString(asset, "name") != expected || ReadString(asset, "state") != "uploaded") continue;

                string? digest = ReadString(asset, "digest");
                if (!asset.TryGetProperty("id", out JsonElement id) || !id.TryGetInt64(out long assetId) || assetId <= 0 ||
                    !asset.TryGetProperty("size", out JsonElement length) || !length.TryGetInt64(out long size) || size <= 0 ||
                    digest == null || !Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z"))
                {
                    throw new InvalidDataException("GitHub meldet für das Update keine gültige Größe oder SHA-256-Prüfsumme.");
                }

                return new AppRelease(version, target, assetId, size, digest["sha256:".Length..], ReadString(release, "body") ?? "");
            }

            return null;
        }

        internal async Task<string> DownloadAsync(AppRelease release, IProgress<int>? progress, CancellationToken cancellationToken)
        {
            DirectoryInfo folder = Directory.CreateTempSubdirectory("TherapieTerminPlaner-update-");
            string path = Path.Combine(folder.FullName, release.FileName);
            try
            {
                using HttpRequestMessage request = CreateApiRequest($"releases/assets/{release.AssetId}", "application/octet-stream");
                using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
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

                    // Der GitHub-Token wird nur an die API gesendet, nie an das Download-Ziel.
                    using HttpResponseMessage download = await _client.GetAsync(location, HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken).ConfigureAwait(false);
                    EnsureGitHubSuccess(download);
                    await SaveDownloadAsync(download, release, path, progress, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    EnsureGitHubSuccess(response);
                    await SaveDownloadAsync(response, release, path, progress, cancellationToken).ConfigureAwait(false);
                }

                return path;
            }
            catch
            {
                try
                {
                    File.Delete(path);
                    folder.Delete();
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // Der ursprüngliche Downloadfehler bleibt für die Anzeige erhalten.
                }
                throw;
            }
        }

        internal static async Task VerifyDownloadedPackageAsync(AppRelease release, string path, CancellationToken cancellationToken)
        {
            await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            if (stream.Length != release.Size ||
                !string.Equals(Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false)),
                    release.Digest, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Das gespeicherte Update-Paket wurde verändert.");
            }
        }

        private static async Task SaveDownloadAsync(HttpResponseMessage response, AppRelease release, string destination,
            IProgress<int>? progress, CancellationToken cancellationToken)
        {
            await using Stream source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using FileStream output = new(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[81920];
            long total = 0;
            int lastProgress = 0;
            int count;
            while ((count = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) != 0)
            {
                total += count;
                if (total > release.Size)
                    throw new InvalidDataException("Der Download ist größer als von GitHub angegeben.");

                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                int percent = (int)(100d * total / release.Size);
                if (percent > lastProgress)
                {
                    lastProgress = percent;
                    progress?.Report(percent);
                }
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
            request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
            if (_token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
            return request;
        }

        private static void EnsureGitHubSuccess(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode) return;
            throw new IOException(response.StatusCode switch
            {
                HttpStatusCode.NotFound => "GitHub hat das Repository oder die Update-Datei nicht gefunden. Prüfe Repository und Zugriffsrechte.",
                HttpStatusCode.Unauthorized => "GitHub hat den Update-Token abgelehnt.",
                HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests =>
                    "GitHub verweigert den Zugriff oder hat das Anfragelimit erreicht.",
                _ => $"Die GitHub-Anfrage ist fehlgeschlagen (HTTP {(int)response.StatusCode})."
            });
        }

        private static string? ReadString(JsonElement element, string name) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() : null;

        private static string? ReadLocalSetting(string key)
        {
            string? value = Environment.GetEnvironmentVariable(key)?.Trim();
            if (string.IsNullOrEmpty(value) && OperatingSystem.IsWindows())
                value = Environment.GetEnvironmentVariable(key, EnvironmentVariableTarget.User)?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
