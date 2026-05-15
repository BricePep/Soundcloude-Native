using System.IO;
using Newtonsoft.Json.Linq;

namespace SoundCloudClient
{
    public static class Secrets
    {
        private static JObject? _secrets;
        private static readonly object _lock = new();

        private static JObject Load()
        {
            if (_secrets != null) return _secrets;
            lock (_lock)
            {
                if (_secrets != null) return _secrets;

                // Ищем secrets.json рядом с exe
                var exeDir = AppDomain.CurrentDomain.BaseDirectory;
                var path = Path.Combine(exeDir, "secrets.json");

                if (!File.Exists(path))
                {
                    // Фоллбэк — пустые значения (для dev без файла)
                    _secrets = new JObject();
                    return _secrets;
                }

                var json = File.ReadAllText(path);
                _secrets = JObject.Parse(json);
                return _secrets;
            }
        }

        public static string BugReportWebhook => Load()["BugReportWebhook"]?.ToString() ?? "";
        public static string SuggestWebhook => Load()["SuggestWebhook"]?.ToString() ?? "";
        public static string DiscordClientId => Load()["DiscordClientId"]?.ToString() ?? "1500177770519597139";
    }
}
