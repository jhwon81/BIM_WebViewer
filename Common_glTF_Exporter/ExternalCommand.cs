namespace Revit_glTF_Exporter
{
    using Autodesk.Revit.ApplicationServices;
    using Autodesk.Revit.Attributes;
    using Autodesk.Revit.DB;
    using Autodesk.Revit.UI;
    using Common_glTF_Exporter.Core;
    using Common_glTF_Exporter.Materials;
    using Common_glTF_Exporter.Utils;
    using Common_glTF_Exporter.ViewModel;
    using Common_glTF_Exporter;
    using RED;
    using Revit_glTF_Exporter.Models;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.IO;

    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class ExternalCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                UIApplication uiapp = commandData.Application;
                UIDocument uidoc = uiapp.ActiveUIDocument;
                Application app = uiapp.Application;
                Document doc = uidoc.Document;
                View view = doc.ActiveView;

                if (view.GetType().Name != "View3D")
                {
                    Log.d("Wrong View, You must be in a 3D view to export");
                    return Result.Succeeded;
                }

                {
                    DataUtil.doc = ExternalApplication.RevitCollectorService.GetDocument();
                    if (CanExport(DataUtil.doc) == false)
                        return Result.Failed;
                    DataUtil.UnitsViewModel = new UnitsViewModel(); // 별 의미 없는 코드인듯 
                    ComboUnits.Set(DataUtil.doc); // UnitTypeId.Meters.TypeId.ToString() "autodesk.unit.unit:meters-1.0.0" 으로 고정. 그냥 Settings 파일에 저장만 하는 상황이라 별 의미 없는 코드인듯 
                    DataUtil.View = view;
                    DataUtil.TexturePaths = TextureLocation.GetPaths(); //  @"Autodesk Shared\Materials\Textures\"
                    {
                        string path = SettingsConfig.GetValue("path"); // "D:\3D files\261017_163100 dExport" 확장자 제외한 PATH 
                        string dir = Path.GetDirectoryName(path);      // "D:\3D files" 

                        string rvtfileNameWithoutExt = Path.GetFileNameWithoutExtension(doc.PathName); // "Technical_school-current_m"
                        string fileName = $"{RED.Globals.TimeStamp(0)} {rvtfileNameWithoutExt}"; // "261017_163100 Technical_school-current_m"
                        SettingsConfig.SetValue("fileName", fileName);

                        path = Path.Combine(dir, fileName);
                        SettingsConfig.SetValue("path", path);

                        View3D exportView = DataUtil.View as View3D;
                        GLTFExportContext ctx = new GLTFExportContext(DataUtil.doc);
                        CustomExporter exporter = new CustomExporter(DataUtil.doc, ctx);
                        exporter.ShouldStopOnError = false;
                        exporter.Export(exportView as View);
                    }
                }

                if (DatabaseUtil.bToDB)
                { // 열거형 타입들의 값들을 json 으로 추출 
                    string jsonPath = $@"{DatabaseUtil.dir}\{RED.Globals.TimeStamp(0)} {nameof(RvtFileDTO)}_{Path.GetFileNameWithoutExtension(DatabaseUtil.rvtFileDTO.Path)}.json";
                    DatabaseUtil.EnumTypes_JSON(doc, jsonPath);

                    { // DB파일 없으면 생성, TABLE 생성 및 열거형 테이블 데이터 삽입 
                        string db_path = DatabaseUtil.dbpath;
                        if (DatabaseUtil.dbfile(db_path, doc))
                        {

                        }
                        else
                        {
                            return Result.Failed; // db_path 파일, CREATE_TABLE.sql 파일 둘다 없는경우 명령 수행 불가. 
                        }
                    }
                }

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Log.d(ex);
                return Result.Failed;
            }
        }

        public static bool CanExport(Document doc)
        {
            bool bRes;
            List<Element> elementsInView = Collectors.AllVisibleElementsByView(DataUtil.doc, DataUtil.doc.ActiveView);
            bool bRfa = DataUtil.doc.IsFamilyDocument;
            bool bAny = elementsInView.Any();
            if (!bRfa && !bAny)
            {
                Log.d($"IsFamilyDocument:{bRfa}, elementsInView.bAny:{bAny} => 작업 진행 불가, 종료.");
                bRes = false;
            }
            else
            {
                bRes = true;
            }
            return bRes;
        }
    }

}