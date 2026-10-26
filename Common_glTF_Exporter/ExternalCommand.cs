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
        static Preferences preferences = new Preferences();
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                UIApplication uiapp = commandData.Application;
                UIDocument uidoc = uiapp.ActiveUIDocument;
                Application app = uiapp.Application;

                //preferences = Common_glTF_Exporter.Settings.GetInfo(); // test 
                {
                    Log.d("시작");
                    string dir = @"D:\Revit 2023 Samples";
                    List<string> files = Directory.GetFiles(dir).ToList();
                    string path, docPathName, prevDocPathName = null;
                    Document doc, activeDoc, prevDoc = null;
                    bool bClose, bExists;
                    UIDocument activeUIDoc;
                    View activeView;

                    // 
                    for (int i = 0; i < files.Count; i++)
                    {
                        try
                        {
                            path = files[i];
                            Log.d(path);
                            bExists = File.Exists(path);
                            if (MySettings.Values.bOpenAndActiveDocument)
                            { // 활성 문서로 열기 
                                BasicFileInfo info = BasicFileInfo.Extract(path);
                                Log.d($"BasicFileInfo.IsWorkshared:{info.IsWorkshared}");
                                {
                                    uidoc = uiapp.OpenAndActivateDocument(path);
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
                            } // 활성 문서 
                            else ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////
                            { // 비활성 문서로 열기 
                                doc = app.OpenDocumentFile(path);
                                docPathName = doc.PathName;
                                if (i == 0 && MySettings.Values.bToDB) // 한번만 json 으로 추출 
                                { // 열거형 타입들의 값들을 json 으로 추출 (json 에 저장하고 콘솔앱에서 sql 쿼리문 생성 쉽게하도록하기 위해) 
                                    string dbdir = DatabaseUtil.dir;
                                    string TimeStamp = RED.Globals.TimeStamp(0);
                                    //string name = nameof(RvtFileDTO);
                                    string fileNameWithoutExt = "Revit_Enum";
                                    string jsonPath = $@"{dbdir}\{TimeStamp} {fileNameWithoutExt}.json";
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
                            } // 비활성 문서 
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

        public static void Export(Document doc)
        {
            View view;
            // 순서대로 View3D 지정  1. doc.ActiveView 없으면  2. "{3D}" View3D 없으면  3. 임의의 View3D 지정 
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
                    View3D v;
                    for (int i = 0; i < views.Count; i++)
                    {
                        v = views[i];
                        Log.d($"[{i + 1}/{views.Count}] Id={v.Id}, Name=[{v.Name}], IsTemplate={v.IsTemplate}");
                    }
                    view = views.FirstOrDefault(); // 여기서 임의로 View3D 사용 
                    Log.d($"비활성 문서에서   view = views.FirstOrDefault(); // 여기서 임의로 View3D 사용 ");
                }
                else
                {
                    view = view3D as View;  // "{3D}" View3D 사용 
                    Log.d($"비활성 문서에서   view = view3D as View;  // \"{{3D}}\" View3D 사용 ");
                }
            }
            else
            {
                view = doc.ActiveView; // doc.ActiveView 사용 
                Log.d($"비활성 문서에서   view = doc.ActiveView; // doc.ActiveView 사용 ");
            } // view != null

            if (view == null)
            {
                Log.d("View3D 객체가 하나도 없다. 여기 들어오면 export 불가.");
                return;
            }

            {
                GLTFExportContext.TexturePaths = TextureLocation.GetPaths(); // 클래스 정적 멤버라 한번만 초기화하면된다  @"Autodesk Shared\Materials\Textures\"   Material 이 Texture 인 경우 사용 
                string dir = MySettings.Values.dirInput;
                MySettings.Values.rvtPath = doc.PathName;
                MySettings.Values.fileName = Path.GetFileNameWithoutExtension(MySettings.Values.rvtPath);
                MySettings.Values.path = MySettings.Values.rvtPath.Replace(".rvt", ""); // 확장자 제거 
                string rvtfileNameWithoutExt = MySettings.Values.fileName; // "Technical_school-current_m"
                string outputFileNameWithoutExt = $"{RED.Globals.TimeStamp(0)} {rvtfileNameWithoutExt}"; // "261017_163100 Technical_school-current_m"
                View3D exportView = view as View3D;
                {
                    preferences.materials = MySettings.Values.materials;
                    preferences.compression = MySettings.Values.compression;
                    preferences.path = MySettings.Values.path;
                    preferences.batchId = MySettings.Values.batchId;
                    preferences.fileName = MySettings.Values.fileName;
                    preferences.flipAxis = MySettings.Values.flipAxis;
                    preferences.units = MySettings.Values.units;
                    preferences.grids = MySettings.Values.grids;
                    preferences.format = MySettings.Values.format;
                    preferences.normals = MySettings.Values.normals;
                    preferences.relocateTo0 = MySettings.Values.relocateTo0;
                    preferences.levels = MySettings.Values.levels;
                    preferences.properties = MySettings.Values.properties;
                    // 
                    preferences.bToDB = MySettings.Values.bToDB;
                    preferences.bAppendRvtPath = MySettings.Values.bAppendRvtPath;
                    preferences.bOpenAndActiveDocument = MySettings.Values.bOpenAndActiveDocument;
                    preferences.dirOutput = MySettings.Values.dirOutput;
                    preferences.dirInput = MySettings.Values.dirInput;
                    preferences.rvtPath = MySettings.Values.rvtPath;
                }
                MyGLTFExportContext ctx = new MyGLTFExportContext(doc, exportView, preferences);
                CustomExporter exporter = new CustomExporter(doc, ctx);
                exporter.ShouldStopOnError = false;
                exporter.Export(exportView as View); // GLTFExportContext doc.ActiveView 를 사용하는데 doc.ActiveView 는 읽기전용이라 설정 불가.. 
            }
        }

        public static void ExportActiveDocument(UIDocument uidoc)
        {
            Document doc = uidoc.Document;
            View view = uidoc.ActiveView;
            if (view == null)
            {
                Log.d("View3D 객체가 하나도 없다. 여기 들어오면 export 불가.");
                return;
            }

            {
                //ComboUnits.Set(doc); // UnitTypeId.Meters.TypeId.ToString() "autodesk.unit.unit:meters-1.0.0" 으로 고정. SettingsConfig 파일에 unit 값 설정 
                GLTFExportContext.TexturePaths = TextureLocation.GetPaths(); //  @"Autodesk Shared\Materials\Textures\"   Material 이 Texture 인 경우 사용 
                //string dir = SettingsConfig.GetValue("dirOutput"); // "D:\3D files" gltf/glb 저장 경로 
                string dir = MySettings.Values.dirInput;
                //SettingsConfig.SetValue("rvtPath", doc.PathName);
                MySettings.Values.rvtPath = doc.PathName;
                MySettings.Values.fileName = Path.GetFileNameWithoutExtension(MySettings.Values.rvtPath);
                MySettings.Values.path = MySettings.Values.rvtPath.Replace(".rvt", ""); // 확장자 제거 
                string rvtfileNameWithoutExt = MySettings.Values.fileName; // "Technical_school-current_m"
                string outputFileNameWithoutExt = $"{RED.Globals.TimeStamp(0)} {rvtfileNameWithoutExt}"; // "261017_163100 Technical_school-current_m"
                //string path = Path.Combine(dir, outputFileNameWithoutExt);
                //preferences = Common_glTF_Exporter.Settings.GetInfo(); // path 값 때문에 preferences 갱신해줘야함.   SettingConfig은 나중에 손좀봐야한다 
                View3D exportView = view as View3D;
                {
                    preferences.materials = MySettings.Values.materials;
                    preferences.compression = MySettings.Values.compression;
                    preferences.path = MySettings.Values.path;
                    preferences.batchId = MySettings.Values.batchId;
                    preferences.fileName = MySettings.Values.fileName;
                    preferences.flipAxis = MySettings.Values.flipAxis;
                    preferences.units = MySettings.Values.units;
                    preferences.grids = MySettings.Values.grids;
                    preferences.format = MySettings.Values.format;
                    preferences.normals = MySettings.Values.normals;
                    preferences.relocateTo0 = MySettings.Values.relocateTo0;
                    preferences.levels = MySettings.Values.levels;
                    preferences.properties = MySettings.Values.properties;
                    // 
                    preferences.bToDB = MySettings.Values.bToDB;
                    preferences.bAppendRvtPath = MySettings.Values.bAppendRvtPath;
                    preferences.bOpenAndActiveDocument = MySettings.Values.bOpenAndActiveDocument;
                    preferences.dirOutput = MySettings.Values.dirOutput;
                    preferences.dirInput = MySettings.Values.dirInput;
                    preferences.rvtPath = MySettings.Values.rvtPath;
                }
                MyGLTFExportContext ctx = new MyGLTFExportContext(doc, exportView, preferences);
                CustomExporter exporter = new CustomExporter(doc, ctx);
                exporter.ShouldStopOnError = false;
                exporter.Export(exportView as View); // GLTFExportContext doc.ActiveView 를 사용하는데 doc.ActiveView 는 읽기전용이라 설정 불가.. 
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