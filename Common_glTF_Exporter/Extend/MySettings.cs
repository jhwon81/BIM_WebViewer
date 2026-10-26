using Autodesk.Revit.DB;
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
    //public enum CompressionEnum
    //{
    //    None,
    //    Meshopt,
    //    Draco,
    //    ZIP,
    //}

    //public enum FormatEnum
    //{
    //    gltf,
    //    glb,
    //}

    //public enum MaterialsEnum
    //{
    //    textures,
    //    materials,
    //    nonematerials
    //}
    public class Values
    {
        public MaterialsEnum materials { get; set; } = MaterialsEnum.nonematerials;

        public FormatEnum format { get; set; } = FormatEnum.gltf;

        public bool normals { get; set; } = false;

        public bool levels { get; set; } = false;

        public bool grids { get; set; } = false;

        public bool batchId { get; set; } = false;

        public bool properties { get; set; } = false;

        public bool relocateTo0 { get; set; } = false;

        public bool flipAxis { get; set; } = true;

        public CompressionEnum compression { get; set; } = CompressionEnum.None;

        public ForgeTypeId units { get; set; } = null; // ConvertFeetToUnitTypeId() 에서 UnitTypeId.Feet 으로 설정된다 

        public string path { get; set; } = null;

        public string fileName { get; set; } = null;


        ///////////////////////////////////////////////////////////////////////////////////////
        public bool bOpenAndActiveDocument { get; } = false;

        public bool bAppendRvtPath { get; set; } = true; // 추출한 rvt path 를 gltf/glb 파일에 포함 여부 

        public bool bToDB { get; set; } = true; // Element의 Parameter 정보를 DB에 저장할지 여부, true: gltf/glb에 최소한의 식별값인 Element UniqueId만 저장, false: gltf/glb에 모든 parameter 저장 

        public string create_table_sql_path { get; set; } = null; // 테이블 생성 쿼리 파일 위치 

        public string insert_enum_sql_path { get; set; } = null; // 열거형 타입 insert 쿼리 파일 위치 

        public string dbPath { get; set; } = null;
        public string rvtPath { get; set; } = null; // gltf/glb 추출할때마다 설정한다 

        public string dirInput { get; set; } = null; // MySettings.json 파일에서 읽어온다 

        public string dirOutput { get; set; } = null; // MySettings.json 파일에서 읽어온다 

        public string Space { get; set; } = null; // "    "  공백문자열 
        public string SQL_NULL { get; set; } = null; // SQL 쿼리문에 사용할 NULL 문자열 "NULL" 
        ///////////////////////////////////////////////////////////////////////////////////////
    }
}

namespace Common_glTF_Exporter.Utils
{
    public static class MySettings
    {
        public static readonly string configDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Leia");
        private static readonly string _configFilePath = Path.Combine(configDir, $"{nameof(MySettings)}.json");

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

        static MySettings()
        {
            // Ensure folder exists
            if (!Directory.Exists(configDir))
                Directory.CreateDirectory(configDir);

            // Ensure file exists with defaults
            if (!File.Exists(_configFilePath))
                Save();
            else
                _values = Read();
        }

        public static Values Read()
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
            string json = File.ReadAllText(_configFilePath);
            var values = JsonSerializer.Deserialize<Values>(json, options);
            return values;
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
            File.WriteAllText(_configFilePath, json);
        }

    }
}
