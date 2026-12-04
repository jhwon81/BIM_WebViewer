using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

// SDK Style 프로젝트  NET5+ 
//
// 기존 .NetFramework 4.x 용 프로젝트 파일과 다르다 
// 그동안 .NetFramework 4.x 용 프로젝트 파일을 사용해왔는데
// 앞으로 이 SDK Style 프로젝트를 사용하자 

namespace RvtExporter
{
    [Autodesk.Revit.Attributes.Transaction(Autodesk.Revit.Attributes.TransactionMode.Manual)]
    public class ExportGltfCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            return Result.Succeeded;
        }
    }
}
