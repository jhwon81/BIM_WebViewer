
using Autodesk.Revit.DB;
using Common_glTF_Exporter;
using Common_glTF_Exporter.Utils;
using Microsoft.Data.Sqlite;
using RED;
using RevitExporter;
using RevitDataExport.DTO;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using System.Threading.Tasks;
using RevitDataExport.Entities;

namespace RevitDataExport
{
    /// <summary>
    /// 형상정보 추출, 속성정보 추출 두가지로 분류 
    /// </summary>

    // RvtFileDTO: Document, Element, Parameter 
    // 형상정보: gltf/glb 
    // 속성정보: SqliteHelper, MssqlHelper, Json 



    ////////////////////////////////////////////////////
    // 속성정보 저장 (형상정보는 나중에 추가하자) 
    public interface IRevitModelExporter
    {
        void Export(RvtFileDTO dto);
    }

    // DB 저장  MSSQL, sqlite, ORACLE, MySQL 등... 
    public interface IDatabaseExporter : IRevitModelExporter
    { // DB 초기화 - 테이블 생성, 열거형 타입 데이터 저장 완료 보장하여 RvtFileDTO 저장 할수있게 세팅 
        void EnsureDatabaseReady();
    }

    // 파일 저장  Json, XML, csv 등... 
    public interface IFileExporter : IRevitModelExporter
    {
    }

    public class JsonExporter : IFileExporter
    {
        public void Export(EnumTypesDTO dto)
        {
        }
        public void Export(RvtFileDTO dto)
        {
        }
    }


    // IRevitDataExporter 는 IExportContext 형상정보 추출인데 속성만 
    public class SqliteExporter : IDatabaseExporter
    {
        public void EnsureDatabaseReady()
        {
            if (SqliteHelper.CreateDatabaseAndTablesAndSeedIfNotExist(SqliteHelper.DbPath))
            {
            }
        }
        public void Export(RvtFileDTO dto)
        {
            SqliteHelper.CommitWithSQL(dto);
        }
    }

    public class MssqlExporter : IDatabaseExporter
    {
        public void EnsureDatabaseReady()
        {
            Stopwatch sw = new Stopwatch();
            sw.Start();
            if (MssqlHelper.IsExistEnumTableAndData() == false)
            { // 테이블은 모두 생성된걸로 가정하고 Enum 데이터들만 채워준다    테이블이 없는경우 EF6 Migration을 수행해야한다 
                MssqlHelper.ToDB(ExportContextDTO.enumTypesDTO);
            }
            Log.d($"EnsureDatabaseReady() Elapsed : {sw.Elapsed.ToString()}");
        }
        public void Export(RvtFileDTO dto)
        {
            Stopwatch sw = new Stopwatch();
            sw.Start();
            bool bToDB_bulk = true;
            if (bToDB_bulk)
            {
                MssqlHelper.ToDB_bulk(dto);
            }
            else
            {
                MssqlHelper.ToDB(dto);
            }
            Log.d($"Export(RvtFileDTO) Elapsed : {sw.Elapsed.ToString()}");
        }
    }



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // MSSQL - Entity Framework 6.52 사용하여 저장 
    public static class MssqlHelper
    {
        static string _ConnectionString = null;
        static string ConnectionString
        {
            get
            {
                if (_ConnectionString == null)
                {
                    string JsonPath = Path.GetFullPath(Path.Combine(MySettings.ExecuteDir, "Data", "ConnectionString.json"));
                    Dictionary<string, string> dict = JsonHelper.GetConnectionString(JsonPath);
                    _ConnectionString = dict["ConnectionString"];
                }
                return _ConnectionString;
            }
        }

        // 딕셔너리를 디비인덱스처럼 사용 
        // 
        static Dictionary<string, int> dictStorageType { get; set; }            // StorageType.Name, StorageTypeDbId 
        static Dictionary<string, int> dictBip { get; set; }                    // BuiltInParameter.InternalName, BuiltInParameterDbId 
        static Dictionary<string, int> dictBic { get; set; }                    // BuiltInCategory.InternalName, BuiltInCategoryDbId 
        static Dictionary<string, int> dictFile { get; set; }                   // File.Path, FileDbId 
        static Dictionary<int, Dictionary<int, int>> dictElement { get; set; }  // FileDbId, ElementId.IntegerValue, ElementDbId 

        static MssqlHelper()
        {
        }

        public static bool IsExistEnumTableAndData()
        {
            bool bRes = false;
            int cntSt, cntBip, cntBic;
            using (var ctx = new RevitDbContext(ConnectionString))
            { // 2. Enum 테이블 존재와 데이터가 제대로 있는지 확인 - StorageType(5개), BuiltInParameter(3454개), BuiltInCategory(1189) 
                cntSt = ctx.StorageTypes.Count();
                cntBip = ctx.BuiltInParameters.Count();
                cntBic = ctx.BuiltInCategories.Count();
            } // using (var ctx = new RevitDbContext(ConnectionString)) 
            if (cntSt == 5 && cntBip == 3454 && cntBic == 1189)
                bRes = true;
            return bRes;
        }

        public static void ToDB(EnumTypesDTO enumTypes)
        {
            int iSaveChanges;
            using (var ctx = new RevitDbContext(ConnectionString))
            {
                try
                {
                    { // 1. Enum - StorageType 
                        List<StorageTypeDTO> lst = enumTypes.lstStorageTypeDTO;
                        StorageTypeDTO dto;
                        DbSet<RevitDataExport.Entities.StorageType> dbSet = ctx.StorageTypes;
                        RevitDataExport.Entities.StorageType st;
                        List<RevitDataExport.Entities.StorageType> lstStorageType = new List<RevitDataExport.Entities.StorageType>();
                        for (int i = 0; i < lst.Count; i++)
                        {
                            dto = lst[i];
                            st = new RevitDataExport.Entities.StorageType();
                            st.Value = dto.Value;
                            st.Name = dto.Name;
                            lstStorageType.Add(st);
                        }
                        var res = dbSet.AddRange(lstStorageType);
                        iSaveChanges = ctx.SaveChanges();
                        dictStorageType = ctx.StorageTypes.ToDictionary(x => x.Name, x => x.Id); // StorageType: Name -> Id 
                        Log.d($"StorageType: {lst.Count}개 저장완료.");
                    }

                    { // 2. Enum - BuiltInParameterDefinition 
                        List<BuiltInParameterDTO> lst = enumTypes.lstBuiltInParameterDTO;
                        BuiltInParameterDTO dto;
                        DbSet<BuiltInParameterDefinition> dbSet = ctx.BuiltInParameters;
                        BuiltInParameterDefinition bip;
                        List<BuiltInParameterDefinition> lstBip = new List<BuiltInParameterDefinition>();
                        for (int i = 0; i < lst.Count; i++)
                        {
                            try
                            {
                                dto = lst[i];
                                bip = new BuiltInParameterDefinition();
                                bip.Value = dto.Value;
                                bip.InternalName = dto.InternalName;
                                bip.DisplayName = dto.DisplayName; // null 가능  (DisplayName 이 null 이면 StorageType 도 null 이다) 
                                if (dto.StorageType != null && dto.StorageType.Name != null && dictStorageType.TryGetValue(dto.StorageType.Name, out int stDbId))
                                {
                                    bip.StDbId = stDbId;
                                }
                                else
                                {
                                    bip.StDbId = null;
                                }
                                lstBip.Add(bip);
                            }
                            catch (Exception ex)
                            {
                                Log.d(ex);
                            }
                        }
                        var res = dbSet.AddRange(lstBip);
                        iSaveChanges = ctx.SaveChanges();
                        dictBip = ctx.BuiltInParameters.ToDictionary(x => x.InternalName, x => x.Id); // BuiltInParameter: InternalName -> Id 
                        Log.d($"BuiltInParameter: {lst.Count}개 저장완료.");
                    }

                    { // 3. Enum - BuiltInCategoryDefinition 
                        List<BuiltInCategoryDTO> lst = enumTypes.lstBuiltInCategoryDTO;
                        BuiltInCategoryDTO dto;
                        DbSet<BuiltInCategoryDefinition> dbSet = ctx.BuiltInCategories;
                        BuiltInCategoryDefinition bic;
                        List<BuiltInCategoryDefinition> lstBic = new List<BuiltInCategoryDefinition>();
                        for (int i = 0; i < lst.Count; i++)
                        {
                            try
                            {
                                dto = lst[i];
                                bic = new BuiltInCategoryDefinition();
                                bic.Value = dto.Value;
                                bic.InternalName = dto.InternalName;
                                bic.DisplayName = dto.DisplayName;
                                lstBic.Add(bic);
                            }
                            catch (Exception ex)
                            {
                                Log.d(ex);
                            }
                        }
                        var res = dbSet.AddRange(lstBic);
                        iSaveChanges = ctx.SaveChanges();
                        dictBic = ctx.BuiltInCategories.ToDictionary(x => x.InternalName, x => x.Id); // BuiltInCategory: InternalName -> Id 
                        Log.d($"BuiltInCategory: {lst.Count}개 저장완료.");
                    }
                } // 1. Enum 
                catch (Exception ex)
                {
                    Log.d(ex);
                }
            }
            Log.d($"완료");
        }

        public static void ToDB(RvtFileDTO rvtFileDTO)
        {
            int iSaveChanges;
            string rvtPath;
            using (var ctx = new RevitDbContext(ConnectionString))
            {
                {
                    bool bHasChanges = ctx.ChangeTracker.HasChanges();
                    bool bProxyCreationEnabled = ctx.Configuration.ProxyCreationEnabled;
                    bool bLazyLoadingEnabled = ctx.Configuration.LazyLoadingEnabled;
                    bool bValidateOnSaveEnabled = ctx.Configuration.ValidateOnSaveEnabled;
                    bool bAutoDetectChangesEnabled = ctx.Configuration.AutoDetectChangesEnabled;
                    bool bEnsureTransactionsForFunctionsAndCommands = ctx.Configuration.EnsureTransactionsForFunctionsAndCommands;
                    bool bDisableFilterOverProjectionSimplificationForCustomFunctions = ctx.Configuration.DisableFilterOverProjectionSimplificationForCustomFunctions;
                    bool bUseDatabaseNullSemantics = ctx.Configuration.UseDatabaseNullSemantics;
                    string ConnectionConnectionString = ctx.Database.Connection.ConnectionString;
                    Log.d($"bHasChanges: {bHasChanges}");
                    Log.d($"bProxyCreationEnabled: {bProxyCreationEnabled}");
                    Log.d($"bLazyLoadingEnabled: {bLazyLoadingEnabled}");
                    Log.d($"bValidateOnSaveEnabled: {bValidateOnSaveEnabled}");
                    Log.d($"bAutoDetectChangesEnabled: {bAutoDetectChangesEnabled}");
                    Log.d($"bEnsureTransactionsForFunctionsAndCommands: {bEnsureTransactionsForFunctionsAndCommands}");
                    Log.d($"bDisableFilterOverProjectionSimplificationForCustomFunctions: {bDisableFilterOverProjectionSimplificationForCustomFunctions}");
                    Log.d($"bUseDatabaseNullSemantics: {bUseDatabaseNullSemantics}");
                    Log.d($"ConnectionConnectionString: {ConnectionConnectionString}");
                    ctx.Configuration.AutoDetectChangesEnabled = false;
                    Log.d($"ctx.Configuration.AutoDetectChangesEnabled: {ctx.Configuration.AutoDetectChangesEnabled}");
                }
                { // 4. File 
                    RvtFile rvtFile = new RvtFile(), rvtFile2;
                    rvtPath = rvtFile.Path = rvtFileDTO.Path;
                    rvtFile.Name = rvtFileDTO.Name;
                    rvtFile2 = ctx.Files.Add(rvtFile);
                    iSaveChanges = ctx.SaveChanges(); // 아래 코드에서 FileDbId를 조회하므로 파일정보를 먼저 DB에 저장헤야함 
                    dictFile = ctx.Files.ToDictionary(x => x.Path, x => x.Id);
                    Log.d($"File: 1개 저장완료.");
                }

                { // 5. Element 
                    List<ElementDTO> lstElement = rvtFileDTO.lstElementDTO;
                    ElementDTO elemDTO;
                    RvtElement rvtElem;
                    List<RvtElement> lstRvtElements = new List<RvtElement>();
                    { // test 
                        var lst = lstElement.Select(e => e.ElementId).Distinct();
                        int cnt = lst.Count();
                    }
                    for (int i1 = 0; i1 < lstElement.Count; i1++)
                    {
                        try
                        {
                            elemDTO = lstElement[i1];
                            rvtElem = new RvtElement();
                            rvtElem.FileDbId = dictFile[rvtFileDTO.Path];
                            rvtElem.ElementId = elemDTO.ElementId;
                            rvtElem.UniqueId = elemDTO.UniqueId;
                            rvtElem.Name = elemDTO.Name;
                            rvtElem.BicDbId = dictBic[elemDTO.CategoryName];
                            rvtElem.bboxMinX = elemDTO.BBoxMinPt?.X; // double? 타입 
                            rvtElem.bboxMinY = elemDTO.BBoxMinPt?.Y; // double? 타입 
                            rvtElem.bboxMinZ = elemDTO.BBoxMinPt?.Z; // double? 타입 
                            rvtElem.bboxMaxX = elemDTO.BBoxMaxPt?.X; // double? 타입 
                            rvtElem.bboxMaxY = elemDTO.BBoxMaxPt?.Y; // double? 타입 
                            rvtElem.bboxMaxZ = elemDTO.BBoxMaxPt?.Z; // double? 타입 
                            lstRvtElements.Add(rvtElem);
                        }
                        catch (Exception ex)
                        {
                            Log.d(ex);
                        }
                    }
                    try
                    {
                        var res = ctx.Elements.AddRange(lstRvtElements);
                        iSaveChanges = ctx.SaveChanges(); // 아래 코드에서 ElementDbId를 조회하므로 Element정보를 먼저 DB에 저장헤야함 
                        //dictElement = ctx.Elements.GroupBy(x => x.FileDbId).ToDictionary(g => g.Key, g => g.ToDictionary(x => x.ElementId, x => x.Id)); // ElementDbId : FileDbId -> ElementId -> Id 
                    }
                    catch (Exception ex)
                    {
                        Log.d(ex);
                    }
                    Log.d($"Element: {lstRvtElements.Count}개 저장완료.");
                }

                { // 6. Parameter 
                    List<ElementDTO> lstElement = rvtFileDTO.lstElementDTO;
                    ElementDTO elemDTO;
                    List<ParameterDTO> lstParam;
                    ParameterDTO paramDTO;
                    ElementParameter rvtParam;
                    int fileDbId = dictFile[rvtPath];
                    List<ElementParameter> lstElementParameters = new List<ElementParameter>();
                    for (int i1 = 0; i1 < lstElement.Count; i1++)
                    {
                        elemDTO = lstElement[i1];
                        lstParam = elemDTO.Parameters;
                        for (int i2 = 0; i2 < lstParam.Count; i2++)
                        {
                            try
                            {
                                paramDTO = lstParam[i2];
                                rvtParam = new ElementParameter();
                                rvtParam.ElementDbId = dictElement[fileDbId][elemDTO.ElementId];
                                rvtParam.BipDbId = dictBip[paramDTO.BuiltInParameter];
                                rvtParam.Value = paramDTO.Value; // "1i7byBLIP1Te$B05SH8GaY"
                                lstElementParameters.Add(rvtParam);
                            }
                            catch (Exception ex)
                            {
                                Log.d(ex);
                            }
                        }
                    }
                    try
                    {
                        var res = ctx.Parameters.AddRange(lstElementParameters);
                        iSaveChanges = ctx.SaveChanges();
                    }
                    catch (Exception ex)
                    {
                        Log.d(ex);
                    }
                    Log.d($"Parameter: {lstElementParameters.Count}개 저장완료.");
                }
            }
        } // ToDB(RvtFileDTO) 

        public static void ToDB_bulk(RvtFileDTO rvtFileDTO)
        {
            int iSaveChanges;
            string rvtPath;
            using (var ctx = new RevitDbContext(ConnectionString))
            {
                bool bLogDbContextConfig = false;
                if (bLogDbContextConfig)
                {
                    bool bHasChanges = ctx.ChangeTracker.HasChanges();
                    bool bProxyCreationEnabled = ctx.Configuration.ProxyCreationEnabled;
                    bool bLazyLoadingEnabled = ctx.Configuration.LazyLoadingEnabled;
                    bool bValidateOnSaveEnabled = ctx.Configuration.ValidateOnSaveEnabled;
                    bool bAutoDetectChangesEnabled = ctx.Configuration.AutoDetectChangesEnabled;
                    bool bEnsureTransactionsForFunctionsAndCommands = ctx.Configuration.EnsureTransactionsForFunctionsAndCommands;
                    bool bDisableFilterOverProjectionSimplificationForCustomFunctions = ctx.Configuration.DisableFilterOverProjectionSimplificationForCustomFunctions;
                    bool bUseDatabaseNullSemantics = ctx.Configuration.UseDatabaseNullSemantics;
                    string ConnectionConnectionString = ctx.Database.Connection.ConnectionString;
                    Log.d($"bHasChanges: {bHasChanges}");
                    Log.d($"bProxyCreationEnabled: {bProxyCreationEnabled}");
                    Log.d($"bLazyLoadingEnabled: {bLazyLoadingEnabled}");
                    Log.d($"bValidateOnSaveEnabled: {bValidateOnSaveEnabled}");
                    Log.d($"bAutoDetectChangesEnabled: {bAutoDetectChangesEnabled}");
                    Log.d($"bEnsureTransactionsForFunctionsAndCommands: {bEnsureTransactionsForFunctionsAndCommands}");
                    Log.d($"bDisableFilterOverProjectionSimplificationForCustomFunctions: {bDisableFilterOverProjectionSimplificationForCustomFunctions}");
                    Log.d($"bUseDatabaseNullSemantics: {bUseDatabaseNullSemantics}");
                    Log.d($"ConnectionConnectionString: {ConnectionConnectionString}");
                    ctx.Configuration.AutoDetectChangesEnabled = false; // EF 엔티티 추적 끔   default: true 
                    Log.d($"ctx.Configuration.AutoDetectChangesEnabled: {ctx.Configuration.AutoDetectChangesEnabled}");
                }

                { // 4. File 
                    RvtFile rvtFile = new RvtFile(), rvtFile2;
                    rvtPath = rvtFile.Path = rvtFileDTO.Path;
                    rvtFile.Name = rvtFileDTO.Name;
                    rvtFile2 = ctx.Files.Add(rvtFile);
                    iSaveChanges = ctx.SaveChanges(); // 아래 코드에서 FileDbId를 조회하므로 파일정보를 먼저 DB에 저장헤야함 
                    dictFile = ctx.Files.ToDictionary(x => x.Path, x => x.Id);
                    Log.d($"File: 1개 저장완료.");
                }

                { // 5. Element 
                    List<ElementDTO> lstElementDTO = rvtFileDTO.lstElementDTO;
                    DataTable table = new DataTable();
                    table.Columns.Add("FileDbId", typeof(int));
                    table.Columns.Add("ElementId", typeof(int));
                    table.Columns.Add("UniqueId", typeof(string));
                    table.Columns.Add("BicDbId", typeof(int));
                    table.Columns.Add("Name", typeof(string));
                    table.Columns.Add("bboxMinX", typeof(double)).AllowDBNull = true;
                    table.Columns.Add("bboxMinY", typeof(double)).AllowDBNull = true;
                    table.Columns.Add("bboxMinZ", typeof(double)).AllowDBNull = true;
                    table.Columns.Add("bboxMaxX", typeof(double)).AllowDBNull = true;
                    table.Columns.Add("bboxMaxY", typeof(double)).AllowDBNull = true;
                    table.Columns.Add("bboxMaxZ", typeof(double)).AllowDBNull = true;
                    int fileDbId = dictFile[rvtFileDTO.Path];
                    int bicDbId;
                    DataRow row;
                    ElementDTO dto;
                    for (int i = 0; i < lstElementDTO.Count; i++)
                    {
                        dto = lstElementDTO[i];
                        row = table.NewRow();
                        try
                        {
                            bicDbId = dictBic[dto.CategoryName];
                            row["FileDbId"] = fileDbId;
                            row["ElementId"] = dto.ElementId;
                            row["UniqueId"] = dto.UniqueId;
                            row["BicDbId"] = bicDbId;
                            row["Name"] = dto.Name;
                            row["bboxMinX"] = dto.BBoxMinPt != null ? (object)dto.BBoxMinPt.X : DBNull.Value;
                            row["bboxMinY"] = dto.BBoxMinPt != null ? (object)dto.BBoxMinPt.Y : DBNull.Value;
                            row["bboxMinZ"] = dto.BBoxMinPt != null ? (object)dto.BBoxMinPt.Z : DBNull.Value;
                            row["bboxMaxX"] = dto.BBoxMaxPt != null ? (object)dto.BBoxMaxPt.X : DBNull.Value;
                            row["bboxMaxY"] = dto.BBoxMaxPt != null ? (object)dto.BBoxMaxPt.Y : DBNull.Value;
                            row["bboxMaxZ"] = dto.BBoxMaxPt != null ? (object)dto.BBoxMaxPt.Z : DBNull.Value;
                            table.Rows.Add(row);
                        }
                        catch (Exception ex)
                        {
                            Log.d(ex);
                        }
                    }
                    try
                    {
                        using (SqlBulkCopy bulkCopy = new SqlBulkCopy(ConnectionString))
                        {
                            bulkCopy.DestinationTableName = "dbo.T5_Element";
                            bulkCopy.ColumnMappings.Add("FileDbId", "FileDbId");
                            bulkCopy.ColumnMappings.Add("ElementId", "ElementId");
                            bulkCopy.ColumnMappings.Add("UniqueId", "UniqueId");
                            bulkCopy.ColumnMappings.Add("BicDbId", "BicDbId");
                            bulkCopy.ColumnMappings.Add("Name", "Name");
                            bulkCopy.ColumnMappings.Add("bboxMinX", "bboxMinX");
                            bulkCopy.ColumnMappings.Add("bboxMinY", "bboxMinY");
                            bulkCopy.ColumnMappings.Add("bboxMinZ", "bboxMinZ");
                            bulkCopy.ColumnMappings.Add("bboxMaxX", "bboxMaxX");
                            bulkCopy.ColumnMappings.Add("bboxMaxY", "bboxMaxY");
                            bulkCopy.ColumnMappings.Add("bboxMaxZ", "bboxMaxZ");
                            bulkCopy.BatchSize = 5000;
                            bulkCopy.BulkCopyTimeout = 300;
                            bulkCopy.WriteToServer(table);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.d(ex);
                    }
                    dictElement = ctx.Elements.GroupBy(x => x.FileDbId).ToDictionary(g => g.Key, g => g.ToDictionary(x => x.ElementId, x => x.Id));
                    Log.d($"Element: {table.Rows.Count}개 저장완료.");
                }

                { // 6. Parameter 
                    List<ElementDTO> lstElementDTO = rvtFileDTO.lstElementDTO;
                    ElementDTO elemDTO;
                    List<ParameterDTO> lstParamDTO;
                    ParameterDTO paramDTO;
                    DataTable table = new DataTable();
                    table.Columns.Add("ElementDbId", typeof(int));
                    table.Columns.Add("BipDbId", typeof(int));
                    table.Columns.Add("Value", typeof(string));
                    int fileDbId = dictFile[rvtPath];
                    int ElementDbId = -1;
                    int BipDbId = -1;
                    string Value;
                    for (int i1 = 0; i1 < lstElementDTO.Count; i1++)
                    {
                        elemDTO = lstElementDTO[i1];
                        lstParamDTO = elemDTO.Parameters;
                        for (int i2 = 0; i2 < lstParamDTO.Count; i2++)
                        {
                            paramDTO = lstParamDTO[i2];
                            try
                            {
                                ElementDbId = dictElement[fileDbId][elemDTO.ElementId];
                            }
                            catch (Exception ex1)
                            {
                                Log.d(ex1);
                                ElementDbId = -1; // 예외발생시 이전값이 유지되므로 -1을 강제 대입 
                            }
                            try
                            {
                                BipDbId = dictBip[paramDTO.BuiltInParameter];
                            }
                            catch (Exception ex1)
                            {
                                Log.d(ex1);
                                BipDbId = -1; // 예외발생시 이전값이 유지되므로 -1을 강제 대입 
                            }
                            Value = paramDTO.Value;
                            table.Rows.Add(ElementDbId, BipDbId, Value);
                        }
                    }
                    try
                    {
                        using (SqlBulkCopy bulkCopy = new SqlBulkCopy(ConnectionString))
                        {
                            bulkCopy.DestinationTableName = "dbo.T6_Parameter";
                            bulkCopy.ColumnMappings.Add("ElementDbId", "ElementDbId");
                            bulkCopy.ColumnMappings.Add("BipDbId", "BipDbId");
                            bulkCopy.ColumnMappings.Add("Value", "Value");
                            bulkCopy.BatchSize = 5000;
                            bulkCopy.BulkCopyTimeout = 300;
                            bulkCopy.WriteToServer(table);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.d(ex);
                    }
                    Log.d($"Parameter: {table.Rows.Count}개 저장완료.");
                }
            }
        } // ToDB_bulk(RvtFileDTO) 
    } // class MssqlHelper 

    // Sqlite - SQL 사용하여 저장 
    public static class SqliteHelper
    {
        public static string Space { get; }
        public static string SQL_NULL { get; }
        public static string SqlDir { get; }
        public static bool bShouldPrependTimeStampToFilename { get; }
        public static string dbFileNameWithoutExt { get; }
        public static string DbPath { get; }
        public static string ConnectionString { get; }
        public static string create_table_sql_path { get; }
        public static string insert_enum_sql_path { get; }
        static SqliteHelper()
        {
            Log.d();
            Space = "    ";
            SQL_NULL = "NULL";
            SqlDir = Path.GetFullPath(Path.Combine(MySettings.ExecuteDir, "Data"));
            dbFileNameWithoutExt = "RVT_DATA";
            bShouldPrependTimeStampToFilename = MySettings.Values.bShouldPrependTimeStampToFilename;
            string sDateTime = DateTime.Now.ToString("yyMMdd_HHmmss_fff", Globals.ci);
            string FileName = bShouldPrependTimeStampToFilename ? $"{sDateTime} {dbFileNameWithoutExt}" : dbFileNameWithoutExt;
            DbPath = Path.GetFullPath(Path.Combine(MySettings.OutputDir, FileName + ".db"));
            ConnectionString = $"Data Source = {DbPath}";
            if (!Directory.Exists(SqlDir))
                Directory.CreateDirectory(SqlDir);
            create_table_sql_path = Path.GetFullPath(Path.Combine(SqlDir, "CREATE_TABLE.sql"));
            insert_enum_sql_path = Path.GetFullPath(Path.Combine(SqlDir, "INSERT_EnumType.sql"));
        }
        //////////////////////////////////////////////////////////

        public enum fields
        {
            UniqueId,
            ElementId,
            Key,
            Value
        }
        //////////////////////////////////////////////////////////




        /// <summary>
        /// rvtFileDTO에 저장된 File, Elements, Parameters 의 데이터를 SQL 쿼리문으로 일괄생성후 sqlite에 일괄 저장한다 
        /// 
        /// </summary>
        public static void CommitWithSQL(RvtFileDTO rvtFileDTO)
        { // Sqlite에 INSERT 
            List<string> lstSql = new List<string>();

            try
            {
                string path;
                { // 1. INSERT - File 정보 
                    path = rvtFileDTO.Path;
                    string Name = rvtFileDTO.Name;
                    lstSql.Add($"INSERT INTO T4_File(Path, Name) VALUES('{path}', '{Name}');");
                }
                { // 2. INSERT - Element 정보 
                    List<ElementDTO> elements = rvtFileDTO.lstElementDTO;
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
                        $"VALUES ((SELECT Id FROM T4_File WHERE Path = '{path}'), {ElementId}, '{UniqueId}', " +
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
                                lstSql.Add($"INSERT INTO T6_Parameter (ElementDbId, BipDbId, Value) SELECT elem.Id, param.Id, '{ParamValue}' FROM T5_Element AS elem CROSS JOIN T2_BuiltInParameter AS param WHERE elem.FileDbId = (SELECT Id FROM T4_File WHERE Path = '{path}') AND elem.ElementId = {iElementId} AND param.InternalName = '{ParamInternalName}';");
                            }
                        } // Parameter 
                    }
                    lstSql.Insert(0, "BEGIN TRANSACTION;");
                    lstSql.Add("COMMIT;");
                } // Element 

                if (MySettings.Values.bExportModelDataToSQL)
                { // sql 쿼리문 파일 저장 
                    int len = lstSql.Count;
                    string fileNameWithoutExt = Path.GetFileNameWithoutExtension(path);
                    string sDateTime = DateTime.Now.ToString("yyMMdd_HHmmss_fff", Globals.ci);
                    string fileName = MySettings.Values.bShouldPrependTimeStampToFilename ? $"{sDateTime} {fileNameWithoutExt}" : fileNameWithoutExt;
                    fileName += ".sql";
                    string sql_path = Path.GetFullPath($@"{MySettings.OutputDir}\{fileName}");
                    File.WriteAllLines(sql_path, lstSql);
                    Log.d($"\"{sql_path}\" 저장");
                }
            }
            catch (Exception ex)
            {
                Log.d(ex);
            }

            { // sqlite 에 저장 
                string sql;
                try
                {
                    sql = string.Join(Environment.NewLine, lstSql);
                    using (var conn = new SqliteConnection(ConnectionString))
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
        } // CommitWithSQL(RvtFileDTO rvtFileDTO) 


        public static bool CreateDatabaseAndTablesAndSeedIfNotExist(string db_path) // db_path 파일(sqlite)이 없으면 파일생성, 테이블생성, 열거형데이터삽입 
        {
            bool bRes = false;
            try
            {
                if (File.Exists(SqliteHelper.DbPath))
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
                                insert_enum_sql = EnumTypes_INSERT_Sql(ExportContextDTO.enumTypesDTO); // Revit api code 로 열거형 타입들의 정보를 저장 
                                File.WriteAllText(insert_enum_sql_path, insert_enum_sql);
                            }
                        }

                        sql = $@"{create_table_sql}{Environment.NewLine}{Environment.NewLine}{insert_enum_sql}";
                        try
                        { // 테이블생성, 열거형데이터삽입 쿼리 실행 
                            using (var conn = new SqliteConnection(ConnectionString))
                            {
                                conn.Open(); // db 파일 생성 
                                using (SqliteCommand command = new SqliteCommand(sql, conn))
                                {
                                    command.ExecuteNonQuery();
                                }
                                Log.d("테이블생성, 열거형데이터삽입 쿼리 실행");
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
                        throw new Exception($"\"{create_table_sql_path}\" 파일 없음");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.d(ex);
            }
            return bRes;
        } // 


        public static bool CreateDatabaseAndTablesAndSeedIfNotExist(string db_path, Document doc) // db_path 파일(sqlite)이 없으면 파일생성, 테이블생성, 열거형데이터삽입 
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
                            using (var conn = new SqliteConnection(SqliteHelper.ConnectionString))
                            {
                                conn.Open(); // db 파일 생성 
                                using (SqliteCommand command = new SqliteCommand(sql, conn))
                                {
                                    command.ExecuteNonQuery();
                                }
                                Log.d("테이블생성, 열거형데이터삽입 쿼리 실행");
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
                        throw new Exception($"\"{create_table_sql_path}\" 파일 없음");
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
        public static string EnumTypes_INSERT_Sql(EnumTypesDTO enumTypesDTO)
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
                    int? iEnum;
                    //int iTotal = Enum.GetValues(typeof(Autodesk.Revit.DB.StorageType)).Length;
                    //var DisplayNameMissing = new List<Autodesk.Revit.DB.StorageType>();
                    var lst = enumTypesDTO.lstStorageTypeDTO;
                    StorageTypeDTO dto;
                    Autodesk.Revit.DB.StorageType st;
                    for (int i = 0; i < lst.Count; i++)
                    {
                        dto = lst[i];
                        st = (Autodesk.Revit.DB.StorageType)dto.Value;
                        iEnum = dto.Value;
                        Name = dto.Name;
                        line = $"{SqliteHelper.Space}INSERT INTO {T1_Table} (Value, Name) VALUES ({iEnum}, '{Name}');";   // ex) "INSERT INTO T1_StorageType (Value, Name) VALUES (1, 'Integer');"
                        lines.Add(line);
                        Log.d(line);
                    }
                    SqlLines.AddRange(lines);
                } // StorageType 

                { // BuiltInParameter 열거형 테이블 INSERT 쿼리 생성 - 열겨형키값 총 3494개, DisplayName 이 없는 열거형 키 12개, enum alias 중복값 40개  누락개수 52개이므로  3494 - 52 = 3442가 된다. DB에 정상등록 3442 개이므로 DB에 정상등록됨. 
                    // DisplayName이 있는 열거형 타입은 InternalName, DisplayName 으로 구분한다 
                    // DiaplayName이 없는 열거형이름은 doc.get_TypeOfStorage()에서도 예외발생. 존재하지 않는 열거형인것같은데 Enum.GetValues(typeof(BuiltInParameter))에서는 왜 존재하는걸로 나오냐.. 
                    // 열거형에 DisplayName이 없으면 StorageType도 없음.  이걸 db에 넣어야하나 말아야하나.. 
                    List<string> lines = new List<string>();
                    string line;
                    int? iEnum;
                    string InternalName;
                    int? iStorageType;
                    string DisplayName, DisplayNameSql;
                    int iTotal = Enum.GetValues(typeof(BuiltInParameter)).Length;
                    var lst = enumTypesDTO.lstBuiltInParameterDTO;
                    BuiltInParameterDTO dto;
                    BuiltInParameter bip;
                    for (int i = 0; i < lst.Count; i++)
                    {
                        try
                        {
                            dto = lst[i];
                            bip = (BuiltInParameter)dto.Value;
                            iEnum = (int)dto.Value;                 // 1. Enum 
                            InternalName = dto.InternalName;        // 2. InternalName 
                            DisplayName = dto.DisplayName;          // 3. DisplayName 
                            DisplayNameSql = $"'{DisplayName}'" ?? SqliteHelper.SQL_NULL;
                            iStorageType = dto.StorageType.Value;   // 4. StorageType 
                            line = $"{Space}INSERT INTO {T2_Table} (Value, InternalName, DisplayName, StDbId) SELECT {iEnum}, '{InternalName}', {DisplayNameSql}, st.Id FROM {T1_Table} st WHERE st.Value = '{iStorageType}';";
                            lines.Add(line);
                        }
                        catch (Exception ex)
                        {
                            Log.d(ex);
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
                    var lst = enumTypesDTO.lstBuiltInCategoryDTO;
                    BuiltInCategoryDTO dto;
                    BuiltInCategory bic;
                    for (int i = 0; i < lst.Count; i++)
                    {
                        dto = lst[i];
                        bic = (BuiltInCategory)dto.Value;
                        iEnum = dto.Value;
                        InternalName = dto.InternalName;
                        DisplayName = dto.DisplayName;
                        DisplayNameSql = $"'{DisplayName}'" ?? SqliteHelper.SQL_NULL;
                        line = $"{Space}INSERT INTO {T3_Table} (Value, InternalName, DisplayName) VALUES({iEnum}, '{InternalName}', {DisplayNameSql});";
                        lines.Add(line);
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
                    var DisplayNameMissing = new List<Autodesk.Revit.DB.StorageType>();
                    foreach (Autodesk.Revit.DB.StorageType enumval in Enum.GetValues(typeof(Autodesk.Revit.DB.StorageType)))
                    {
                        try
                        {
                            iEnum = (int)enumval;                                                                // 1 
                            Name = enumval.ToString();                                                           // "Integer" 
                            line = $"{SqliteHelper.Space}INSERT INTO {T1_Table} (Value, Name) VALUES ({iEnum}, '{Name}');";   // ex) "INSERT INTO T1_StorageType (Value, Name) VALUES (1, 'Integer');"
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
                                DisplayNameSql = SqliteHelper.SQL_NULL;
                                string msg = $"신경쓸필요없는 예외 - LabelUtils.GetLabelFor(enumval) 함수는 DisplayName 이 없는 경우 예외 발생시킨다. DisplayName 이 없는 경우도 있음. {ex2.ToString()}";
                                //Log.d(msg);
                            }

                            // 4. StorageType 
                            try
                            {
                                iStorageType = (int)doc.get_TypeOfStorage(enumval);                   // 3   'None', 'Integer', 'Double', 'String', 'ElementId'   (DisplayName이 없는 열거형이름은 여기서도 예외발생) 
                                line = $"{SqliteHelper.Space}INSERT INTO {T2_Table} (Value, InternalName, DisplayName, StDbId) SELECT {iEnum}, '{InternalName}', {DisplayNameSql}, st.Id FROM {T1_Table} st WHERE st.Value = '{iStorageType}';";
                            }
                            catch (Exception ex3)
                            {
                                StorageTypeMissing.Add(enumval);
                                line = $"{SqliteHelper.Space}INSERT INTO {T2_Table} (Value, InternalName, DisplayName, StDbId) SELECT {iEnum}, '{InternalName}', {DisplayNameSql}, NULL;";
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
                                DisplayNameSql = SqliteHelper.SQL_NULL;
                                string msg = $"신경쓸필요없는 예외 - LabelUtils.GetLabelFor(enumval) 함수는 DisplayName 이 없는 경우 예외 발생시킨다. DisplayName 이 없는 경우도 있음. {ex2.ToString()}";
                                //Log.d(msg);
                            }

                            line = $"{SqliteHelper.Space}INSERT INTO {T3_Table} (Value, InternalName, DisplayName) VALUES({iEnum}, '{InternalName}', {DisplayNameSql});";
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
                        using (var conn = new SqliteConnection(SqliteHelper.ConnectionString))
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

    public static class JsonHelper
    {
        public static void ToJson<T>(string jsonPath, T dto)
        { // json 저장 - EnumTypes, RvtFileDTO 저장 
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.Create(
                    UnicodeRanges.BasicLatin,
                    UnicodeRanges.HangulSyllables,
                    UnicodeRanges.HangulCompatibilityJamo // 자음/모음 단독 입력(예: ㅋㅋ, ㅎㅎ)도 깨짐 방지
                    )
            };
            string json = System.Text.Json.JsonSerializer.Serialize<T>(dto, options);
            File.WriteAllText(jsonPath, json);
        }

        public static T FromJson<T>(string jsonPath)
        { // json 읽기 - EnumTypes, RvtFileDTO 읽기 
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.Create(
                    UnicodeRanges.BasicLatin,
                    UnicodeRanges.HangulSyllables,
                    UnicodeRanges.HangulCompatibilityJamo // 자음/모음 단독 입력 깨짐 방지
                )
            };
            options.Converters.Add(new JsonStringEnumConverter()); // 열거형 값을 문자열로 저장 
            options.Converters.Add(new ForgeTypeIdJsonConverter()); // string <-> ForgeTypeId 변환 
            string json = File.ReadAllText(jsonPath);
            T dto = JsonSerializer.Deserialize<T>(json, options);
            return dto;
        }

        // ConnectionString.json 파일에서 ConnectionString 문자열 읽어오기 
        public static Dictionary<string, string> GetConnectionString(string JsonPath)
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.Create(
                    UnicodeRanges.BasicLatin,
                    UnicodeRanges.HangulSyllables,
                    UnicodeRanges.HangulCompatibilityJamo
                    )
            };
            options.Converters.Add(new JsonStringEnumConverter()); // 열거형 값을 문자열로 저장 
            string json = File.ReadAllText(JsonPath);
            Dictionary<string, string> dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json, options);
            return dict;
        }

    } // class 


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




    ////////////////////////////////////////////////////////////////////////////////////////////////////////////
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // Revit Model 요소들 - Document, Element, Parameter  =>  DTO 변환 
    // 이 클래스는 Autodesk.Revit.DB 의존성 
    // RvtDTOExportContext 에서 사용 
    public class ExportContextDTO  // RvtExportContext 와 병합하는게 좋을듯   --------------------------------------------
    {
        //////////////////////////////////////////////////////
        // batch 작업중에 한번만 생성 
        private static EnumTypesDTO _enumTypesDTO = null;
        public static EnumTypesDTO enumTypesDTO
        {
            get
            {
                if (_enumTypesDTO == null)
                { // EnumTypes는 단 한번만 생성 
                    _enumTypesDTO = ExportContextUtil.ExtractEnumTypes(MySettings.EnumTypes_JsonPath); // Document 객체를 얻기가 애매해서 json 파일을 역직렬화한다 
                }
                return _enumTypesDTO;
            }
        }

        //////////////////////////////////////////////////////
        private RvtFileDTO _rvtFileDTO = null;
        public RvtFileDTO rvtFileDTO
        {
            get
            {
                return _rvtFileDTO;
            }
        }


        public List<IDatabaseExporter> DbExporters { get; }



        //////////////////////////////////////////////////////
        private IDatabaseExporter _SqliteExporter = null;
        public IDatabaseExporter SqliteExporter
        {
            get
            {
                if (_SqliteExporter == null)
                {
                    _SqliteExporter = new SqliteExporter();
                }
                return _SqliteExporter;
            }
        }



        //////////////////////////////////////////////////////
        private IDatabaseExporter _MssqlExporter = null;
        public IDatabaseExporter MssqlExporter
        {
            get
            {
                if (_MssqlExporter == null)
                {
                    _MssqlExporter = new MssqlExporter();
                }
                return _MssqlExporter;
            }
        }


        //////////////////////////////////////////////////////
        // Autodesk.Revit.DB.Document DTO 객체 생성하여 반환 

        // 이거 사용하려면 ExportContextDTO와 RvtExportContext를 하나로 병합해야함 
        public ExportContextDTO(Document doc, IEnumerable<IDatabaseExporter> exporters)
        {
            if (doc == null)
                throw new ArgumentNullException(nameof(doc));
            if (exporters == null)
                throw new ArgumentNullException(nameof(exporters));

            IDatabaseExporter dbExporter;
            DbExporters = exporters.ToList();

            if (MySettings.Values.bToSqlite)
            {
                dbExporter = new SqliteExporter();
                DbExporters.Add(dbExporter);
            }
            if (MySettings.Values.bToMSSQL)
            {
                dbExporter = new MssqlExporter();
                DbExporters.Add(dbExporter);
            }

            for (int i = 0; i < DbExporters.Count; i++)
            {
                dbExporter = DbExporters[i];
                dbExporter.EnsureDatabaseReady(); // StorageType, BuiltInParameter, BuiltInCategory 열거형 데이터가 제대로 저장되어있는지 보장 
            }
        }

        public ExportContextDTO(Document doc)
        {
            if (doc == null)
                throw new ArgumentNullException(nameof(doc));

            IDatabaseExporter dbExporter;
            DbExporters = new List<IDatabaseExporter>();

            if (MySettings.Values.bToSqlite)
            {
                dbExporter = new SqliteExporter();
                DbExporters.Add(dbExporter);
            }
            if (MySettings.Values.bToMSSQL)
            {
                dbExporter = new MssqlExporter();
                DbExporters.Add(dbExporter);
            }

            for (int i = 0; i < DbExporters.Count; i++)
            {
                dbExporter = DbExporters[i];
                dbExporter.EnsureDatabaseReady(); // StorageType, BuiltInParameter, BuiltInCategory 열거형 데이터가 제대로 저장되어있는지 보장 
            }
        }

        public void AddDocument(Document doc)
        {
            _rvtFileDTO = new RvtFileDTO();
            _rvtFileDTO.Path = doc.PathName;
            _rvtFileDTO.Name = Path.GetFileName(_rvtFileDTO.Path);
            Log.d("RvtFileDTO 생성");
        }

        // Autodesk.Revit.DB.Element DTO 객체 생성 및 Element의 Parameter도 DTO 생성하여 RvtFileDTO에 append 
        public void AddElement(Element elem, View view) // view: BoundingBoxXYZ 추출에 필요함 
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

        public void Save()
        {
            bool bRemoveDuplicates = true;
            if (bRemoveDuplicates) // ElementId 가 중복되지 않도록 한다 
            {
                { // test    중복된거 확인해보자   삭제해도됨 
                    List<ElementDTO> allDuplicateElements =
                        rvtFileDTO.lstElementDTO
                        .GroupBy(dto => dto.ElementId)
                        .Where(g => g.Count() > 1)
                        .SelectMany(g => g)
                        .ToList();
                }
                // ElementId 중복 제거 
                var hashSetIds = new HashSet<int>();
                List<ElementDTO> elements = new List<ElementDTO>();
                foreach (var dto in rvtFileDTO.lstElementDTO)
                {
                    if (hashSetIds.Add(dto.ElementId)) // hashSetIds에 존재하지 않는 ElementId만 Add한다 
                    {
                        elements.Add(dto);
                    }
                }
                rvtFileDTO.lstElementDTO = elements;
            }

            IDatabaseExporter dbExporter;
            for (int i = 0; i < DbExporters.Count; i++)
            {
                dbExporter = DbExporters[i];
                dbExporter.Export(rvtFileDTO);
            }

            //// sqlite, mssql, sql, json 출력 
            //if (MySettings.Values.bToSqlite)
            //{ // Sqlite에 저장 
            //    SqliteHelper.CommitWithSQL(rvtFileDTO);
            //}
            //if (MySettings.Values.bToMSSQL)
            //{ // MSSQL에 저장 
            //    DbExporters.Export(rvtFileDTO);
            //}
            if (MySettings.Values.bExportModelDataToJson) // EnumTypes json 저장 (Revit 띄우지 않고 일반 콘솔앱에서 sql 생성 테스트용) 
            { // EnumTypes - StorageType, BuiltInParameter, BuiltInCategory 열거형 값들을 json 저장 
                { // RvtFileDTO - Document, Element, Parameter 데이터를 추출하여 json 저장 
                    string fileNameWithoutExt = Path.GetFileNameWithoutExtension(rvtFileDTO.Path);
                    string sDateTime = DateTime.Now.ToString("yyMMdd_HHmmss_fff", Globals.ci);
                    string fileName = MySettings.Values.bShouldPrependTimeStampToFilename ? $"{sDateTime} {fileNameWithoutExt}" : fileNameWithoutExt;
                    string jsonPath = Path.GetFullPath($@"{MySettings.OutputDir}\{fileName}.json");
                    JsonHelper.ToJson(jsonPath, rvtFileDTO);
                    Log.d(jsonPath);
                }
            }
        }

    } // class ExportContextDTO 


    public static class ExportContextUtil
    {
        public static EnumTypesDTO ExtractEnumTypes(string JsonPath)
        {
            var dto = JsonHelper.FromJson<EnumTypesDTO>(JsonPath);
            return dto;
        }

        public static EnumTypesDTO ExtractEnumTypes(Document doc)
        {
            var enumTypes = new EnumTypesDTO();
            try
            {
                Log.d("EnumTypesDTO 추출시작");
                { // StorageType 열거형 테이블 INSERT 쿼리 생성 
                    string Name;
                    int iEnum;
                    int iTotal = Enum.GetValues(typeof(Autodesk.Revit.DB.StorageType)).Length;
                    List<Autodesk.Revit.DB.StorageType> DisplayNameMissing = new List<Autodesk.Revit.DB.StorageType>();
                    StorageTypeDTO dto;
                    foreach (Autodesk.Revit.DB.StorageType enumval in Enum.GetValues(typeof(Autodesk.Revit.DB.StorageType)))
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
                            dto.StorageType.Value = (int)iStorageType;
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
                Log.d("EnumTypesDTO 추출완료");
            }
            catch (Exception ex)
            {
                Log.d("◆◆◆◆ 예외!!! ◆◆◆◆ " + ex);
            }
            return enumTypes;
        } // ExtractEnumTypes(Document doc) 
    }
}
