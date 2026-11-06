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
    using EF_ToDB;
    using RED;
    using Revit_glTF_Exporter.Models;
    using RvtExportUtil;
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using Application = Autodesk.Revit.ApplicationServices.Application;
    using View = Autodesk.Revit.DB.View;

    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class ExternalCommand : IExternalCommand
    {
        Stopwatch swTotal = new Stopwatch();
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                UIApplication uiapp = commandData.Application;
                UIDocument uidoc = uiapp.ActiveUIDocument;
                //Document doc2 = commandData.Application.ActiveUIDocument?.Document;
                Application app = uiapp.Application;

                {
                    swTotal.Start();
                    MySettings.Read(); // MySettings.json 파일에서 설정값 업데이트, 명령마다 설정 다르게 적용 가능. 
                    Log.d($"시작{Environment.NewLine}{MySettings.JsonString}");
                    List<string> RvtFiles = Directory.GetFiles(MySettings.InputDir).ToList();
                    string path, docPathName, prevDocPathName = null;
                    Document doc, prevDoc = null;
                    bool bClose, bExists;
                    // 
                    for (int iFile = 0; iFile < RvtFiles.Count; iFile++)
                    {
                        try
                        {
                            path = RvtFiles[iFile];
                            Log.d("=======================================================================================================");
                            bExists = File.Exists(path);
                            if (MySettings.Values.bOpenAndActiveDocument)
                            { // 활성 문서로 열기 
                                uidoc = uiapp.OpenAndActivateDocument(path);
                                if (uidoc == null)
                                {
                                    Log.d($"uidoc == null, [{path}] 파일 건너뜀.");
                                    continue;
                                }

                                doc = uidoc.Document;
                                docPathName = doc.PathName;
                                Log.d($"[{iFile + 1}/{RvtFiles.Count}] [{doc.PathName}]");
                                { // Enum 데이터들(StorageType, BuiltInParameter, BuiltInCategory)이 제대로 저장되어있지 않으면 추출하여 저장함
                                    if (RvtToDB.IsExistEnumTableAndData() == false)
                                    {
                                        var enumTypes = SqliteHelper.ExtractEnumTypes(doc);
                                        MssqlHelper.CommitDbEntities(enumTypes);
                                    }
                                    if (RvtToDB.IsExistEnumTableAndData() == false)
                                    {

                                    }
                                }
                                if (prevDoc != null && prevDocPathName != null)
                                {
                                    bClose = prevDoc.Close(false);
                                    Log.d($"[[{prevDocPathName}] [bClose: {bClose}]");
                                }

                                if (CanExportActiveDocument(doc) == false)
                                { // rfa 파일 제외 
                                    bClose = doc.Close(false); // 비활성화문서는 그냥 잘 닫힌다 
                                    Log.d($"[{iFile + 1}/{RvtFiles.Count}] [{docPathName}] [bClose: {bClose}] Export Failed.");
                                    continue;
                                }
                                ExportActiveDocument(uidoc);
                                prevDoc = doc;
                                prevDocPathName = docPathName;
                            } // 활성 문서 
                            else ///////////////////////////////////////////////////////////////////////////////////////////////////////////////////
                            { // 비활성 문서로 열기 
                                doc = app.OpenDocumentFile(path);
                                docPathName = doc.PathName;
                                if (iFile == 0 && MySettings.Values.bToSqlite & MySettings.Values.bExportModelDataToJson) // 한번만 json 으로 추출 
                                { // 열거형 타입들의 값들을 json 으로 추출 (json 에 저장하고 콘솔앱에서 sql 쿼리문 생성 쉽게하도록하기 위해) 
                                    string fileNameWithoutExt = MySettings.Values.bShouldPrependTimeStampToFilename ? $"{Globals.TimeStamp(0)} Revit_Enum" : "Revit_Enum";
                                    string fileName = $"{fileNameWithoutExt}.json";
                                    string jsonPath = Path.GetFullPath($@"{MySettings.OutputDir}\{fileName}");
                                    SqliteHelper.EnumTypesToJSON(doc, jsonPath);
                                    if (SqliteHelper.CreateIfNotExists(SqliteHelper.DbPath, doc) == false) // DB파일 없으면 생성, TABLE 생성 및 열거형 테이블 데이터 삽입 
                                        throw new Exception("db_path 파일, CREATE_TABLE.sql 파일 둘다 없는경우 명령 수행 불가!!");
                                }
                                Log.d($"[{iFile + 1}/{RvtFiles.Count}] [{docPathName}]");
                                { // Enum 데이터들(StorageType, BuiltInParameter, BuiltInCategory)이 제대로 저장되어있지 않으면 추출하여 저장함
                                    if (RvtToDB.IsExistEnumTableAndData() == false)
                                    {
                                        var enumTypes = SqliteHelper.ExtractEnumTypes(doc);
                                        MssqlHelper.CommitDbEntities(enumTypes);
                                    }
                                    if (RvtToDB.IsExistEnumTableAndData() == false)
                                    {

                                    }
                                }
                                if (doc.IsFamilyDocument)
                                { // rfa 파일 제외 
                                    bClose = doc.Close(false); // 비활성화문서는 그냥 잘 닫힌다 
                                    Log.d($"[{iFile + 1}/{RvtFiles.Count}] [{docPathName}] [bClose: {bClose}] Export Failed.");
                                    continue;
                                }
                                Export(doc);
                                bClose = doc.Close(false); // 비활성화문서는 그냥 잘 닫힌다 
                                Log.d($"[{iFile + 1}/{RvtFiles.Count}] [{docPathName}] [bClose: {bClose}]");
                            } // 비활성 문서 
                        }
                        catch (Exception e)
                        {
                            Log.d(e);
                        }
                    } // for 
                    Log.d($"Total Elapsed : {swTotal.Elapsed.ToString()}   RVT {RvtFiles.Count}개 추출완료");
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
                // MySettings 의 설정값이 모두 제대로 설정되어있는지 체크 함수 필요 
                var ctx = new RvtExportContext(doc, view);
                CustomExporter exporter = new CustomExporter(doc, ctx);
                exporter.ShouldStopOnError = MySettings.Values.bShouldStopOnError;
                { // 확인용 
                    bool IsValidObject = exporter.IsValidObject;
                    bool IncludeGeometricObjects = exporter.IncludeGeometricObjects;
                    DisplayStyle Export2DForceDisplayStyle = exporter.Export2DForceDisplayStyle;
                    bool Export2DGeometricObjectsIncludingPatternLines = exporter.Export2DGeometricObjectsIncludingPatternLines;
                    bool Export2DIncludingAnnotationObjects = exporter.Export2DIncludingAnnotationObjects;
                    Log.d($"CustomExporter.IsValidObject: {IsValidObject}");
                    Log.d($"CustomExporter.IncludeGeometricObjects: {IncludeGeometricObjects}");
                    Log.d($"CustomExporter.Export2DForceDisplayStyle: {Export2DForceDisplayStyle}");
                    Log.d($"CustomExporter.Export2DGeometricObjectsIncludingPatternLines: {Export2DGeometricObjectsIncludingPatternLines}");
                    Log.d($"CustomExporter.Export2DIncludingAnnotationObjects: {Export2DIncludingAnnotationObjects}");
                }
                exporter.Export(view);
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
                // MySettings 의 설정값이 모두 제대로 설정되어있는지 체크 함수 필요 
                var ctx = new RvtExportContext(doc, view);
                CustomExporter exporter = new CustomExporter(doc, ctx);
                exporter.ShouldStopOnError = MySettings.Values.bShouldStopOnError;
                { // 확인용 
                    bool IsValidObject = exporter.IsValidObject;
                    bool IncludeGeometricObjects = exporter.IncludeGeometricObjects;
                    DisplayStyle Export2DForceDisplayStyle = exporter.Export2DForceDisplayStyle;
                    bool Export2DGeometricObjectsIncludingPatternLines = exporter.Export2DGeometricObjectsIncludingPatternLines;
                    bool Export2DIncludingAnnotationObjects = exporter.Export2DIncludingAnnotationObjects;
                    Log.d($"CustomExporter.IsValidObject: {IsValidObject}");
                    Log.d($"CustomExporter.IncludeGeometricObjects: {IncludeGeometricObjects}");
                    Log.d($"CustomExporter.Export2DForceDisplayStyle: {Export2DForceDisplayStyle}");
                    Log.d($"CustomExporter.Export2DGeometricObjectsIncludingPatternLines: {Export2DGeometricObjectsIncludingPatternLines}");
                    Log.d($"CustomExporter.Export2DIncludingAnnotationObjects: {Export2DIncludingAnnotationObjects}");
                }
                exporter.Export(view);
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