namespace RevitExporter.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class InitTable : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "dbo.T3_BuiltInCategory",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Value = c.Int(nullable: false),
                        InternalName = c.String(nullable: false, maxLength: 256),
                        DisplayName = c.String(maxLength: 256),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.InternalName, unique: true, name: "UX_T3_BuiltInCategory_InternalName");
            
            CreateTable(
                "dbo.T5_Element",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        FileDbId = c.Int(nullable: false),
                        ElementId = c.Int(nullable: false),
                        UniqueId = c.String(nullable: false, maxLength: 100),
                        BicDbId = c.Int(nullable: false),
                        Name = c.String(maxLength: 512),
                        bboxMinX = c.Double(),
                        bboxMinY = c.Double(),
                        bboxMinZ = c.Double(),
                        bboxMaxX = c.Double(),
                        bboxMaxY = c.Double(),
                        bboxMaxZ = c.Double(),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.T3_BuiltInCategory", t => t.BicDbId)
                .ForeignKey("dbo.T4_File", t => t.FileDbId, cascadeDelete: true)
                .Index(t => new { t.FileDbId, t.UniqueId }, name: "IX_Element_File_UniqueId")
                .Index(t => new { t.FileDbId, t.ElementId }, unique: true, name: "UX_T5_Element_FileId_ElementId")
                .Index(t => t.UniqueId, name: "IX_Element_UniqueId")
                .Index(t => t.BicDbId, name: "IX_Element_BicDbId");
            
            CreateTable(
                "dbo.T4_File",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Path = c.String(nullable: false, maxLength: 1024),
                        Name = c.String(nullable: false, maxLength: 260),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Path, unique: true, name: "UX_T4_File_Path");
            
            CreateTable(
                "dbo.T6_Parameter",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        ElementDbId = c.Int(nullable: false),
                        BipDbId = c.Int(nullable: false),
                        Value = c.String(),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.T5_Element", t => t.ElementDbId, cascadeDelete: true)
                .ForeignKey("dbo.T2_BuiltInParameter", t => t.BipDbId)
                .Index(t => t.ElementDbId, name: "IX_Parameter_ElementDbId")
                .Index(t => new { t.ElementDbId, t.BipDbId }, unique: true, name: "UX_T6_Parameter_ElementDbId_BipDbId")
                .Index(t => t.BipDbId, name: "IX_Parameter_BipDbId");
            
            CreateTable(
                "dbo.T2_BuiltInParameter",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Value = c.Int(nullable: false),
                        InternalName = c.String(nullable: false, maxLength: 256),
                        DisplayName = c.String(maxLength: 256),
                        StDbId = c.Int(),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.T1_StorageType", t => t.StDbId)
                .Index(t => t.InternalName, unique: true, name: "UX_T2_BuiltInParameter_InternalName")
                .Index(t => t.StDbId);
            
            CreateTable(
                "dbo.T1_StorageType",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        Value = c.Int(),
                        Name = c.String(nullable: false, maxLength: 50),
                    })
                .PrimaryKey(t => t.Id)
                .Index(t => t.Name, unique: true, name: "UX_T1_StorageType_Name");
            
        }
        
        public override void Down()
        {
            DropForeignKey("dbo.T6_Parameter", "BipDbId", "dbo.T2_BuiltInParameter");
            DropForeignKey("dbo.T2_BuiltInParameter", "StDbId", "dbo.T1_StorageType");
            DropForeignKey("dbo.T6_Parameter", "ElementDbId", "dbo.T5_Element");
            DropForeignKey("dbo.T5_Element", "FileDbId", "dbo.T4_File");
            DropForeignKey("dbo.T5_Element", "BicDbId", "dbo.T3_BuiltInCategory");
            DropIndex("dbo.T1_StorageType", "UX_T1_StorageType_Name");
            DropIndex("dbo.T2_BuiltInParameter", new[] { "StDbId" });
            DropIndex("dbo.T2_BuiltInParameter", "UX_T2_BuiltInParameter_InternalName");
            DropIndex("dbo.T6_Parameter", "IX_Parameter_BipDbId");
            DropIndex("dbo.T6_Parameter", "UX_T6_Parameter_ElementDbId_BipDbId");
            DropIndex("dbo.T6_Parameter", "IX_Parameter_ElementDbId");
            DropIndex("dbo.T4_File", "UX_T4_File_Path");
            DropIndex("dbo.T5_Element", "IX_Element_BicDbId");
            DropIndex("dbo.T5_Element", "IX_Element_UniqueId");
            DropIndex("dbo.T5_Element", "UX_T5_Element_FileId_ElementId");
            DropIndex("dbo.T5_Element", "IX_Element_File_UniqueId");
            DropIndex("dbo.T3_BuiltInCategory", "UX_T3_BuiltInCategory_InternalName");
            DropTable("dbo.T1_StorageType");
            DropTable("dbo.T2_BuiltInParameter");
            DropTable("dbo.T6_Parameter");
            DropTable("dbo.T4_File");
            DropTable("dbo.T5_Element");
            DropTable("dbo.T3_BuiltInCategory");
        }
    }
}
