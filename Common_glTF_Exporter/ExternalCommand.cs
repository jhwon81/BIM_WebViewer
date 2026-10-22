namespace Revit_glTF_Exporter
{
    using Autodesk.Revit.ApplicationServices;
    using Autodesk.Revit.Attributes;
    using Autodesk.Revit.DB;
    using Autodesk.Revit.UI;
    using Common_glTF_Exporter;
    using Common_glTF_Exporter.Core;
    using Common_glTF_Exporter.Materials;
    using Common_glTF_Exporter.Utils;
    using Common_glTF_Exporter.ViewModel;
    using RED;
    using Revit_glTF_Exporter.Models;
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Windows.Controls;
    using System.Windows.Forms;
    using Application = Autodesk.Revit.ApplicationServices.Application;
    using View = Autodesk.Revit.DB.View;

    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class ExternalCommand : IExternalCommand
    {
        static Preferences preferences;
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                UIApplication uiapp = commandData.Application;
                UIDocument uidoc = uiapp.ActiveUIDocument;
                Application app = uiapp.Application;

                preferences = Common_glTF_Exporter.Settings.GetInfo();
                {
                    Log.d("시작");
                    string dir = @"D:\Revit 2023 Samples";
                    List<string> files = Directory.GetFiles(dir).ToList();
                    string path, docPathName, prevDocPathName = null;
                    Document doc, activeDoc, prevDoc = null;
                    bool bClose, bExists;
                    UIDocument activeUIDoc;
                    View activeView;

                    for (int i = 0; i < files.Count; i++)
                    {
                        try
                        {
                            path = files[i];
                            Log.d(path);
                            bExists = File.Exists(path);
                            if (bExists)
                            {
                            }
                            else
                            {
                            }

                            if (preferences.bOpenAndActiveDocument)
                            { // 활성 문서로 열기 
                                BasicFileInfo info = BasicFileInfo.Extract(path);
                                Log.d($"BasicFileInfo.IsWorkshared:{info.IsWorkshared}");
                                {
                                    uidoc = uiapp.OpenAndActivateDocument(path);
                                    if (uidoc == null)
                                    { // null 이면 ModelPath 방식으로 재시도 
                                        activeDoc = uidoc?.Document;
                                        activeView = activeDoc?.ActiveView;
                                        activeUIDoc = uiapp.ActiveUIDocument;
                                        ModelPath modelPath = ModelPathUtils.ConvertUserVisiblePathToModelPath(path); // 경로를 명시적으로 ModelPath로 
                                        OpenOptions options = new OpenOptions();
                                        uidoc = uiapp.OpenAndActivateDocument(modelPath, options, false);
                                        if (uidoc == null)
                                        { // 그래도 null 이면 Document 열고 UIDocument 활성화 
                                            activeDoc = uidoc?.Document;
                                            activeView = activeDoc?.ActiveView;
                                            activeUIDoc = uiapp.ActiveUIDocument;
                                            doc = uiapp.Application.OpenDocumentFile(path);
                                            uidoc = uiapp.OpenAndActivateDocument(path);
                                        }
                                    }
                                }

                                if (uidoc == null)
                                {
                                    Log.d($"uidoc == null, [{path}] 파일 건너뜀.");
                                    continue;
                                }

                                doc = uidoc.Document;
                                docPathName = doc.PathName;
                                Log.d($"[{i + 1}/{files.Count}] [{doc.PathName}]");

                                if (prevDoc != null && prevDocPathName != null)
                                {
                                    bClose = prevDoc.Close(false);
                                    Log.d($"[[{prevDocPathName}] [bClose: {bClose}]");
                                }
                                else
                                {

                                }

                                if (CanExportActiveDocument(doc) == false)
                                { // rfa 파일 제외 
                                    bClose = doc.Close(false); // 비활성화문서는 그냥 잘 닫힌다 
                                    Log.d($"[{i + 1}/{files.Count}] [{docPathName}] [bClose: {bClose}] Export Failed.");
                                    continue;
                                }
                                { // 여기서 Export 진행 
                                    ExportActiveDocument(uidoc);
                                }

                                prevDoc = doc;
                                prevDocPathName = docPathName;
                            }
                            else
                            { // 비활성 문서로 열기 
                                doc = app.OpenDocumentFile(path);
                                docPathName = doc.PathName;
                                Log.d($"[{i + 1}/{files.Count}] [{docPathName}]");
                                if (doc.IsFamilyDocument)
                                { // rfa 파일 제외 
                                    bClose = doc.Close(false); // 비활성화문서는 그냥 잘 닫힌다 
                                    Log.d($"[{i + 1}/{files.Count}] [{docPathName}] [bClose: {bClose}] Export Failed.");
                                    continue;
                                }
                                { // 여기서 Export 진행 
                                    Export(doc);
                                }
                                bClose = doc.Close(false); // 비활성화문서는 그냥 잘 닫힌다 
                                Log.d($"[{i + 1}/{files.Count}] [{docPathName}] [bClose: {bClose}]");
                            }
                        }
                        catch (Exception e)
                        {
                            Log.d(e);
                        }
                    } // for 
                }

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Log.d(ex);
                return Result.Failed;
            }
        }

        public static void ExportActiveDocument(UIDocument uidoc)
        {
            Document doc = uidoc.Document;
            // 순서대로 View3D 지정 
            // doc.ActiveView -> "{3D}" View3D -> 임의의 View3D 지정 
            if (uidoc.ActiveView.Name.Equals("{3D}") == false) // 1. doc.ActiveView가 "{3D}" 뷰 아닌경우 "{3D}" 뷰로 지정하고, 만약 "{3D}"가 없다면 임의의 View3D 지정. 
            {
                View3D view3D = new FilteredElementCollector(doc)
                    .OfClass(typeof(View3D))
                    .Cast<View3D>()
                    .FirstOrDefault(v =>
                    !v.IsTemplate &&
                    v.Name == "{3D}");

                if (view3D == null)     // 2. "{3D}" View3D가 없으면 나머지 View3D중에 임의로 하나 사용 
                {
                    var views = new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View3D>().ToList();
                    foreach (View3D v in views)
                    {
                        Log.d($"Id={v.Id}, Name=[{v.Name}], IsTemplate={v.IsTemplate}");
                    }
                    uidoc.ActiveView = views.FirstOrDefault(); // 여기서 임의로 View3D 사용 
                }
                else
                {
                    uidoc.ActiveView = view3D as View;  // "{3D}" View3D 사용 
                }
            }

            View view = uidoc.ActiveView;
            if (view == null)
            {
                Log.d("View3D 객체가 하나도 없다. 여기 들어오면 export 불가.");
                return;
            }

            {
                ComboUnits.Set(doc); // UnitTypeId.Meters.TypeId.ToString() "autodesk.unit.unit:meters-1.0.0" 으로 고정. SettingsConfig 파일에 unit 값 설정 
                GLTFExportContext.TexturePaths = TextureLocation.GetPaths(); //  @"Autodesk Shared\Materials\Textures\"   Material 이 Texture 인 경우 사용 
                string path = SettingsConfig.GetValue("path"); // "D:\3D files\261017_163100 dExport" 확장자 제외한 PATH 
                string dir = Path.GetDirectoryName(path);      // "D:\3D files" 
                SettingsConfig.SetValue("rvtPath", doc.PathName);
                string rvtfileNameWithoutExt = Path.GetFileNameWithoutExtension(doc.PathName); // "Technical_school-current_m"
                string fileName = $"{RED.Globals.TimeStamp(0)} {rvtfileNameWithoutExt}"; // "261017_163100 Technical_school-current_m"
                SettingsConfig.SetValue("fileName", fileName);
                path = Path.Combine(dir, fileName);
                SettingsConfig.SetValue("path", path);
                preferences = Common_glTF_Exporter.Settings.GetInfo(); // path 값 때문에 preferences 갱신해줘야함.   SettingConfig은 나중에 손좀봐야한다 
                View3D exportView = view as View3D;
                MyGLTFExportContext ctx = new MyGLTFExportContext(doc, exportView, preferences);
                CustomExporter exporter = new CustomExporter(doc, ctx);
                exporter.ShouldStopOnError = false;
                exporter.Export(exportView as View); // GLTFExportContext doc.ActiveView 를 사용하는데 doc.ActiveView 는 읽기전용이라 설정 불가.. 
            }

            if (preferences.bParametersToDB)
            { // 열거형 타입들의 값들을 json 으로 추출 
                string jsonPath = $@"{DatabaseUtil.dir}\{RED.Globals.TimeStamp(0)} {nameof(RvtFileDTO)}_{Path.GetFileNameWithoutExtension(DatabaseUtil.rvtFileDTO.Path)}.json";
                DatabaseUtil.EnumTypes_JSON(doc, jsonPath);

                { // DB파일 없으면 생성, TABLE 생성 및 열거형 테이블 데이터 삽입 
                    string db_path = DatabaseUtil.dbpath;
                    if (DatabaseUtil.dbfile(db_path, doc))
                    {
                    }
                    else
                    { // db_path 파일, CREATE_TABLE.sql 파일 둘다 없는경우 명령 수행 불가. 
                    }
                }
            }
        }

        public static void Export(Document doc)
        {
            View view;
            // 순서대로 View3D 지정 
            // doc.ActiveView -> "{3D}" View3D -> 임의의 View3D 지정 
            if (doc.ActiveView == null) // 1. doc.ActiveView가 없으면 "{3D}" View3D 사용 
            {
                View3D view3D = new FilteredElementCollector(doc)
                    .OfClass(typeof(View3D))
                    .Cast<View3D>()
                    .FirstOrDefault(v =>
                    !v.IsTemplate &&
                    v.Name == "{3D}");

                if (view3D == null)     // 2. "{3D}" View3D가 없으면 나머지 View3D중에 임의로 하나 사용 
                {
                    var views = new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View3D>().ToList();
                    foreach (View3D v in views)
                    {
                        Log.d($"Id={v.Id}, Name=[{v.Name}], IsTemplate={v.IsTemplate}");
                    }
                    view = views.FirstOrDefault(); // 여기서 임의로 View3D 사용 
                }
                else
                {
                    view = view3D as View;  // "{3D}" View3D 사용 
                }
            }
            else
            {
                view = doc.ActiveView;      // doc.ActiveView 사용 
            } // view != null

            if (view == null)
            {
                Log.d("View3D 객체가 하나도 없다. 여기 들어오면 export 불가.");
                return;
            }

            {
                ComboUnits.Set(doc); // UnitTypeId.Meters.TypeId.ToString() "autodesk.unit.unit:meters-1.0.0" 으로 고정. SettingsConfig 파일에 unit 값 설정 
                GLTFExportContext.TexturePaths = TextureLocation.GetPaths(); //  @"Autodesk Shared\Materials\Textures\"   Material 이 Texture 인 경우 사용 
                string path = SettingsConfig.GetValue("path"); // "D:\3D files\261017_163100 dExport" 확장자 제외한 PATH 
                string dir = Path.GetDirectoryName(path);      // "D:\3D files" 
                SettingsConfig.SetValue("rvtPath", doc.PathName);
                string rvtfileNameWithoutExt = Path.GetFileNameWithoutExtension(doc.PathName); // "Technical_school-current_m"
                string fileName = $"{RED.Globals.TimeStamp(0)} {rvtfileNameWithoutExt}"; // "261017_163100 Technical_school-current_m"
                SettingsConfig.SetValue("fileName", fileName);
                path = Path.Combine(dir, fileName);
                SettingsConfig.SetValue("path", path);
                preferences = Common_glTF_Exporter.Settings.GetInfo(); // path 값 때문에 preferences 갱신해줘야함.   SettingConfig은 나중에 손좀봐야한다 
                View3D exportView = view as View3D;
                MyGLTFExportContext ctx = new MyGLTFExportContext(doc, exportView, preferences);
                CustomExporter exporter = new CustomExporter(doc, ctx);
                exporter.ShouldStopOnError = false;
                exporter.Export(exportView as View); // GLTFExportContext doc.ActiveView 를 사용하는데 doc.ActiveView 는 읽기전용이라 설정 불가.. 
            }

            if (preferences.bParametersToDB)
            { // 열거형 타입들의 값들을 json 으로 추출 
                string jsonPath = $@"{DatabaseUtil.dir}\{RED.Globals.TimeStamp(0)} {nameof(RvtFileDTO)}_{Path.GetFileNameWithoutExtension(DatabaseUtil.rvtFileDTO.Path)}.json";
                DatabaseUtil.EnumTypes_JSON(doc, jsonPath);

                { // DB파일 없으면 생성, TABLE 생성 및 열거형 테이블 데이터 삽입 
                    string db_path = DatabaseUtil.dbpath;
                    if (DatabaseUtil.dbfile(db_path, doc))
                    {
                    }
                    else
                    { // db_path 파일, CREATE_TABLE.sql 파일 둘다 없는경우 명령 수행 불가. 
                    }
                }
            }
        }

        public static bool CanExportActiveDocument(Document doc) // 활성화문서 
        {
            bool bRes = true;

            bool bRfa = doc.IsFamilyDocument;
            List<Element> elementsInView = Collectors.AllVisibleElementsByActiveView(doc, doc.ActiveView);
            bool bAny = elementsInView.Any();
            if (!bRfa && !bAny)
            {
                Log.d($"IsFamilyDocument:{bRfa}, elementsInView.bAny:{bAny}, [{elementsInView.Count}]개 => 작업 진행 불가, 종료.");
                bRes = false;
            }

            return bRes;
        }

        public static bool CanExport(Document doc) // 비활성화문서 
        {
            bool bRes = true;

            View view;
            if (doc.ActiveView == null)
            {
                View3D view3D = new FilteredElementCollector(doc)
                    .OfClass(typeof(View3D))
                    .Cast<View3D>()
                    .FirstOrDefault(v =>
                    !v.IsTemplate &&
                    v.Name == "{3D}"); // "{3D}" 뷰는 rvt 의 디폴트 3D View 
                view = view3D as View;
                if (view == null)
                {

                }
            }
            else
            {
                view = doc.ActiveView;
            }

            bool bRfa = doc.IsFamilyDocument;
            List<Element> elementsInView = Collectors.AllVisibleElementsByActiveView(doc, view);
            bool bAny = elementsInView.Any();
            if (!bRfa && !bAny)
            {
                Log.d($"IsFamilyDocument:{bRfa}, elementsInView.bAny:{bAny}, [{elementsInView.Count}]개 => 작업 진행 불가, 종료.");
                bRes = false;
            }

            return bRes;
        }
    }


    // Revit UI에 도면이 하나도 열리지 않은 상황에서도 명령 버튼을 활성화한다 
    public class AvailabilityZeroDocument : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories)
        {
            if (applicationData == null)
            {
                return true;
            }
            return true;
        }
    } // class AvailabilityZeroDocument 


    /// <summary>
    /// 
    /// Revit.SDK.Samples.ErrorHandling.CS 참조해볼것 
    /// </summary>
    public class FailuresPreprocessor : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            Document doc = failuresAccessor.GetDocument();
            { // 확인용 코드 
                string docPathName = doc.PathName;
                bool bCanCommitPendingTransaction = failuresAccessor.CanCommitPendingTransaction();
                bool bCanRollBackPendingTransaction = failuresAccessor.CanRollBackPendingTransaction();
                TransactionStatus CommitPendingTransaction = failuresAccessor.CommitPendingTransaction();
                TransactionStatus RollBackPendingTransaction = failuresAccessor.RollBackPendingTransaction();
                FailureHandlingOptions fho = failuresAccessor.GetFailureHandlingOptions();
                IList<FailureMessageAccessor> lst = failuresAccessor.GetFailureMessages();
                string GetTransactionName = failuresAccessor.GetTransactionName(); ;
                bool IsFailureResolutionPermitted = failuresAccessor.IsFailureResolutionPermitted();
                bool isPending = failuresAccessor.IsPending();
                FailureSeverity GetSeverity = failuresAccessor.GetSeverity();
            }

            failuresAccessor.DeleteAllWarnings(); // 팝업창 차단 위해 모든 경고 제거 
            Log.d("failuresAccessor.DeleteAllWarnings();");
            return FailureProcessingResult.Continue; // 도면 로딩을 계속 진행 한다 
        }

    }
}