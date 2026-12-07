using System.Diagnostics;
using System.Globalization;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Text;

namespace TherapieTerminPlaner
{
    internal sealed class UpdateInstallation
    {
        private readonly string _executable;
        private readonly string _stagingFolder;
        private readonly AppRelease _release;

        private string DownloadPath => Path.Combine(_stagingFolder, "update.exe");

        private UpdateInstallation(string executable, string stagingFolder, AppRelease release)
        {
            _executable = executable;
            _stagingFolder = stagingFolder;
            _release = release;
        }

        internal static async Task<UpdateInstallation> PrepareAsync(ReleaseUpdater updater, AppRelease release,
            CancellationToken cancellationToken)
        {
            if (!ReleaseUpdater.SupportsInstallation)
            {
                throw new InvalidOperationException("Updates lassen sich nur aus der portablen Release-EXE installieren.");
            }

            string executable = Environment.ProcessPath ?? throw new IOException("Die laufende Programmdatei wurde nicht gefunden.");
            string folder = Path.Combine(Path.GetDirectoryName(executable)!, ".ttp-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            UpdateInstallation installation = new(executable, folder, release);
            try
            {
                await updater.DownloadAsync(release, installation.DownloadPath, cancellationToken).ConfigureAwait(false);
                installation.VerifyExecutable();
                return installation;
            }
            catch
            {
                installation.Discard();
                throw;
            }
        }

        private void VerifyExecutable()
        {
            Machine expectedMachine = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X86 => Machine.I386,
                Architecture.X64 => Machine.Amd64,
                Architecture.Arm64 => Machine.Arm64,
                _ => throw new InvalidOperationException("Diese Windows-Architektur wird vom Updater nicht unterstützt.")
            };
            using FileStream downloaded = File.OpenRead(DownloadPath);
            using PEReader pe = new(downloaded);
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(DownloadPath);
            if (pe.PEHeaders.CoffHeader.Machine != expectedMachine || pe.PEHeaders.PEHeader == null ||
                info.OriginalFilename is not ("TherapieTerminPlaner.dll" or "TherapieTerminPlaner.exe") ||
                new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart) != _release.Version ||
                info.FilePrivatePart != 0)
            {
                throw new InvalidDataException("Programmdatei, Windows-Architektur oder Dateiversion passen nicht zum GitHub-Release.");
            }
        }

        internal void Start()
        {
            using Stream script = typeof(UpdateInstallation).Assembly.GetManifestResourceStream("TherapieTerminPlaner.InstallUpdate.ps1")
                ?? throw new InvalidOperationException("Das Update-Installationsskript fehlt.");
            using StreamReader reader = new(script);
            string command = Convert.ToBase64String(Encoding.Unicode.GetBytes(reader.ReadToEnd()));
            using Process current = Process.GetCurrentProcess();
            ProcessStartInfo start = new(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(_executable)!
            };
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-NonInteractive");
            start.ArgumentList.Add("-EncodedCommand");
            start.ArgumentList.Add(command);
            start.Environment["TTP_INSTALL_TARGET"] = _executable;
            start.Environment["TTP_INSTALL_STAGE"] = _stagingFolder;
            start.Environment["TTP_INSTALL_DIGEST"] = _release.Digest;
            start.Environment["TTP_INSTALL_PARENT_ID"] = current.Id.ToString(CultureInfo.InvariantCulture);
            start.Environment["TTP_INSTALL_PARENT_STARTED"] = current.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
            start.Environment["TTP_INSTALL_CURRENT_VERSION"] = ReleaseUpdater.InstalledVersion.ToString();
            using Process installer = Process.Start(start) ?? throw new IOException("Der Update-Prozess konnte nicht gestartet werden.");
        }

        internal void Discard()
        {
            try
            {
                File.Delete(DownloadPath);
                Directory.Delete(_stagingFolder);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A failed cleanup must not hide the download or installation error.
            }
        }
    }
}
