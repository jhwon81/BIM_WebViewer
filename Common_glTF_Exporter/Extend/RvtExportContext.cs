using Autodesk.Revit.DB;
using Common_glTF_Exporter.EportUtils;
using Common_glTF_Exporter.Export;
using Common_glTF_Exporter.Model;
using Common_glTF_Exporter.Transform;
using Common_glTF_Exporter.Utils;
using glTF.Manipulator.GenericSchema;
using glTF.Manipulator.Schema;
using glTF.Manipulator.Utils;
using RED;
using Revit_glTF_Exporter;
using Revit_glTF_Exporter.Models;
using RvtExportUtil;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Windows.Controls;
using System.Windows.Interop;
using Buffer = glTF.Manipulator.Schema.Buffer;
using View = Autodesk.Revit.DB.View;

/// 1. MyGLTFExportContext - GLTFExportContext (gltf/glb) 확장 
// -RvtFileDTO 객체에 rvt파일정보, Element정보, Parameter정보 저장 
// -RvtFileDTO 객체를 DB에 저장 

/// 2. GLTFExportContext - doc.ActiveView 사용 제거 
// -batch 작업을 위해 rvt 도면의 열기-추출-닫기 를 반복해야하는데 도면 열기 함수 두가지 
// UIApplication.OpenAndActivateDocument(path) - 활성문서로 열기  UIDocument 반환시 null 반환하는 도면이 있다
// Revit Sample 폴더 도면 13개중에 サンプル構造, BIM_Projekt_Golden_Nugget-Gebaeudetechnik 두가지가 UIDocument 를 null로 반환하여 추출 불가 

// UIApplication.Application.OpenDocumentFile(path) - 비활성문서로 열기 
// Document 객체 반환하며, 13개 도면 모두 추출 성공 
// 그대신 GLTFExportContext.currentView 에 doc.ActiveView 를 지정하는 문제. 
// 이 부분은 doc.ActiveView 를 "{3D}" 뷰 또는 다른 임의의 View3D 객체를 지정하도록 수정함 
// 이 뷰를 바꾸지 않으면 비활성문서로 열어 추출하는것은 불가능 


// Revit_glTF_Exporter 오픈소스는 팝업창이 띄워지고 rvt 파일 하나당 gltf/glb 파일을 추출하는 방식이다 
// batch 작업을 고려한 오픈소스가 아니다 

// 내 목표는 여러 rvt 파일들을 batch 작업으로 추출하는것이므로 GLTFExportContext는 UI 의존성이 없어야한다 
// GLTFExportContext 내에 ProgressBar 관련 UI 코드가 있어서 GLTFExportContext 소스 수정은 불가피함 
// 대신 GLTFExportContext 소스 수정은 UI와의 결합도를 제거하는것으로 한정함 
// batch 작업이 가능한 UI의종성이 제거된 형태로만 수정하고 

// MyGLTFExportContext 클래스에 RvtFileDTO 추출 및 DB연동 기능을 추가한다 


namespace Common_glTF_Exporter.Core
{
    // GLTFExportContext를 내부 멤버로 두고 IExportContext를 구현 
    // Rvt 모델 객체들의 DTO 추출을 위한 클래스 
    public class RvtExportContext : IExportContext
    {
        private readonly GLTFExportContext _exporter;

        public RvtExportContext(Document doc, View view)
        {
            _exporter = new GLTFExportContext(doc, view);
            MySettings.RvtPath = doc.PathName; // 필요 
            Log.d($"doc[{doc.PathName}] view[{view.Name}]");
        }

        public bool Start() // 
        {
            bool bRes = _exporter.Start();
            ExportContextToDTO.Create(_exporter.currentDocument);
            Log.d(bRes);
            return bRes;
        }

        public void Finish() // 
        {
            _exporter.Finish();
            if (MySettings.Values.bToSqlite)
            { // Sqlite에 저장 
                SqliteHelper.CommitWithSQL(ExportContextToDTO.rvtFileDTO);
            }
            if (MySettings.Values.bToMSSQL)
            { // MSSQL에 저장 
                MssqlHelper.CommitDbEntities(ExportContextToDTO.rvtFileDTO);
            }
            if (MySettings.Values.bExportModelDataToJson)
            { // RvtFileDTO 객체를 json 으로 저장하여 sql 쿼리문 생성할때 활용 가능 (Revit 띄우지 않고 일반 콘솔앱에서 sql 생성 테스트용) 
                string fileNameWithoutExt = Path.GetFileNameWithoutExtension(ExportContextToDTO.rvtFileDTO.Path);
                string fileName = MySettings.Values.bShouldPrependTimeStampToFilename ? $"{Globals.TimeStamp(0)} {fileNameWithoutExt}" : fileNameWithoutExt;
                string jsonPath = Path.GetFullPath($@"{MySettings.OutputDir}\{fileName}.json");
                SqliteHelper.ToJson(jsonPath, ExportContextToDTO.rvtFileDTO);
                Log.d(jsonPath);
            }
            else
            {
                Log.d();
            }
        }

        public RenderNodeAction OnElementBegin(ElementId elementId)
        {
            RenderNodeAction res = _exporter.OnElementBegin(elementId);
            return res;
        }

        public void OnElementEnd(ElementId elementId) // 
        {
            _exporter.OnElementEnd(elementId);
            if (_exporter.currentElement != null)
            {
                ExportContextToDTO.AddElement(_exporter.currentElement, _exporter.currentView);
            }
        }

        public void OnMaterial(MaterialNode node)
        {
            _exporter.OnMaterial(node);
        }

        public void OnPolymesh(PolymeshTopology polymesh)
        {
            _exporter.OnPolymesh(polymesh);
        }

        public RenderNodeAction OnInstanceBegin(InstanceNode node)
        {
            RenderNodeAction res = _exporter.OnInstanceBegin(node);
            return res;
        }

        public void OnInstanceEnd(InstanceNode node)
        {
            _exporter.OnInstanceEnd(node);
        }

        public bool IsCanceled()
        {
            bool bRes = _exporter.IsCanceled();
            return bRes;
        }

        public RenderNodeAction OnViewBegin(ViewNode node)
        {
            RenderNodeAction res = _exporter.OnViewBegin(node);
            return res;
        }

        public void OnViewEnd(ElementId elementId)
        {
            _exporter.OnViewEnd(elementId);
        }

        public RenderNodeAction OnLinkBegin(LinkNode node)
        {
            RenderNodeAction res = _exporter.OnLinkBegin(node);
            Log.d($"res[{res}] [{node.GetDocument().PathName}]");
            return res;
        }

        public void OnLinkEnd(LinkNode node)
        {
            _exporter.OnLinkEnd(node);
            Log.d($"[{node.GetDocument().PathName}]");
        }

        public RenderNodeAction Begin(FaceNode node)
        {
            RenderNodeAction res = _exporter.Begin(node);
            return res;
        }

        public void OnRPC(RPCNode node)
        {
            _exporter.OnRPC(node);
        }

        public void OnLight(LightNode node)
        {
            _exporter.OnLight(node);
        }

        public RenderNodeAction OnFaceBegin(FaceNode node)
        {
            RenderNodeAction res = _exporter.OnFaceBegin(node);
            return res;
        }

        public void OnFaceEnd(FaceNode node)
        {
            _exporter.OnFaceEnd(node);
        }

    }


    // Revit Model 요소들 - Document, Element, Parameter  =>  DTO 변환 
    // 이 클래스는 Autodesk.Revit.DB 의존성 
    // RvtDTOExportContext 에서 사용 
    public static class ExportContextToDTO
    {
        public static RvtFileDTO rvtFileDTO { get; set; }

        // Autodesk.Revit.DB.Document DTO 객체 생성하여 반환 
        public static void Create(Document doc)
        {
            rvtFileDTO = new RvtFileDTO();
            rvtFileDTO.Path = doc.PathName;
            rvtFileDTO.Name = Path.GetFileName(rvtFileDTO.Path);
        }

        // Autodesk.Revit.DB.Element DTO 객체 생성 및 Element의 Parameter도 DTO 생성하여 RvtFileDTO에 append 
        public static void AddElement(Element elem, View view) // view: BoundingBoxXYZ 추출에 필요함 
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
    }


}