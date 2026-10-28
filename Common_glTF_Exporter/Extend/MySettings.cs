using Autodesk.Revit.DB;
using Common_glTF_Exporter.Utils;
using RED;
using System;
using System.IO;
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

        }

        public MaterialsEnum materials { get; set; } = MaterialsEnum.materials;
        public FormatEnum format { get; set; } = FormatEnum.gltf;
        public bool normals { get; set; } = true;
        public bool levels { get; set; } = true;
        public bool grids { get; set; } = true;
        public bool batchId { get; set; } = true;
        public bool properties { get; set; } = true;
        public bool relocateTo0 { get; set; } = true;
        public bool flipAxis { get; set; } = true;
        public CompressionEnum compression { get; set; } = CompressionEnum.None;
        public ForgeTypeId units { get; set; } = UnitTypeId.Feet; // ConvertFeetToUnitTypeId() 에서 UnitTypeId.Feet 으로 설정된다 

        ///////////////////////////////////////////////////////////////////////////////////////
        public string Space { get; set; } = "    ";
        public string SQL_NULL { get; set; } = "NULL";

        ///////////////////////////////////////////////////////////////////////////////////////
        public bool bOpenAndActiveDocument { get; } = false;
        public bool bAppendRvtPath { get; set; } = true; // 추출한 rvt path 를 gltf/glb 파일에 포함 여부 
        public bool bShouldPrependTimeStampToFilename { get; set; } = false; // true: "261028_163301 rac_basic_sample_project", false: "rac_basic_sample_project"
        public bool bToDB { get; set; } = true; // Element의 Parameter 정보를 DB에 저장할지 여부, true: gltf/glb에 최소한의 식별값인 Element UniqueId만 저장, false: gltf/glb에 모든 parameter 저장 
        public bool bExportModelDataToSQL { get; set; } = false; // INSERT 쿼리문 파일을 생성할지 여부. 
        public bool bExportModelDataToJson { get; set; } = false; // 파라미터 속성들을 json 으로 출력할지 여부.  이 json 파일을 읽어서 sql 쿼리문 생성 또는 Entity Framework 에 사용할 목적. Revit 을 띄워 추출하는게 오래걸리니까 json 으로 한번만 추출해놓고 사용한다. 
        public string dbFileNameWithoutExt { get; set; } = "RVT_DATA";

        public string WorkingDir { get; set; } // 이 경로가 Input, Output, sql파일 경로의 root 폴더 

    }
}

namespace Common_glTF_Exporter.Utils
{
    public static class MySettings
    {
        private static readonly string _UserProfileDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        private static readonly string _appName = "Revit_glTF_Exporter";
        private static readonly string _programDataDir = Path.Combine(_UserProfileDir, _appName);
        private static readonly string _MySettingsPath = Path.GetFullPath(Path.Combine(MySettings._programDataDir, $"{nameof(MySettings)}.json"));

        ///////////////////////////////////////////////////////////////////////////////////////
        //public static string RvtFileNameWithoutExt => RvtPath != null ? Path.GetFileNameWithoutExtension(RvtPath) : null;

        private static string _RvtFileNameWithoutExt;
        public static string RvtFileNameWithoutExt
        {
            get
            {
                //if (_RvtFileNameWithoutExt == null)
                //{
                //    string FileNameWithoutExt = Path.GetFileNameWithoutExtension(RvtPath);
                //    _RvtFileNameWithoutExt = Values.bShouldPrependTimeStampToFilename ? $"{Globals.TimeStamp(0)} {FileNameWithoutExt}" : FileNameWithoutExt;
                //}
                if (_RvtFileNameWithoutExt == null) // _RvtFileNameWithoutExt은 RvtPath 에서 설정된다 
                {
                    Log.d("_RvtFileNameWithoutExt == null    여기들어오면안된다!! ");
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
                    _RvtFileNameWithoutExt = Values.bShouldPrependTimeStampToFilename ? $"{Globals.TimeStamp(0)} {FileNameWithoutExt}" : FileNameWithoutExt;
                }
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////
        public static string InputDir = Path.GetFullPath(Path.Combine(Values.WorkingDir, "Input"));
        public static string OutputDir = Path.GetFullPath(Path.Combine(Values.WorkingDir, "Output"));
        public static string SqlDir = Path.GetFullPath(Path.Combine(Values.WorkingDir, "Sql"));
        public static string LogDir = Path.GetFullPath(Path.Combine(Values.WorkingDir, "Log"));

        private static string _DbPath;
        public static string DbPath
        {
            get
            {
                if (_DbPath == null)
                {
                    string FileName = Values.bShouldPrependTimeStampToFilename ? $"{Globals.TimeStamp(0)} {Values.dbFileNameWithoutExt}" : Values.dbFileNameWithoutExt;
                    FileName += ".db";
                    _DbPath = Path.GetFullPath(Path.Combine(OutputDir, FileName));
                }
                return _DbPath;
            }
        }
        public static string ConnectionString = $"Data Source = {DbPath}";

        ///////////////////////////////////////////////////////////////////////////////////////
        private static Values _values = null;
        public static Values Values
        {
            get
            {
                if (_values == null)
                {
                    _values = new Values();
                    Read();
                }
                return _values;
            }
            //get
            //{
            //    if (_values == null)
            //    {
            //        Read();
            //    }
            //    return _values;
            //}
        }

        static MySettings()
        {
            // Ensure folder exists
            if (!Directory.Exists(_programDataDir))
                Directory.CreateDirectory(_programDataDir);
            if (!Directory.Exists(InputDir))
                Directory.CreateDirectory(InputDir);
            if (!Directory.Exists(OutputDir))
                Directory.CreateDirectory(OutputDir);
            if (!Directory.Exists(SqlDir))
                Directory.CreateDirectory(SqlDir);
            if (!Directory.Exists(LogDir))
                Directory.CreateDirectory(LogDir);

            // Ensure file exists with defaults
            if (!File.Exists(_MySettingsPath))
                Save();
            else
                Read();
        }

        private static string _JsonString;
        public static string JsonString => _JsonString;  // 옵션값들을 json 문자열로 Log하기 위해 저장한다 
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
            string json = JsonSerializer.Serialize<Values>(Values, options);
            File.WriteAllText(_MySettingsPath, json);
        }

    }
}
