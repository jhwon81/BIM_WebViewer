using RED;
using Revit_glTF_Exporter;
using Revit_glTF_Exporter.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace EF_ToDB
{
    public class RevitDbContext : DbContext
    {
        public RevitDbContext() : base("name=RevitDb") { }

        public RevitDbContext(string connectionString) : base(connectionString) { }

        public DbSet<StorageType> StorageTypes { get; set; }

        public DbSet<BuiltInParameterDefinition> BuiltInParameters { get; set; }

        public DbSet<BuiltInCategoryDefinition> BuiltInCategories { get; set; }

        public DbSet<RvtFile> Files { get; set; }

        public DbSet<RvtElement> Elements { get; set; }

        public DbSet<ElementParameter> Parameters { get; set; }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // T1 -> T2
            modelBuilder.Entity<BuiltInParameterDefinition>()
                .HasOptional(x => x.StorageType)
                .WithMany(x => x.BuiltInParameters)
                .HasForeignKey(x => x.StDbId)
                .WillCascadeOnDelete(false);

            // T4 -> T5
            modelBuilder.Entity<RvtElement>()
                .HasRequired(x => x.File)
                .WithMany(x => x.Elements)
                .HasForeignKey(x => x.FileDbId)
                .WillCascadeOnDelete(true);

            // T3 -> T5
            modelBuilder.Entity<RvtElement>()
                .HasRequired(x => x.Category)
                .WithMany(x => x.Elements)
                .HasForeignKey(x => x.BicDbId)
                .WillCascadeOnDelete(false);

            // T5 -> T6
            modelBuilder.Entity<ElementParameter>()
                .HasRequired(x => x.Element)
                .WithMany(x => x.Parameters)
                .HasForeignKey(x => x.ElementDbId)
                .WillCascadeOnDelete(true);

            // T2 -> T6
            modelBuilder.Entity<ElementParameter>()
                .HasRequired(x => x.ParameterDefinition)
                .WithMany(x => x.ElementParameters)
                .HasForeignKey(x => x.BipDbId)
                .WillCascadeOnDelete(false);
        }
    }




    // 1. T1_StorageType
    [Table("T1_StorageType")]
    public class StorageType
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int? Value { get; set; }

        [Required, MaxLength(50)]
        [Index("UX_T1_StorageType_Name", IsUnique = true)]
        public string Name { get; set; }

        public virtual ICollection<BuiltInParameterDefinition> BuiltInParameters { get; set; } = new HashSet<BuiltInParameterDefinition>();
    }


    // 2. T2_BuiltInParameter
    [Table("T2_BuiltInParameter")]
    public class BuiltInParameterDefinition
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int Value { get; set; }

        [Required, MaxLength(256)]
        [Index("UX_T2_BuiltInParameter_InternalName", IsUnique = true)]
        public string InternalName { get; set; }

        [MaxLength(256)]
        public string DisplayName { get; set; }

        public int? StDbId { get; set; }

        [ForeignKey(nameof(StDbId))]
        public virtual StorageType StorageType { get; set; }

        public virtual ICollection<ElementParameter> ElementParameters { get; set; } = new HashSet<ElementParameter>();
    }


    // 3. T3_BuiltInCategory
    [Table("T3_BuiltInCategory")]
    public class BuiltInCategoryDefinition
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int Value { get; set; }

        [Required, MaxLength(256)]
        [Index("UX_T3_BuiltInCategory_InternalName", IsUnique = true)]
        public string InternalName { get; set; }

        [MaxLength(256)]
        public string DisplayName { get; set; }

        public virtual ICollection<RvtElement> Elements { get; set; } = new HashSet<RvtElement>();
    }


    // 4. T4_File
    [Table("T4_File")]
    public class RvtFile
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required, MaxLength(1024)]
        [Index("UX_T4_File_Path", IsUnique = true)]
        public string Path { get; set; }

        [Required, MaxLength(260)]
        public string Name { get; set; }

        public virtual ICollection<RvtElement> Elements { get; set; } = new HashSet<RvtElement>();
    }


    // 5. T5_Element
    [Table("T5_Element")]
    public class RvtElement
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Index("UX_T5_Element_FileId_ElementId", 1, IsUnique = true)]
        [Index("IX_Element_File_UniqueId", 1)]
        public int FileDbId { get; set; }

        [Index("UX_T5_Element_FileId_ElementId", 2, IsUnique = true)]
        public int ElementId { get; set; }

        [Required, MaxLength(100)]
        [Index("IX_Element_UniqueId")]
        [Index("IX_Element_File_UniqueId", 2)]
        public string UniqueId { get; set; }

        [Index("IX_Element_BicDbId")]
        public int BicDbId { get; set; }

        [MaxLength(512)]
        public string Name { get; set; }

        // 좌표는 숫자로 저장하도록 SQLite 원본의 TEXT 대신
        // SQL Server의 float 계열에 대응하는 C# double을 사용
        public double? bboxMinX { get; set; }
        public double? bboxMinY { get; set; }
        public double? bboxMinZ { get; set; }
        public double? bboxMaxX { get; set; }
        public double? bboxMaxY { get; set; }
        public double? bboxMaxZ { get; set; }

        [ForeignKey(nameof(FileDbId))]
        public virtual RvtFile File { get; set; }

        [ForeignKey(nameof(BicDbId))]
        public virtual BuiltInCategoryDefinition Category { get; set; }

        public virtual ICollection<ElementParameter> Parameters { get; set; } = new HashSet<ElementParameter>();
    }


    // 6. T6_Parameter
    [Table("T6_Parameter")]
    public class ElementParameter
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Index("IX_Parameter_ElementDbId")]
        [Index("UX_T6_Parameter_ElementDbId_BipDbId", 1, IsUnique = true)]
        public int ElementDbId { get; set; }

        [Index("UX_T6_Parameter_ElementDbId_BipDbId", 2, IsUnique = true)]
        [Index("IX_Parameter_BipDbId")]
        public int BipDbId { get; set; }

        public string Value { get; set; }

        [ForeignKey(nameof(ElementDbId))]
        public virtual RvtElement Element { get; set; }

        [ForeignKey(nameof(BipDbId))]
        public virtual BuiltInParameterDefinition ParameterDefinition { get; set; }
    }

    public static class RvtToDB
    {
        // 딕셔너리를 인덱스처럼 사용 
        // 
        static Dictionary<string, int> dictStorageType;            // StorageType.Name, StorageTypeDbId 
        static Dictionary<string, int> dictBip;                    // BuiltInParameter.InternalName, BuiltInParameterDbId 
        static Dictionary<string, int> dictBic;                    // BuiltInCategory.InternalName, BuiltInCategoryDbId 
        static Dictionary<string, int> dictFile;                   // File.Path, FileDbId 
        static Dictionary<int, Dictionary<int, int>> dictElement = null;  // FileDbId, ElementId.IntegerValue, ElementDbId 

        public static bool IsExistEnumTableAndData()
        {
            bool bRes = false;
            int cntSt, cntBip, cntBic;
            string ConnectionString = DatabaseConfigManager.Config.ConnectionString;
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

        public static void EnumToDB(EnumTypes enumTypes)
        {
            string ConnectionString = DatabaseConfigManager.Config.ConnectionString;
            int iSaveChanges;
            using (var ctx = new RevitDbContext(ConnectionString))
            {
                try
                {
                    { // 1. Enum - StorageType 
                        List<StorageTypeDTO> lst = enumTypes.lstStorageTypeDTO;
                        StorageTypeDTO dto;
                        DbSet<StorageType> dbSet = ctx.StorageTypes;
                        StorageType st;
                        List<StorageType> lstStorageType = new List<StorageType>();
                        for (int i = 0; i < lst.Count; i++)
                        {
                            dto = lst[i];
                            st = new StorageType();
                            st.Value = dto.Value;
                            st.Name = dto.Name;
                            lstStorageType.Add(st);
                        }
                        var res = dbSet.AddRange(lstStorageType);
                        iSaveChanges = ctx.SaveChanges();
                        dictStorageType = ctx.StorageTypes.ToDictionary(x => x.Name, x => x.Id); // StorageType: Name -> Id 
                    }
                    Log.d("StorageType");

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
                    }
                    Log.d("BuiltInParameter");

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
                    }
                    Log.d("BuiltInCategory");
                } // 1. Enum 
                catch (Exception ex)
                {
                    Log.d(ex);
                }
            }
            Log.d($"완료");
        }

        // Revit 파라미터 정보가 담긴 Json 파일들 폴더 지정하여 DB에 저장 
        public static void JsonToDB(string JsonDir)
        {
            Log.d($"시작");
            List<string> JsonFiles = Directory.GetFiles(JsonDir).ToList();
            string JsonPath, json;
            RvtFileDTO rvtFileDTO;
            for (int iFile = 0; iFile < JsonFiles.Count; iFile++)
            {
                try
                {
                    JsonPath = JsonFiles[iFile];
                    Log.d($"[{iFile + 1}/{JsonFiles.Count}] \"{JsonPath}\"");
                    json = File.ReadAllText(JsonPath);
                    rvtFileDTO = JsonSerializer.Deserialize<RvtFileDTO>(json);
                    RvtDTOToDB(rvtFileDTO);
                }
                catch (Exception ex)
                {
                    Log.d(ex);
                }
            }
            Log.d($"완료");
        }

        public static void RvtDTOToDB(RvtFileDTO rvtFileDTO)
        {
            string ConnectionString = DatabaseConfigManager.Config.ConnectionString;
            int iSaveChanges;
            string rvtPath;
            using (var ctx = new RevitDbContext(ConnectionString))
            {
                { // 4. File 
                    RvtFile rvtFile = new RvtFile(), rvtFile2;
                    rvtPath = rvtFile.Path = rvtFileDTO.Path;
                    rvtFile.Name = rvtFileDTO.Name;
                    rvtFile2 = ctx.Files.Add(rvtFile);
                    iSaveChanges = ctx.SaveChanges(); // 아래 코드에서 FileDbId를 조회하므로 파일정보를 먼저 DB에 저장헤야함 
                    dictFile = ctx.Files.ToDictionary(x => x.Path, x => x.Id);
                }
                Log.d("File");

                { // 5. Element 
                    List<ElementDTO> lstElement = rvtFileDTO.lstElementDTO;
                    ElementDTO elemDTO;
                    RvtElement rvtElem;
                    List<RvtElement> lstRvtElements = new List<RvtElement>();
                    for (int i1 = 0; i1 < lstElement.Count; i1++)
                    {
                        try
                        {
                            elemDTO = lstElement[i1];
                            rvtElem = new RvtElement();
                            rvtElem.FileDbId = ctx.Files.Where(x => x.Path == rvtFileDTO.Path).FirstOrDefault().Id;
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
                        dictElement = ctx.Elements.GroupBy(x => x.FileDbId).ToDictionary(g => g.Key, g => g.ToDictionary(x => x.ElementId, x => x.Id)); // ElementDbId : FileDbId -> ElementId -> Id 
                    }
                    catch (Exception ex)
                    {
                        Log.d(ex);
                    }
                }
                Log.d("Element");

                { // 6. Parameter 
                    List<ElementDTO> lstElement = rvtFileDTO.lstElementDTO;
                    ElementDTO elemDTO;
                    List<ParameterDTO> lstParam;
                    ParameterDTO paramDTO;
                    ElementParameter rvtParam;
                    int fileDbId;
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
                                fileDbId = dictFile[rvtPath];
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
                }
                Log.d("Parameter");
            }
        }
    } // class RvtToDB 

}
