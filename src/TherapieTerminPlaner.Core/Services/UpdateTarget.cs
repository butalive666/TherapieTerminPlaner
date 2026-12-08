using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace TherapieTerminPlaner
{
    internal enum UpdatePackageKind
    {
        WindowsSetup, WindowsPortable, MacAppleSilicon, MacIntel, LinuxDeb, LinuxAppImage, LinuxArchive
    }

    internal sealed record UpdateTarget(UpdatePackageKind Kind, bool AllUsers = false)
    {
        private const string InnoUninstallKey =
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7B0C2B8E-4E5B-4C6A-9E57-2F4C1D7A9B31}_is1";
        private const string DebianAppDirectory = "/opt/therapieterminplaner";

        internal static UpdateTarget Current()
        {
            Architecture architecture = RuntimeInformation.ProcessArchitecture;
            string directory = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
            if (OperatingSystem.IsWindows())
                return Resolve(OSPlatform.Windows, architecture, FindWindowsInstallScope(directory));
            if (OperatingSystem.IsMacOS())
                return Resolve(OSPlatform.OSX, architecture);
            if (OperatingSystem.IsLinux())
            {
                bool appImage = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("APPIMAGE"));
                return Resolve(OSPlatform.Linux, architecture, appImage: appImage, debian: directory == DebianAppDirectory);
            }

            throw new NotSupportedException("Für dieses Betriebssystem werden keine Update-Pakete angeboten.");
        }

        internal static UpdateTarget Resolve(OSPlatform platform, Architecture architecture,
            bool? windowsAllUsers = null, bool appImage = false, bool debian = false)
        {
            if (platform == OSPlatform.Windows && architecture == Architecture.X64)
                return windowsAllUsers is { } allUsers ? new(UpdatePackageKind.WindowsSetup, allUsers) : new(UpdatePackageKind.WindowsPortable);
            if (platform == OSPlatform.OSX && architecture is Architecture.Arm64 or Architecture.X64)
                return new(architecture == Architecture.Arm64 ? UpdatePackageKind.MacAppleSilicon : UpdatePackageKind.MacIntel);
            if (platform == OSPlatform.Linux && architecture == Architecture.X64)
                return new(appImage ? UpdatePackageKind.LinuxAppImage : debian ? UpdatePackageKind.LinuxDeb : UpdatePackageKind.LinuxArchive);

            throw new NotSupportedException($"Für {platform} ({architecture}) werden keine Update-Pakete angeboten.");
        }

        internal string FileName(Version version) => Kind switch
        {
            UpdatePackageKind.WindowsSetup => $"TherapieTerminPlaner-{version}-Windows-x64-Setup.exe",
            UpdatePackageKind.WindowsPortable => $"TherapieTerminPlaner-{version}-Windows-x64-portable.zip",
            UpdatePackageKind.MacAppleSilicon => $"TherapieTerminPlaner-{version}-macOS-AppleSilicon.dmg",
            UpdatePackageKind.MacIntel => $"TherapieTerminPlaner-{version}-macOS-Intel.dmg",
            UpdatePackageKind.LinuxDeb => $"therapieterminplaner_{version}_amd64.deb",
            UpdatePackageKind.LinuxAppImage => $"TherapieTerminPlaner-{version}-x86_64.AppImage",
            UpdatePackageKind.LinuxArchive => $"TherapieTerminPlaner-{version}-Linux-x64.tar.gz",
            _ => throw new ArgumentOutOfRangeException(nameof(Kind))
        };

        [SupportedOSPlatform("windows")]
        private static bool? FindWindowsInstallScope(string directory)
        {
            foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using RegistryKey root = RegistryKey.OpenBaseKey(hive, view);
                        using RegistryKey? install = root.OpenSubKey(InnoUninstallKey);
                        string? path = install?.GetValue("InstallLocation") as string
                            ?? install?.GetValue("Inno Setup: App Path") as string;
                        if (!string.IsNullOrWhiteSpace(path) &&
                            string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)), directory, StringComparison.OrdinalIgnoreCase))
                        {
                            return hive == RegistryHive.LocalMachine;
                        }
                    }
                    catch (Exception error) when (error is SecurityException or IOException or UnauthorizedAccessException or ArgumentException)
                    {
                        // Ein unzugänglicher oder veralteter Eintrag kann die laufende Installation nicht identifizieren.
                    }
                }
            }

            return null;
        }
    }
}
