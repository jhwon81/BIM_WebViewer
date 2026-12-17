
using RED;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Entity;

namespace RevitDataExport.Entities
{
    using RevitDataExport;
    using System.Data.Entity.Infrastructure;
    using System.IO;
    using System.Reflection;

    public class RevitDbContextFactory : IDbContextFactory<RevitDbContext>
    {
        public RevitDbContext Create()
        {
            // 마이그레이션(Add-Migration, Update-Database) 실행 시에만 호출됨             
            string ExecuteDir = Path.GetFullPath(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            string JsonPath = Path.GetFullPath(Path.Combine(ExecuteDir, "../../Data", "ConnectionString.json")); // 빌드 생성 폴더 기준 
            Dictionary<string, string> dict = JsonHelper.GetConnectionString(JsonPath);
            string ConnectionString = dict["ConnectionString"];            
            return new RevitDbContext(ConnectionString);
        }
    }


    public class RevitDbContext : DbContext
    {
        //public RevitDbContext() : base("name=RevitDb") { }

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

}
