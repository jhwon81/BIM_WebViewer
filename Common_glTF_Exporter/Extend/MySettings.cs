using Autodesk.Revit.DB;
using Common_glTF_Exporter.Utils;
using RED;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;


namespace Common_glTF_Exporter
{
    public class ForgeTypeIdJsonConverter : JsonConverter<ForgeTypeId>
    {
        public override ForgeTypeId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            string typeIdStr = reader.GetString();
            if (string.IsNullOrEmpty(typeIdStr))
            {
                return new ForgeTypeId();
            }
            return new ForgeTypeId(typeIdStr);
        }

        public override void Write(Utf8JsonWriter writer, ForgeTypeId value, JsonSerializerOptions options)
        {
            if (value == null || value.Empty())
            {
                writer.WriteStringValue(string.Empty);
            }
            else
            {
                writer.WriteStringValue(value.TypeId);
            }
        }
    }

    public enum CompressionEnum
    {
        None,
        Meshopt,
        Draco,
        ZIP,
    }

    public enum FormatEnum
    {
        gltf,
        glb,
    }

    public enum MaterialsEnum
    {
        textures,
        materials,
        nonematerials
    }

    public class Values // json 파일에서 읽어오는 설정값들 
    {
        public Values()
        {
            materials = MaterialsEnum.materials;
            format = FormatEnum.gltf;
            normals = true;
            levels = true;
            grids = true;
            batchId = true;
            properties = true;
            relocateTo0 = true;
            flipAxis = true;
            compression = CompressionEnum.None;
            units = UnitTypeId.Feet; // ConvertFeetToUnitTypeId() 에서 UnitTypeId.Feet 으로 설정된다 
            bShouldStopOnError = false;

            bOpenAndActiveDocument = false;
            bAppendRvtPath = true; // 추출한 rvt path 를 gltf/glb 파일에 포함 여부 
            bShouldPrependTimeStampToFilename = true; // true: "261028_163301 rac_basic_sample_project", false: "rac_basic_sample_project"
            bToMSSQL = true; // MSSQL 에 저장 여부 
            bToSqlite = true; // Sqlite 에 저장 여부 
            bExportModelDataToSQL = true; // INSERT 쿼리문 파일을 생성할지 여부. 
            bExportModelDataToJson = true; // 파라미터 속성들을 json 으로 출력할지 여부.  이 json 파일을 읽어서 sql 쿼리문 생성 또는 Entity Framework 에 사용할 목적. Revit 을 띄워 추출하는게 오래걸리니까 json 으로 한번만 추출해놓고 사용한다. 
        }

        public MaterialsEnum materials { get; set; }
        public FormatEnum format { get; set; }
        public bool normals { get; set; }
        public bool levels { get; set; }
        public bool grids { get; set; }
        public bool batchId { get; set; }
        public bool properties { get; set; }
        public bool relocateTo0 { get; set; }
        public bool flipAxis { get; set; }
        public CompressionEnum compression { get; set; }
        public ForgeTypeId units { get; set; } // ConvertFeetToUnitTypeId() 에서 UnitTypeId.Feet 으로 설정된다 
        public bool bShouldStopOnError { get; set; }

        ///////////////////////////////////////////////////////////////////////////////////////
        public bool bOpenAndActiveDocument { get; }
        public bool bAppendRvtPath { get; set; } // 추출한 rvt path 를 gltf/glb 파일에 포함 여부 
        public bool bShouldPrependTimeStampToFilename { get; set; } // true: "261028_163301 rac_basic_sample_project", false: "rac_basic_sample_project"
        public bool bToMSSQL { get; set; } // MSSQL 서버에 저장할지 여부 
        public bool bToSqlite { get; set; } // Sqlite 파일에 저장할지 여부 
        public bool bExportModelDataToSQL { get; set; } // INSERT 쿼리문 파일을 생성할지 여부. 
        public bool bExportModelDataToJson { get; set; } // 파라미터 속성들을 json 으로 출력할지 여부.  이 json 파일을 읽어서 sql 쿼리문 생성 또는 Entity Framework 에 사용할 목적. Revit 을 띄워 추출하는게 오래걸리니까 json 으로 한번만 추출해놓고 사용한다. 
    }
}

namespace Common_glTF_Exporter.Utils
{
    public static class MySettings
    {
        private static readonly string _appName;
        private static readonly string _MySettingsPath;

        ///////////////////////////////////////////////////////////////////////////////////////
        private static string _RvtFileNameWithoutExt;
        public static string RvtFileNameWithoutExt
        {
            get
            {
                if (_RvtFileNameWithoutExt == null) // _RvtFileNameWithoutExt은 RvtPath 에서 설정 
                {
                    throw new Exception("_RvtFileNameWithoutExt == null");
                }
                return _RvtFileNameWithoutExt;
            }
        }

        private static string _RvtPath;
        public static string RvtPath
        {
            get
            {
                return _RvtPath;
            }
            set
            { // RvtPath 변경 동시에 RvtFileNameWithoutExt도 갱신 
                if (value.Equals(_RvtPath) == false)
                {
                    _RvtPath = value;
                    string FileNameWithoutExt = Path.GetFileNameWithoutExtension(_RvtPath);
                    string sDateTime = DateTime.Now.ToString("yyMMdd_HHmmss_fff", Globals.ci);
                    _RvtFileNameWithoutExt = Values.bShouldPrependTimeStampToFilename ? $"{sDateTime} {FileNameWithoutExt}" : FileNameWithoutExt;
                }
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////
        public static string WorkingDir { get; }
        public static string InputDir { get; }
        public static string OutputDir { get; }
        public static string LogDir { get; }
        public static string ExecuteDir { get; }
        public static string EnumTypes_JsonPath { get; }
        ///////////////////////////////////////////////////////////////////////////////////////
        private static Values _values = null;
        public static Values Values
        {
            get
            {
                if (_values == null)
                {
                    _values = new Values();
                }
                return _values;
            }
        }


        ///////////////////////////////////////////////////////////////////////////////////////
        public static Document CurrentDocument { get; set; }

        static MySettings()
        {
            ExecuteDir = Path.GetFullPath(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            _appName = Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location); // dll 파일 이름을 appName 으로 사용하자 
            var LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            WorkingDir = Path.GetFullPath(Path.Combine(LocalAppData, _appName));
            InputDir = Path.GetFullPath(Path.Combine(WorkingDir, "Input"));
            OutputDir = Path.GetFullPath(Path.Combine(WorkingDir, "OutputDir"));
            //LogDir = Path.GetFullPath(Path.Combine(ExecuteDir, "Log"));
            LogDir = Path.GetFullPath(Path.Combine(WorkingDir, "Log"));
            _MySettingsPath = Path.GetFullPath(Path.Combine(WorkingDir, $"{nameof(MySettings)}.json"));
            EnumTypes_JsonPath = Path.GetFullPath(Path.Combine(ExecuteDir, "Data", "EnumTypes.json"));

            // Ensure folder exists
            if (!Directory.Exists(WorkingDir))
                Directory.CreateDirectory(WorkingDir);
            if (!Directory.Exists(InputDir))
                Directory.CreateDirectory(InputDir);
            if (!Directory.Exists(OutputDir))
                Directory.CreateDirectory(OutputDir);
            if (!Directory.Exists(LogDir))
                Directory.CreateDirectory(LogDir);

            // Ensure file exists with defaults
            if (!File.Exists(_MySettingsPath))
            {
                Save();
                // ForgeTypeId 가 Feet 단위인것도 Meter 로 변경하던지 해야함 
            }
            else
            {
                Read();
            }
            { // 
                _SettingString = string.Empty;
                _SettingString += $"{"  _appName:",-24}{_appName}{Environment.NewLine}";
                _SettingString += $"{"  _MySettingsPath:",-24}{_MySettingsPath}{Environment.NewLine}";
                _SettingString += $"{"  EnumTypes_JsonPath:",-24}{EnumTypes_JsonPath}{Environment.NewLine}";
                _SettingString += $"{"  WorkingDir:",-24}{WorkingDir}{Environment.NewLine}";
                _SettingString += $"{"  InputDir:",-24}{InputDir}{Environment.NewLine}";
                _SettingString += $"{"  OutputDir:",-24}{OutputDir}{Environment.NewLine}";
                _SettingString += $"{"  ExecuteDir:",-24}{ExecuteDir}{Environment.NewLine}";
                _SettingString += $"{"  LogDir:",-24}{LogDir}{Environment.NewLine}";
            }
        }


        //////////////////////////////////////////////////////////////////////////////////////////////////////
        private static string _JsonString;
        public static string JsonString => _JsonString;  // 옵션값들을 json 문자열로 Log하기 위해 저장한다 
        //////////////////////////////////////////////////////////////////////////////////////////////////////
        private static string _SettingString = null;
        public static string SettingString => _SettingString;
        //////////////////////////////////////////////////////////////////////////////////////////////////////

        public static void Read()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.Create(
                    UnicodeRanges.BasicLatin,
                    UnicodeRanges.HangulSyllables,
                    UnicodeRanges.HangulCompatibilityJamo // 자음/모음 단독 입력(예: ㅋㅋ, ㅎㅎ)도 깨짐 방지
                    )
            };
            options.Converters.Add(new JsonStringEnumConverter()); // 열거형 값을 문자열로 저장 
            options.Converters.Add(new ForgeTypeIdJsonConverter()); // string <-> ForgeTypeId 변환 
            _JsonString = File.ReadAllText(_MySettingsPath);
            _values = JsonSerializer.Deserialize<Values>(_JsonString, options);
        }

        public static void Save()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.Create(
                    UnicodeRanges.BasicLatin,
                    UnicodeRanges.HangulSyllables,
                    UnicodeRanges.HangulCompatibilityJamo // 자음/모음 단독 입력(예: ㅋㅋ, ㅎㅎ)도 깨짐 방지
                    )
            };
            options.Converters.Add(new JsonStringEnumConverter()); // 열거형 값을 문자열로 저장 
            options.Converters.Add(new ForgeTypeIdJsonConverter()); // string <-> ForgeTypeId 변환 
            string json = JsonSerializer.Serialize<Values>(Values, options);
            File.WriteAllText(_MySettingsPath, json);
        }






        //////////////////////////////////////////////////////////////////////////////////////////////////////
        //////////////////////////////////////////////////////////////////////////////////////////////////////
        // 1. 자동으로 모든 정적 멤버를 TXT로 저장
        public static void Save(int a)
        {
            List<string> lines = new List<string>();
            Type type = typeof(MySettings);

            // 정적 필드(멤버변수) 추출
            FieldInfo[] fields = type.GetFields(BindingFlags.Static | BindingFlags.Public);
            foreach (var field in fields)
            {
                lines.Add($"{field.Name}={field.GetValue(null)}");
            }

            // 정적 프로퍼티 추출
            PropertyInfo[] properties = type.GetProperties(BindingFlags.Static | BindingFlags.Public);
            foreach (var prop in properties)
            {
                if (prop.CanRead && prop.CanWrite) // 읽고 쓰기가 모두 가능한 것만
                {
                    lines.Add($"{prop.Name}={prop.GetValue(null, null)}");
                }
            }

            File.WriteAllLines(_MySettingsPath, lines);
        }

        // 2. TXT 파일을 읽어 자동으로 정적 멤버에 값 주입 (복구)
        public static void Load()
        {
            if (!File.Exists(_MySettingsPath))
                return;

            Type type = typeof(MySettings);
            string[] lines = File.ReadAllLines(_MySettingsPath);

            foreach (string line in lines)
            {
                string[] parts = line.Split(new char[] { '=' }, 2);
                if (parts.Length < 2) continue;

                string name = parts[0];
                string valueStr = parts[1];

                // 필드 찾아서 값 넣기
                FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.Public);
                if (field != null)
                {
                    object convertedValue = Convert.ChangeType(valueStr, field.FieldType);
                    field.SetValue(null, convertedValue);
                    continue;
                }

                // 프로퍼티 찾아서 값 넣기
                PropertyInfo prop = type.GetProperty(name, BindingFlags.Static | BindingFlags.Public);
                if (prop != null && prop.CanWrite)
                {
                    object convertedValue = Convert.ChangeType(valueStr, prop.PropertyType);
                    prop.SetValue(null, convertedValue, null);
                }
            }
        }

    }
}
