using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace TherapiePlanner
{
    /// <summary>
    /// Plattformübergreifender Passwortschutz.
    /// Windows: DPAPI (kompatibel mit der bisherigen WinForms-Version).
    /// macOS/Linux: AES-GCM mit einem zufälligen Schlüssel, der im Schlüsselbund des Systems
    /// (macOS Keychain bzw. Secret Service über secret-tool) oder ersatzweise in einer nur für
    /// den Benutzer lesbaren Datei liegt. Verschlüsselte Werte tragen dann das Präfix "aesgcm:".
    /// </summary>
    public static class PasswordProtector
    {
        private const string AesPrefix = "aesgcm:";
        private const string KeyService = "TherapiePlanner";
        private const string LegacyKeyService = "TherapieTerminPlaner"; // Schlüsselbund-Eintrag bis Version 2.0.3
        private const string KeyAccount = "master-key";
        private static byte[]? cachedKey;
        private static readonly object KeyLock = new();

        public static string Protect(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return "";
            }

            byte[] plainBytes = Encoding.UTF8.GetBytes(password);

            if (OperatingSystem.IsWindows())
            {
                return ProtectWindows(plainBytes);
            }

            byte[] key = GetOrCreateMasterKey();
            byte[] nonce = RandomNumberGenerator.GetBytes(12);
            byte[] cipher = new byte[plainBytes.Length];
            byte[] tag = new byte[16];
            using (AesGcm aes = new(key, 16))
            {
                aes.Encrypt(nonce, plainBytes, cipher, tag);
            }

            byte[] combined = new byte[nonce.Length + tag.Length + cipher.Length];
            Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
            Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
            Buffer.BlockCopy(cipher, 0, combined, nonce.Length + tag.Length, cipher.Length);
            return AesPrefix + Convert.ToBase64String(combined);
        }

        public static string Unprotect(string encryptedPassword)
        {
            if (string.IsNullOrWhiteSpace(encryptedPassword))
            {
                return "";
            }

            try
            {
                if (encryptedPassword.StartsWith(AesPrefix, StringComparison.Ordinal))
                {
                    byte[] combined = Convert.FromBase64String(encryptedPassword[AesPrefix.Length..]);
                    if (combined.Length < 28)
                    {
                        return "";
                    }

                    byte[] nonce = combined[..12];
                    byte[] tag = combined[12..28];
                    byte[] cipher = combined[28..];
                    byte[] plain = new byte[cipher.Length];
                    using AesGcm aes = new(GetOrCreateMasterKey(), 16);
                    aes.Decrypt(nonce, cipher, tag, plain);
                    return Encoding.UTF8.GetString(plain);
                }

                if (OperatingSystem.IsWindows())
                {
                    return UnprotectWindows(Convert.FromBase64String(encryptedPassword));
                }

                return "";
            }
            catch (Exception error) when (error is CryptographicException or FormatException or InvalidOperationException or IOException)
            {
                return "";
            }
        }

        [SupportedOSPlatform("windows")]
        private static string ProtectWindows(byte[] plainBytes)
        {
            byte[] protectedBytes = ProtectedData.Protect(plainBytes, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(protectedBytes);
        }

        [SupportedOSPlatform("windows")]
        private static string UnprotectWindows(byte[] protectedBytes)
        {
            byte[] plainBytes = ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, scope: DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plainBytes);
        }

        private static byte[] GetOrCreateMasterKey()
        {
            lock (KeyLock)
            {
                if (cachedKey != null)
                {
                    return cachedKey;
                }

                string? stored = ReadKeyFromSystemStore() ?? ReadKeyFromFile();
                if (!string.IsNullOrWhiteSpace(stored))
                {
                    try
                    {
                        byte[] existing = Convert.FromBase64String(stored.Trim());
                        if (existing.Length == 32)
                        {
                            cachedKey = existing;
                            return existing;
                        }
                    }
                    catch (FormatException)
                    {
                    }
                }

                byte[] key = RandomNumberGenerator.GetBytes(32);
                string encoded = Convert.ToBase64String(key);
                if (!WriteKeyToSystemStore(encoded))
                {
                    WriteKeyToFile(encoded);
                }

                cachedKey = key;
                return key;
            }
        }

        private static string KeyFilePath => Path.Combine(AppPaths.DataFolderPath, ".master-key");

        private static string? ReadKeyFromFile()
        {
            return File.Exists(KeyFilePath) ? File.ReadAllText(KeyFilePath) : null;
        }

        private static void WriteKeyToFile(string encoded)
        {
            Directory.CreateDirectory(AppPaths.DataFolderPath);
            if (OperatingSystem.IsWindows())
            {
                File.WriteAllText(KeyFilePath, encoded);
                return;
            }

            // Datei direkt mit Rechten 600 anlegen, damit sie zu keinem Zeitpunkt für andere lesbar ist.
            FileStreamOptions options = new()
            {
                Mode = FileMode.Create,
                Access = FileAccess.Write,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
            };
            using (StreamWriter writer = new(KeyFilePath, Encoding.UTF8, options))
            {
                writer.Write(encoded);
            }
            File.SetUnixFileMode(KeyFilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        private static string? ReadKeyFromSystemStore()
        {
            string? key = ReadKeyFromSystemStore(KeyService);
            if (!string.IsNullOrWhiteSpace(key)) return key;

            // Schlüssel einer älteren Version unter dem neuen Namen ablegen, damit Passwörter lesbar bleiben.
            string? legacy = ReadKeyFromSystemStore(LegacyKeyService);
            if (!string.IsNullOrWhiteSpace(legacy)) WriteKeyToSystemStore(legacy.Trim());
            return legacy;
        }

        private static string? ReadKeyFromSystemStore(string service)
        {
            if (OperatingSystem.IsMacOS())
            {
                return RunTool("security", new[] { "find-generic-password", "-s", service, "-a", KeyAccount, "-w" }, null);
            }

            if (OperatingSystem.IsLinux())
            {
                return RunTool("secret-tool", new[] { "lookup", "service", service, "account", KeyAccount }, null);
            }

            return null;
        }

        private static bool WriteKeyToSystemStore(string encoded)
        {
            if (OperatingSystem.IsMacOS())
            {
                // Der Schlüssel wird über die Standardeingabe übergeben ("security -i"), damit er nicht
                // in der Prozessliste (Kommandozeile) für andere Programme sichtbar ist.
                RunTool("security", new[] { "-i" },
                    $"add-generic-password -U -s {KeyService} -a {KeyAccount} -w {encoded}\n");
                return RunTool("security", new[] { "find-generic-password", "-s", KeyService, "-a", KeyAccount, "-w" }, null)?.Trim() == encoded;
            }

            if (OperatingSystem.IsLinux())
            {
                if (RunTool("secret-tool", new[] { "store", "--label=TherapiePlanner", "service", KeyService, "account", KeyAccount }, encoded) == null)
                {
                    return false;
                }

                // Nur als gespeichert werten, wenn der Schlüssel auch wieder gelesen werden kann.
                return RunTool("secret-tool", new[] { "lookup", "service", KeyService, "account", KeyAccount }, null)?.Trim() == encoded;
            }

            return false;
        }

        private static string? RunTool(string fileName, string[] arguments, string? standardInput)
        {
            try
            {
                ProcessStartInfo info = new(fileName)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = standardInput != null,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                foreach (string argument in arguments)
                {
                    info.ArgumentList.Add(argument);
                }

                using Process? process = Process.Start(info);
                if (process == null)
                {
                    return null;
                }

                if (standardInput != null)
                {
                    process.StandardInput.Write(standardInput);
                    process.StandardInput.Close();
                }

                string output = process.StandardOutput.ReadToEnd();
                if (!process.WaitForExit(10000))
                {
                    try { process.Kill(); } catch { }
                    return null;
                }

                return process.ExitCode == 0 ? output.Trim() : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
