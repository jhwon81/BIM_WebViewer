using Common_glTF_Exporter.Utils;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Revit_glTF_Exporter
{
    public class MssqlConfig
    {
        public string ConnectionString { get; set; }
    }

    public static class DatabaseConfigManager
    {
        private static MssqlConfig _config;

        public static MssqlConfig Config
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
            string path = Assembly.GetExecutingAssembly().Location;
            string dir = Path.GetDirectoryName(path);
            string configPath = Path.Combine(MySettings.ExecuteDir, "Data", "ConnectionString.json");

            if (!File.Exists(configPath))
                throw new FileNotFoundException("설정 파일을 찾을 수 없습니다.", configPath);

            string json = File.ReadAllText(configPath);

            _config = JsonConvert.DeserializeObject<MssqlConfig>(json);

            if (string.IsNullOrWhiteSpace(_config?.ConnectionString))
            {
                throw new InvalidOperationException("DB 연결 문자열이 설정되지 않았습니다.");
            }
        }
    }
}
