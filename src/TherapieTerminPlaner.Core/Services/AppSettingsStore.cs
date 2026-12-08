using System.Text;
using System.Text.Json;

namespace TherapieTerminPlaner
{
    public class AppSettingsStore
    {
        private readonly string _filePath;

        public AppSettingsStore()
            : this(AppPaths.SettingsFilePath)
        {
        }

        public AppSettingsStore(string filePath)
        {
            _filePath = filePath;
        }

        public AppSettings Load()
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    return new AppSettings();
                }

                string json = File.ReadAllText(_filePath, Encoding.UTF8);
                AppSettings settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                MailTemplateService.EnsureOwnNameSignatures(settings);
                return settings;
            }
            catch (JsonException)
            {
                CorruptFileBackup.Preserve(_filePath);
                return new AppSettings();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return new AppSettings();
            }
        }

        public void Save(AppSettings settings)
        {
            MailTemplateService.EnsureOwnNameSignatures(settings);
            string? folderPath = Path.GetDirectoryName(_filePath);

            if (!string.IsNullOrWhiteSpace(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            JsonSerializerOptions options = new()
            {
                WriteIndented = true
            };

            string json = JsonSerializer.Serialize(settings, options);
            string temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                File.Move(temporaryPath, _filePath, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
