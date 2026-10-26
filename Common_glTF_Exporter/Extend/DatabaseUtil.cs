
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.UI;
using Common_glTF_Exporter;
using Common_glTF_Exporter.Utils;
using Common_glTF_Exporter.ViewModel;
using FilterTreeControlWPF;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;
using RED;
using Revit_glTF_Exporter.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Policy;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

namespace Revit_glTF_Exporter
{

    public static class DatabaseUtil
    {
        static DatabaseUtil()
        {
            Log.d();
        }
        public static string Space { get; set; } = "    ";
        public static string SQL_NULL { get; set; } = "NULL";

        public static string dir { get; set; } = @"D:\3D files";
        public static string dbfilename { get; set; } = $"RVT_PARAMETER.db";
        public static string dbpath { get; set; } = Path.Combine(dir, dbfilename); // 현재 활성화 모델의 파일 path를 이용할것 
        //public static string dbpath { get; set; } = MySettings.Values.dbPath;

        public static string connectionString { get; set; } = $"Data Source = {dbpath}";
        public static string dirSqlFile { get; set; } = SettingsConfig.GetValue("dirSqlFile");
        public static string create_table_sql_path { get; set; } = Path.Combine(dirSqlFile, "CREATE_TABLE.sql");
        public static string insert_enum_sql_path { get; set; } = Path.Combine(dirSqlFile, "INSERT_EnumType.sql");

        public static RvtFileDTO rvtFileDTO { get; set; } = null;

        //////////////////////////////////////////////////////////

        public enum fields
        {
            UniqueId,
            ElementId,
            Key,
            Value
        }

        public static void AddFile(Document doc)
        {
            rvtFileDTO = new RvtFileDTO();
            rvtFileDTO.Path = doc.PathName;
            rvtFileDTO.Name = Path.GetFileName(rvtFileDTO.Path);
        }

        public static void AddElement(Element elem, View view)
        {
            ElementDTO elemDTO = new ElementDTO();
            elemDTO.ElementId = elem.Id.IntegerValue;
            elemDTO.UniqueId = elem.UniqueId;
            elemDTO.Name = elem.Name;
            elemDTO.CategoryName = elem.Category.BuiltInCategory.ToString();

            { // BoundingBoxXYZ 
                Document doc = elem.Document;
                if (view != null)
                {
                    ElementId viewId = view.Id;
                    var view3d = (doc.GetElement(viewId) as Element) as Autodesk.Revit.DB.View3D;
                    Autodesk.Revit.DB.BoundingBoxXYZ bbox = elem.get_BoundingBox(view3d);
                    if (bbox != null)
                    {
                        elemDTO.BBoxMinPt.X = bbox.Min.X;
                        elemDTO.BBoxMinPt.Y = bbox.Min.Y;
                        elemDTO.BBoxMinPt.Z = bbox.Min.Z;
                        elemDTO.BBoxMaxPt.X = bbox.Max.X;
                        elemDTO.BBoxMaxPt.Y = bbox.Max.Y;
                        elemDTO.BBoxMaxPt.Z = bbox.Max.Z;
                    }
                    else
                    {
                        elemDTO.BBoxMinPt = null;
                        elemDTO.BBoxMaxPt = null;
                    }
                }
                else
                {
                    elemDTO.BBoxMinPt = null;
                    elemDTO.BBoxMaxPt = null;
                }
            }
            { // Parameter 
                Dictionary<string, string> dict = Util.GetElementParameters(elem, false);
                KeyValuePair<string, string> pair;
                string Key, Value, str;
                ParameterDTO paramDTO;
                for (int i = 0; i < dict.Count; i++)
                {
                    pair = dict.ElementAt(i);
                    Key = pair.Key;
                    str = pair.Value;
                    Value = pair.Value.Replace("\'", "\'\'");
                    paramDTO = new ParameterDTO();
                    paramDTO.BuiltInParameter = Key;
                    paramDTO.Value = Value;
                    elemDTO.Parameters.Add(paramDTO);
                }
            }
            rvtFileDTO.lstElementDTO.Add(elemDTO);
        }

        public static void AddElement2(Element elem)
        {
            ElementDTO elemDTO = new ElementDTO();
            elemDTO.ElementId = elem.Id.IntegerValue;
            elemDTO.UniqueId = elem.UniqueId;
            elemDTO.Name = elem.Name;
            elemDTO.CategoryName = elem.Category.BuiltInCategory.ToString();

            { // BoundingBoxXYZ 
                Document doc = elem.Document;
                if (doc.ActiveView != null)  // null인 경우 있음 
                {
                    ElementId activeViewId = doc.ActiveView.Id;
                    string path = doc.PathName;
                    var view3d = (doc.GetElement(activeViewId) as Element) as Autodesk.Revit.DB.View3D;
                    Autodesk.Revit.DB.BoundingBoxXYZ bbox = elem.get_BoundingBox(view3d);
                    elemDTO.BBoxMinPt.X = bbox.Min.X;
                    elemDTO.BBoxMinPt.Y = bbox.Min.Y;
                    elemDTO.BBoxMinPt.Z = bbox.Min.Z;
                    elemDTO.BBoxMaxPt.X = bbox.Max.X;
                    elemDTO.BBoxMaxPt.Y = bbox.Max.Y;
                    elemDTO.BBoxMaxPt.Z = bbox.Max.Z;
                }
                else
                {
                    elemDTO.BBoxMinPt = null;
                    elemDTO.BBoxMaxPt = null;
                }
            }
            { // Parameter 
                Dictionary<string, string> dict = Util.GetElementParameters(elem, false);
                KeyValuePair<string, string> pair;
                string Key, Value, str;
                ParameterDTO paramDTO;
                for (int i = 0; i < dict.Count; i++)
                {
                    pair = dict.ElementAt(i);
                    Key = pair.Key;
                    str = pair.Value;
                    Value = pair.Value.Replace("\'", "\'\'");
                    paramDTO = new ParameterDTO();
                    paramDTO.BuiltInParameter = Key;
                    paramDTO.Value = Value;
                    elemDTO.Parameters.Add(paramDTO);
                }
            }
            rvtFileDTO.lstElementDTO.Add(elemDTO);
        }

        /// <summary>
        /// rvtFileDTO에 저장된 File, Elements, Parameters 의 데이터를 SQL 쿼리문으로 일괄생성후 sqlite에 일괄 저장한다 
        /// 
        /// </summary>
        public static void Commit()
        { // DB 에 INSERT 
            List<string> lstSql = new List<string>();

            try
            {
                string Path;
                { // 1. INSERT - File 정보 
                    Path = rvtFileDTO.Path;
                    string Name = rvtFileDTO.Name;
                    lstSql.Add($"INSERT INTO T4_File(Path, Name) VALUES('{Path}', '{Name}');");
                }
                { // 2. INSERT - Element 정보 
                    List<ElementDTO> elements = rvtFileDTO.lstElementDTO
                        .GroupBy(dto => dto.ElementId)
                        .Select(g => g.First())
                        .ToList();
                    rvtFileDTO.lstElementDTO = elements;
                    ElementDTO elemDTO;
                    Point3dDTO pt;
                    int i1;
                    string ElementId, UniqueId, CategoryInternalName, ElementName, BBoxMinX, BBoxMinY, BBoxMinZ, BBoxMaxX, BBoxMaxY, BBoxMaxZ;
                    for (i1 = 0; i1 < elements.Count; i1++)
                    {
                        elemDTO = elements[i1];
                        ElementId = elemDTO.ElementId.ToString();
                        UniqueId = elemDTO.UniqueId;
                        CategoryInternalName = elemDTO.CategoryName;
                        ElementName = elemDTO.Name.Replace("\'", "\'\'"); // Name에 작은따옴표 포함되는 경우 있음 

                        pt = elemDTO.BBoxMinPt;
                        BBoxMinX = pt == null ? "NULL" : $"'{pt.X.ToString()}'";
                        BBoxMinY = pt == null ? "NULL" : $"'{pt.Y.ToString()}'";
                        BBoxMinZ = pt == null ? "NULL" : $"'{pt.Z.ToString()}'";
                        pt = elemDTO.BBoxMaxPt;
                        BBoxMaxX = pt == null ? "NULL" : $"'{pt.X.ToString()}'";
                        BBoxMaxY = pt == null ? "NULL" : $"'{pt.Y.ToString()}'";
                        BBoxMaxZ = pt == null ? "NULL" : $"'{pt.Z.ToString()}'";

                        lstSql.Add($"INSERT INTO T5_Element (FileDbId, ElementId, UniqueId, BicDbId, Name, bboxMinX, bboxMinY, bboxMinZ, bboxMaxX, bboxMaxY, bboxMaxZ) " +
                        $"VALUES ((SELECT Id FROM T4_File WHERE Path = '{Path}'), {ElementId}, '{UniqueId}', " +
                        $"(SELECT Id FROM T3_BuiltInCategory WHERE InternalName ='{CategoryInternalName}'), '{ElementName}', {BBoxMinX}, {BBoxMinY}, {BBoxMinZ}, {BBoxMaxX}, {BBoxMaxY}, {BBoxMaxZ});");

                        { // 3. INSERT - Parameter 정보 
                            List<ParameterDTO> parametersDTO = elemDTO.Parameters;
                            ParameterDTO paramDTO;
                            int i2;
                            int iElementId = elemDTO.ElementId;
                            string ParamInternalName, ParamValue;
                            for (i2 = 0; i2 < parametersDTO.Count; i2++)
                            {
                                paramDTO = parametersDTO[i2];
                                ParamInternalName = paramDTO.BuiltInParameter;
                                ParamValue = paramDTO.Value.Replace("\'", "\'\'"); // Value에 작은따옴표 포함되는 경우 있음 
                                lstSql.Add($"INSERT INTO T6_Parameter (ElementDbId, BipDbId, Value) SELECT elem.Id, param.Id, '{ParamValue}' FROM T5_Element AS elem CROSS JOIN T2_BuiltInParameter AS param WHERE elem.FileDbId = (SELECT Id FROM T4_File WHERE Path = '{Path}') AND elem.ElementId = {iElementId} AND param.InternalName = '{ParamInternalName}';");
                            }
                        } // Parameter 

                    }
                } // Element 
                { // sql 쿼리문 파일 저장 
                    int len = lstSql.Count;
                    lstSql.Insert(0, "BEGIN TRANSACTION;");
                    lstSql.Add("COMMIT;");
                    string sql_path = $@"{dir}\{RED.Globals.TimeStamp(0)} {System.IO.Path.GetFileNameWithoutExtension(Path)}.sql";
                    File.WriteAllLines(sql_path, lstSql);
                    Log.d($"\"{sql_path}\" 저장");
                }
            }
            catch (Exception ex)
            {
                Log.d(ex);
            }

            {
                string sql;
                try
                {
                    sql = string.Join(Environment.NewLine, lstSql);
                    using (var conn = new SqliteConnection(connectionString))
                    {
                        conn.Open();
                        using (SqliteCommand command = new SqliteCommand(sql, conn))
                        {
                            command.ExecuteNonQuery();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.d(ex);
                }
            }

        }

        public static void Export(string jsonPath, RvtFileDTO dto)
        {
            { // json 저장 - RvtFileDTO 저장 
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = JavaScriptEncoder.Create(
                        UnicodeRanges.BasicLatin,
                        UnicodeRanges.HangulSyllables
                        )
                };
                string json = System.Text.Json.JsonSerializer.Serialize<RvtFileDTO>(dto, options);
                File.WriteAllText(jsonPath, json);
            }
        }


        public static bool dbfile(string db_path, Document doc) // db_path 파일(sqlite)이 없으면 파일생성, 테이블생성, 열거형데이터삽입 
        {
            bool bRes = false;
            try
            {
                if (File.Exists(db_path))
                {
                    bRes = true;
                }
                else
                {
                    if (File.Exists(create_table_sql_path))
                    {
                        string sql, create_table_sql, insert_enum_sql;
                        { // 1. CREATE_TABLE.sql 쿼리 문자열 얻기 
                            create_table_sql = File.ReadAllText(create_table_sql_path);
                        }

                        { // 2. INSERT.sql 쿼리 문자열 얻기 
                            if (File.Exists(insert_enum_sql_path))
                            {
                                insert_enum_sql = File.ReadAllText(insert_enum_sql_path);
                            }
                            else
                            { // INSERT.sql 파일이 없으면 생성한다 
                                insert_enum_sql = EnumTypes_INSERT_Sql(doc); // Revit api code 로 열거형 타입들의 정보를 저장 
                                File.WriteAllText(insert_enum_sql_path, insert_enum_sql);
                            }
                        }

                        sql = $@"{create_table_sql}{Environment.NewLine}{Environment.NewLine}{insert_enum_sql}";
                        try
                        { // 테이블생성, 열거형데이터삽입 쿼리 실행 
                            using (var conn = new SqliteConnection(connectionString))
                            {
                                conn.Open(); // db 파일 생성 
                                using (SqliteCommand command = new SqliteCommand(sql, conn))
                                {
                                    command.ExecuteNonQuery();
                                }
                            }
                            bRes = true; // CREATE_TABLE.sql, INSERT.sql 파일 모두 존재하고 쿼리문 가져오기 성공  
                        }
                        catch (Exception ex)
                        {
                            Log.d(ex);
                        }
                    }
                    else
                    { // CREATE_TABLE.sql 파일이 없으면 db 파일 생성 불가 
                    }
                }
            }
            catch (Exception ex)
            {
                Log.d(ex);
            }
            return bRes;
        } // 




        // 열거형 타입들 열거형 값들 INSERT 쿼리 생성하여 반환 
        //   Autodesk.Revit.DB.StorageType 
        //   Autodesk.Revit.DB.BuiltInParameter 
        //   Autodesk.Revit.DB.BuiltInCategory 
        public static string EnumTypes_INSERT_Sql(Document doc)
        {
            string sql = string.Empty;
            try
            {
                string T1_Table = "T1_StorageType";
                string T2_Table = "T2_BuiltInParameter";
                string T3_Table = "T3_BuiltInCategory";
                List<string> SqlLines = new List<string>();
                { // StorageType 열거형 테이블 INSERT 쿼리 생성 
                    List<string> lines = new List<string>();
                    string line;
                    string Name;
                    int iEnum;
                    int iTotal = Enum.GetValues(typeof(Autodesk.Revit.DB.StorageType)).Length;
                    List<StorageType> DisplayNameMissing = new List<StorageType>();
                    foreach (StorageType enumval in Enum.GetValues(typeof(StorageType)))
                    {
                        try
                        {
                            iEnum = (int)enumval;                                                                // 1 
                            Name = enumval.ToString();                                                           // "Integer" 
                            line = $"{Space}INSERT INTO {T1_Table} (Value, Name) VALUES ({iEnum}, '{Name}');";   // ex) "INSERT INTO T1_StorageType (Value, Name) VALUES (1, 'Integer');"
                            lines.Add(line);
                            Log.d(line);
                        }
                        catch (Exception ex1)
                        {
                            DisplayNameMissing.Add(enumval);
                            Log.d(ex1);
                        }
                    }
                    SqlLines.AddRange(lines);
                }
                { // BuiltInParameter 열거형 테이블 INSERT 쿼리 생성 - 열겨형키값 총 3494개, DisplayName 이 없는 열거형 키 12개, enum alias 중복값 40개  누락개수 52개이므로  3494 - 52 = 3442가 된다. DB에 정상등록 3442 개이므로 DB에 정상등록됨. 
                    // DisplayName이 있는 열거형 타입은 InternalName, DisplayName 으로 구분한다 
                    // DiaplayName이 없는 열거형이름은 doc.get_TypeOfStorage()에서도 예외발생. 존재하지 않는 열거형인것같은데 Enum.GetValues(typeof(BuiltInParameter))에서는 왜 존재하는걸로 나오냐.. 
                    // 열거형에 DisplayName이 없으면 StorageType도 없음.  이걸 db에 넣어야하나 말아야하나.. 
                    List<string> lines = new List<string>();
                    string line, str;
                    int iEnum;
                    string InternalName;
                    int iStorageType;
                    string DisplayName, DisplayNameSql;
                    int iTotal = Enum.GetValues(typeof(BuiltInParameter)).Length;
                    List<BuiltInParameter> DisplayNameMissing = new List<BuiltInParameter>(), StorageTypeMissing = new List<BuiltInParameter>();
                    List<string> InternalNames = new List<string>(), duplicates = new List<string>();
                    foreach (BuiltInParameter enumval in Enum.GetValues(typeof(BuiltInParameter)))
                    {
                        try // iEnum, InternalName 두값은 필수이고 DisplayName, StorageType은 없는경우도 있음. 
                        {
                            // 1. iEnum 
                            iEnum = (int)enumval;                                                 // -1010106

                            // 2. InternalName 
                            InternalName = enumval.ToString();                                    // "ALL_MODEL_INSTANCE_COMMENTS" (일반적으로 InternalName으로 부른다) 
                            if (InternalNames.Contains(InternalName))
                            {
                                duplicates.Add(InternalName);
                                continue; // InternalName 이 Key값이므로 중복되면 안된다 
                            }
                            else
                            {
                                InternalNames.Add(InternalName);
                            }

                            // 3. DisplayName 
                            try
                            {
                                str = LabelUtils.GetLabelFor(enumval);    // "Comments" (Display Name 또는 User-Visible Name) - DisplayName 이 없는것도 있는데 없는경우는 여기서 예외 발생  // [이런경우도] DisplayName에 개행문자 포함된 경우 존재    -1006703, 'GRID_BUBBLE_LINE_PEN', 'Bubble Weight Number\n' 
                                DisplayName = str.Replace("\'", "\'\'");  // sql 에러 방지를 위해 작은따옴표 1개를 2개로 변경.
                                DisplayNameSql = $"'{DisplayName}'";
                            }
                            catch (Exception ex2)
                            {
                                DisplayNameMissing.Add(enumval);
                                DisplayName = null;
                                DisplayNameSql = SQL_NULL;
                                string msg = $"신경쓸필요없는 예외 - LabelUtils.GetLabelFor(enumval) 함수는 DisplayName 이 없는 경우 예외 발생시킨다. DisplayName 이 없는 경우도 있음. {ex2.ToString()}";
                                //Log.d(msg);
                            }

                            // 4. StorageType 
                            try
                            {
                                iStorageType = (int)doc.get_TypeOfStorage(enumval);                   // 3   'None', 'Integer', 'Double', 'String', 'ElementId'   (DisplayName이 없는 열거형이름은 여기서도 예외발생) 
                                line = $"{Space}INSERT INTO {T2_Table} (Value, InternalName, DisplayName, StDbId) SELECT {iEnum}, '{InternalName}', {DisplayNameSql}, st.Id FROM {T1_Table} st WHERE st.Value = '{iStorageType}';";
                            }
                            catch (Exception ex3)
                            {
                                StorageTypeMissing.Add(enumval);
                                line = $"{Space}INSERT INTO {T2_Table} (Value, InternalName, DisplayName, StDbId) SELECT {iEnum}, '{InternalName}', {DisplayNameSql}, NULL;";
                                string msg = $"신경쓸필요없는 예외 - doc.get_TypeOfStorage(enumval) 함수는 StorageType 이 없는 경우 예외 발생시킨다. StorageType 이 없는 경우도 있음. {ex3.ToString()}";
                                //Log.d(msg);
                            }
                            lines.Add(line);
                            Log.d(line);
                        }
                        catch (Exception ex1)
                        {
                            Log.d(ex1);
                        }
                    }
                    SqlLines.AddRange(lines);
                }
                { // BuiltInCategory 열거형 테이블 INSERT 쿼리 생성 - 열겨형키값 총 3482개, DisplayName 이 없는 열거형 키 12개, enum alias 중복값 ??개 
                    // DisplayName이 있는 열거형 타입은 InternalName, DisplayName 으로 구분한다 
                    List<string> lines = new List<string>();
                    string line;
                    int iEnum;
                    string InternalName;
                    string DisplayName, DisplayNameSql;
                    int iTotal = Enum.GetValues(typeof(BuiltInCategory)).Length;
                    List<BuiltInCategory> DisplayNameMissing = new List<BuiltInCategory>();
                    List<string> InternalNames = new List<string>(), duplicates = new List<string>();
                    foreach (BuiltInCategory enumval in Enum.GetValues(typeof(BuiltInCategory)))
                    {
                        try // iEnum, InternalName 두값은 필수이고 DisplayName은 없는경우도 있음. 
                        {
                            // 1. iEnum 
                            iEnum = (int)enumval;                                                 // -2000011 

                            // 2. InternalName 
                            InternalName = enumval.ToString();                                    // "OST_Walls" (일반적으로 InternalName으로 부른다) 
                            if (InternalNames.Contains(InternalName))
                            {
                                duplicates.Add(InternalName);
                                continue; // InternalName 이 Key값이므로 중복되면 안된다 
                            }
                            else
                            {
                                InternalNames.Add(InternalName);
                            }

                            // 3. DisplayName 
                            try
                            {
                                DisplayName = LabelUtils.GetLabelFor(enumval).Replace("\'", "\'\'");  // "Walls" (Display Name 또는 User-Visible Name) 
                                DisplayNameSql = $"'{DisplayName}'";
                            }
                            catch (Exception ex2)
                            {
                                DisplayNameMissing.Add(enumval);
                                DisplayName = null;
                                DisplayNameSql = SQL_NULL;
                                string msg = $"신경쓸필요없는 예외 - LabelUtils.GetLabelFor(enumval) 함수는 DisplayName 이 없는 경우 예외 발생시킨다. DisplayName 이 없는 경우도 있음. {ex2.ToString()}";
                                //Log.d(msg);
                            }

                            line = $"{Space}INSERT INTO {T3_Table} (Value, InternalName, DisplayName) VALUES({iEnum}, '{InternalName}', {DisplayNameSql});";
                            lines.Add(line);
                            Log.d(line);
                        }
                        catch (Exception ex1)
                        {
                            Log.d(ex1);
                        }
                    }
                    SqlLines.AddRange(lines);
                }

                // CREATE TABLE, INSERT 쿼리문 조합 
                SqlLines.Insert(0, "BEGIN TRANSACTION;");
                SqlLines.Add("COMMIT;");
                sql = string.Join(Environment.NewLine, SqlLines);
                Log.d();
            }
            catch (Exception ex)
            {
                Log.d("◆◆◆◆ 예외!!! ◆◆◆◆ " + ex);
            }
            return sql;
        } // Enum_Types_INSERT_sql() 




        // 열거형 타입들 열거형 값들 JSON 파일에 저장 
        //   Autodesk.Revit.DB.StorageType 
        //   Autodesk.Revit.DB.BuiltInParameter 
        //   Autodesk.Revit.DB.BuiltInCategory 
        public static void EnumTypes_JSON(Document doc, string jsonPath)
        {
            EnumTypes enumTypes = new EnumTypes();
            try
            {
                { // StorageType 열거형 테이블 INSERT 쿼리 생성 
                    string Name;
                    int iEnum;
                    int iTotal = Enum.GetValues(typeof(Autodesk.Revit.DB.StorageType)).Length;
                    List<StorageType> DisplayNameMissing = new List<StorageType>();
                    StorageTypeDTO dto;
                    foreach (StorageType enumval in Enum.GetValues(typeof(StorageType)))
                    {
                        try
                        {
                            iEnum = (int)enumval;           // 1 
                            Name = enumval.ToString();      // "Integer" 
                            dto = new StorageTypeDTO();
                            dto.Value = iEnum;
                            dto.Name = Name;
                            enumTypes.lstStorageTypeDTO.Add(dto);
                        }
                        catch (Exception ex1)
                        {
                            DisplayNameMissing.Add(enumval);
                            Log.d(ex1);
                        }
                    }
                }
                { // BuiltInParameter 열거형 테이블 INSERT 쿼리 생성 - 열겨형키값 총 3494개, DisplayName 이 없는 열거형 키 12개, enum alias 중복값 40개  누락개수 52개이므로  3494 - 52 = 3442가 된다. DB에 정상등록 3442 개이므로 DB에 정상등록됨. 
                    // DisplayName이 있는 열거형 타입은 InternalName, DisplayName 으로 구분한다 
                    // DiaplayName이 없는 열거형이름은 doc.get_TypeOfStorage()에서도 예외발생. 존재하지 않는 열거형인것같은데 Enum.GetValues(typeof(BuiltInParameter))에서는 왜 존재하는걸로 나오냐.. 
                    // 열거형에 DisplayName이 없으면 StorageType도 없음.  이걸 db에 넣어야하나 말아야하나.. 
                    List<string> lines = new List<string>();
                    int iEnum;
                    string InternalName;
                    int? iStorageType;
                    string StorageTypeName;
                    string DisplayName;
                    int iTotal = Enum.GetValues(typeof(BuiltInParameter)).Length;
                    List<BuiltInParameter> DisplayNameMissing = new List<BuiltInParameter>(), StorageTypeMissing = new List<BuiltInParameter>();
                    List<string> InternalNames = new List<string>(), duplicates = new List<string>();
                    BuiltInParameterDTO dto;
                    foreach (BuiltInParameter enumval in Enum.GetValues(typeof(BuiltInParameter)))
                    {
                        try // iEnum, InternalName 두값은 필수이고 DisplayName, StorageType은 없는경우도 있음. 
                        {
                            // 1. iEnum 
                            iEnum = (int)enumval;                                                 // -1010106

                            // 2. InternalName 
                            InternalName = enumval.ToString();                                    // "ALL_MODEL_INSTANCE_COMMENTS" (일반적으로 InternalName으로 부른다) 
                            if (InternalNames.Contains(InternalName))
                            {
                                duplicates.Add(InternalName);
                                continue; // InternalName 이 Key값이므로 중복되면 안된다 
                            }
                            else
                            {
                                InternalNames.Add(InternalName);
                            }

                            // 3. DisplayName 
                            try
                            {
                                DisplayName = LabelUtils.GetLabelFor(enumval).Replace("\'", "\'\'");    // "Comments" (Display Name 또는 User-Visible Name) - DisplayName 이 없는것도 있는데 없는경우는 여기서 예외 발생  // [이런경우도] DisplayName에 개행문자 포함된 경우 존재    -1006703, 'GRID_BUBBLE_LINE_PEN', 'Bubble Weight Number\n' 
                            }
                            catch (Exception ex2)
                            {
                                DisplayNameMissing.Add(enumval);
                                DisplayName = null;
                                // LabelUtils.GetLabelFor() 함수는 DisplayName 이 없는 열거형 값은 예외를 발생시킨다 
                                // 열거형 값들중엔 DisplayName 이 없는 경우도 있다 
                                // LabelUtils.GetLabelFor() 함수에서 DisplayName 없는 경우를 반환값을 통해 알려주면 좋은데 예외를 발생시키므로 
                                // 예외를 통해 DisplayName 이 없다는걸 구분할수밖에 없다 
                                // 우리가 생각하는 일반적인 예외라고 볼순없다 단지 DisplayName 이 없다는 의미이므로 DB에는 그냥 NULL 을 넣으면된다 
                                //Log.d($"DisplayName 없음 LabelUtils.GetLabelFor({enumval})");
                            }

                            // 4. StorageType 
                            try
                            {
                                iStorageType = (int)doc.get_TypeOfStorage(enumval);      // 3   'None', 'Integer', 'Double', 'String', 'ElementId'   (DisplayName이 없는 열거형이름은 여기서도 예외발생) 
                                StorageTypeName = doc.get_TypeOfStorage(enumval).ToString();
                            }
                            catch (Exception ex3)
                            {
                                StorageTypeMissing.Add(enumval);
                                iStorageType = null;
                                StorageTypeName = null;
                                //Log.d(ex3);
                                //Log.d($"StorageType 없음 doc.get_TypeOfStorage({enumval})");
                            }

                            // 
                            dto = new BuiltInParameterDTO();
                            dto.Value = iEnum;
                            dto.InternalName = InternalName;
                            dto.DisplayName = DisplayName;
                            dto.StorageType.Value = iStorageType;
                            dto.StorageType.Name = StorageTypeName;
                            enumTypes.lstBuiltInParameterDTO.Add(dto);
                        }
                        catch (Exception ex1)
                        {
                            Log.d(ex1);
                        }
                    }
                }
                { // BuiltInCategory 열거형 테이블 INSERT 쿼리 생성 - 열겨형키값 총 3482개, DisplayName 이 없는 열거형 키 12개, enum alias 중복값 ??개 
                    // DisplayName이 있는 열거형 타입은 InternalName, DisplayName 으로 구분한다 
                    List<string> lines = new List<string>();
                    int iEnum;
                    string InternalName;
                    string DisplayName;
                    int iTotal = Enum.GetValues(typeof(BuiltInCategory)).Length;
                    List<BuiltInCategory> DisplayNameMissing = new List<BuiltInCategory>();
                    List<string> InternalNames = new List<string>(), duplicates = new List<string>();
                    BuiltInCategoryDTO dto;
                    foreach (BuiltInCategory enumval in Enum.GetValues(typeof(BuiltInCategory)))
                    {
                        try // iEnum, InternalName 두값은 필수이고 DisplayName은 없는경우도 있음. 
                        {
                            // 1. iEnum 
                            iEnum = (int)enumval;                                                 // -2000011 

                            // 2. InternalName 
                            InternalName = enumval.ToString();                                    // "OST_Walls" (일반적으로 InternalName으로 부른다) 
                            if (InternalNames.Contains(InternalName))
                            {
                                duplicates.Add(InternalName);
                                continue; // InternalName 이 Key값이므로 중복되면 안된다 
                            }
                            else
                            {
                                InternalNames.Add(InternalName);
                            }

                            // 3. DisplayName 
                            try
                            {
                                DisplayName = LabelUtils.GetLabelFor(enumval).Replace("\'", "\'\'");  // "Walls" (Display Name 또는 User-Visible Name) 
                            }
                            catch (Exception ex2)
                            {
                                DisplayNameMissing.Add(enumval);
                                DisplayName = null;
                                // LabelUtils.GetLabelFor() 함수는 DisplayName 이 없는 열거형 값은 예외를 발생시킨다 
                                // 열거형 값들중엔 DisplayName 이 없는 경우도 있다 
                                // LabelUtils.GetLabelFor() 함수에서 DisplayName 없는 경우를 반환값을 통해 알려주면 좋은데 예외를 발생시키므로 
                                // 예외를 통해 DisplayName 이 없다는걸 구분할수밖에 없다 
                                // 우리가 생각하는 일반적인 예외라고 볼순없다 단지 DisplayName 이 없다는 의미이므로 DB에는 그냥 NULL 을 넣으면된다 
                                //Log.d($"DisplayName 없음 LabelUtils.GetLabelFor({enumval})");
                            }

                            // 
                            dto = new BuiltInCategoryDTO();
                            dto.Value = iEnum;
                            dto.InternalName = InternalName;
                            dto.DisplayName = DisplayName;
                            enumTypes.lstBuiltInCategoryDTO.Add(dto);
                        }
                        catch (Exception ex1)
                        {
                            Log.d(ex1);
                        }
                    }
                }

                { // json 저장 
                    var options = new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.HangulSyllables)
                    };
                    string json = System.Text.Json.JsonSerializer.Serialize<EnumTypes>(enumTypes, options);
                    File.WriteAllText(jsonPath, json);
                }

                Log.d();
            }
            catch (Exception ex)
            {
                Log.d("◆◆◆◆ 예외!!! ◆◆◆◆ " + ex);
            }
        }




        ////////////////////////////////////////////////////////////////////////
        // Dictionary에 담아서 sqlite에 저장 
        public static async Task InsertAsync(Dictionary<string, string> dict)
        {
            if (dict == null || dict.Count == 0)
                return;
            try
            {
                await Task.Run(() =>
                {
                    try
                    {
                        using (var conn = new SqliteConnection(connectionString))
                        {
                            conn.Open();
                            using (var transaction = conn.BeginTransaction())
                            {
                                string query = $@"INSERT INTO T6_Parameter ({fields.UniqueId.ToString()}, {fields.ElementId.ToString()}, {fields.Key.ToString()}, {fields.Value.ToString()}) VALUES (@{fields.UniqueId.ToString()}, @{fields.ElementId.ToString()}, @{fields.Key.ToString()}, @{fields.Value.ToString()});";
                                using (SqliteCommand command = new SqliteCommand(query, conn, transaction))
                                {
                                    SqliteParameter UniqueIdParam = new SqliteParameter($"@{fields.UniqueId.ToString()}", SqliteType.Text);
                                    SqliteParameter ElementIdParam = new SqliteParameter($"@{fields.ElementId.ToString()}", SqliteType.Text);
                                    SqliteParameter KeyParam = new SqliteParameter($"@{fields.Key.ToString()}", SqliteType.Text);
                                    SqliteParameter ValueParam = new SqliteParameter($"@{fields.Value.ToString()}", SqliteType.Text);

                                    SqliteParameter paramUniqueId = command.Parameters.Add(UniqueIdParam);
                                    SqliteParameter paramElementId = command.Parameters.Add(ElementIdParam);
                                    SqliteParameter paramKey = command.Parameters.Add(KeyParam);
                                    SqliteParameter paramValue = command.Parameters.Add(ValueParam);

                                    int affectRows;
                                    UniqueIdParam.Value = dict[fields.UniqueId.ToString()];
                                    ElementIdParam.Value = dict[fields.ElementId.ToString()];
                                    foreach (var kvp in dict)
                                    {
                                        KeyParam.Value = kvp.Key;
                                        ValueParam.Value = kvp.Value ?? (object)DBNull.Value; // Null 방어 코드 
                                        affectRows = command.ExecuteNonQuery(); // ExecuteNonQueryAsync()는 이름만 Async이고 비동기가 아님. 그냥 ExecuteNonQuery() 사용해야함. 
                                    }
                                }
                                transaction.Commit();
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.d(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Log.d(ex);
            }
        } // InsertAsync(Dictionary<string, string> dict) 
    }
}
