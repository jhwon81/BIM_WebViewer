using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Revit_glTF_Exporter
{
    public class AppConfig
    {
        public DatabaseConfig Database { get; set; }
    }

    public class DatabaseConfig
    {
        public string ConnectionString { get; set; }
    }

    public static class AppConfigManager
    {
        private static AppConfig _config;

        public static AppConfig Config
        {
            get
            {
                if (_config == null)
                    Load();

                return _config;
            }
        }

        private static void Load()
        {
            string configPath = Path.Combine(Path.GetDirectoryName(typeof(AppConfigManager).Assembly.Location), "AppConfig.json");

            if (!File.Exists(configPath))
                throw new FileNotFoundException("설정 파일을 찾을 수 없습니다.", configPath);

            string json = File.ReadAllText(configPath);

            _config = JsonConvert.DeserializeObject<AppConfig>(json);

            if (string.IsNullOrWhiteSpace(_config?.Database?.ConnectionString))
            {
                throw new InvalidOperationException("DB 연결 문자열이 설정되지 않았습니다.");
            }
        }
    }
}
