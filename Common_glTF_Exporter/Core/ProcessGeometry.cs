using Autodesk.Revit.DB;
using Common_glTF_Exporter.Model;
using Common_glTF_Exporter.Utils;
using Common_glTF_Exporter.Windows.MainWindow;
using glTF.Manipulator.GenericSchema;
using glTF.Manipulator.Schema;
using glTF.Manipulator.Utils;
using Revit_glTF_Exporter;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml.Linq;

namespace Common_glTF_Exporter.Core
{
    public static class ProcessGeometry
    {
        public static void ProcessNode(IndexedDictionary<Node> nodes, Node rootNode, IndexedDictionary<glTF.Manipulator.Schema.Mesh> meshes,
            Preferences preferences, GLTFBinaryData globalBuffer, List<BufferView> bufferViews, List<Accessor> accessors, IndexedDictionary<BaseMaterial> materials,
            IndexedDictionary<GeometryDataObject> dataObject, Element currentElement)
        {

            Extras extras = new Extras();

            if (preferences.properties)
            {
                var parameters = Util.GetElementParameters(currentElement, true);
                parameters["UniqueId"] = currentElement.UniqueId;

                if (currentElement.Category != null)
                    parameters["Category"] = currentElement.Category.Name;

                extras.parameters = parameters;
            }

            Node newNode = new Node()
            {
                name = Util.ElementDescription(currentElement),
                extras = extras
            };

            long elmId;

#if REVIT2024 || REVIT2025 || REVIT2026 || REVIT2027
            elmId = currentElement.Id.Value;
#else
            elmId = currentElement.Id.IntegerValue;
#endif

            nodes.AddOrUpdateCurrent(currentElement.UniqueId, newNode);
            rootNode.children.Add(nodes.CurrentIndex);

            glTF.Manipulator.Schema.Mesh newMesh = new glTF.Manipulator.Schema.Mesh
            {
                name = currentElement.Name,
                primitives = new List<MeshPrimitive>()
            };

            meshes.AddOrUpdateCurrent(currentElement.UniqueId, newMesh);
            nodes.CurrentItem.mesh = meshes.CurrentIndex;

            foreach (KeyValuePair<string, GeometryDataObject> kvp in dataObject.Dict)
            {
                MeshPrimitive primitive = new MeshPrimitive();
                GLTFBinaryData gLTFBinaryDataElement = globalBuffer;

                if (preferences.materials == MaterialsEnum.textures)
                {
                    GLTFBinaryDataUtils.ExportUVs(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);
                }

                GLTFBinaryDataUtils.ExportVertices(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);

                if (preferences.normals)
                {
                    GLTFBinaryDataUtils.ExportNormals(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);
                }

                if (preferences.batchId)
                {
                    GLTFBinaryDataUtils.ExportBatchId(elmId, kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);
                }

                int indexAcessor = GLTFBinaryDataUtils.ExportFaces(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors);

                primitive.indices = indexAcessor;

                if (preferences.materials != MaterialsEnum.nonematerials)
                {
                    primitive.material = materials.GetIndexFromUUID(kvp.Value.MaterialInfo.uuid);
                }

                meshes.CurrentItem.primitives.Add(primitive);
                meshes.CurrentItem.name = currentElement.Name;

                var g = kvp.Value;
                g.Vertices.Clear();
                g.Normals.Clear();
                g.Uvs.Clear();
                g.Faces.Clear();
            }
        }


        /// <summary>
        /// Element 속성정보들을 DB에 저장 
        /// Element.Parameters 속성정보들중에 Element.UniqueId 값 하나만 Node에 저장하고 나머지 속성정보들은 DB에 저장. 
        /// 
        /// </summary>
        /// <param name="nodes"></param>
        /// <param name="rootNode"></param>
        /// <param name="meshes"></param>
        /// <param name="preferences"></param>
        /// <param name="globalBuffer"></param>
        /// <param name="bufferViews"></param>
        /// <param name="accessors"></param>
        /// <param name="materials"></param>
        /// <param name="dataObject"></param>
        /// <param name="currentElement"></param>
        public static void ProcessNodeDB(
            IndexedDictionary<Node> nodes,
            Node rootNode,
            IndexedDictionary<glTF.Manipulator.Schema.Mesh> meshes,
            Preferences preferences,
            GLTFBinaryData globalBuffer,
            List<BufferView> bufferViews,
            List<Accessor> accessors,
            IndexedDictionary<BaseMaterial> materials,
            IndexedDictionary<GeometryDataObject> dataObject,
            Element currentElement
            )
        {

            Extras extras = new Extras();

            if (preferences.properties)
            {
                Dictionary<string, string> parameters;
                bool bSaveParamToDb = true; // 속성들을 DB에 저장 
                if (bSaveParamToDb)
                {
                    // Node - UniqueId 하나만 저장 
                    parameters = new Dictionary<string, string>();
                    parameters["UniqueId"] = currentElement.UniqueId;
                    extras.parameters = parameters;

                    // DB - UniqueId, Category, BoundingBox를 포함한 모든 속성들 저장 
                    parameters = Util.GetElementParameters(currentElement, true);
                    parameters["UniqueId"] = currentElement.UniqueId;
                    if (currentElement.Category != null)
                        parameters["Category"] = currentElement.Category.Name;

                    // BoundingBoxXYZ 추출, 저장 
                    Document doc = currentElement.Document;
                    ElementId activeViewId = doc.ActiveView.Id;
                    var view3d = (doc.GetElement(activeViewId) as Element) as Autodesk.Revit.DB.View3D;
                    Autodesk.Revit.DB.BoundingBoxXYZ bbox = currentElement.get_BoundingBox(view3d);
                    parameters["bbox.Min.X"] = bbox.Min.X.ToString();
                    parameters["bbox.Min.Y"] = bbox.Min.Y.ToString();
                    parameters["bbox.Min.Z"] = bbox.Min.Z.ToString();
                    parameters["bbox.Max.X"] = bbox.Max.X.ToString();
                    parameters["bbox.Max.Y"] = bbox.Max.Y.ToString();
                    parameters["bbox.Max.Z"] = bbox.Max.Z.ToString();

                    // DB 
                    DatabaseUtil.InsertToSqlite(parameters);
                }
                else
                {
                    // Node - UniqueId, Category를 포함한 모든 속성들 저장 
                    parameters = Util.GetElementParameters(currentElement, true);
                    parameters["UniqueId"] = currentElement.UniqueId;
                    if (currentElement.Category != null)
                        parameters["Category"] = currentElement.Category.Name;
                    extras.parameters = parameters;
                }
            }

            Node newNode = new Node()
            {
                name = Util.ElementDescription(currentElement),
                extras = extras
            };

            long elmId;

#if REVIT2024 || REVIT2025 || REVIT2026 || REVIT2027
            elmId = currentElement.Id.Value;
#else
            elmId = currentElement.Id.IntegerValue;
#endif

            nodes.AddOrUpdateCurrent(currentElement.UniqueId, newNode);
            rootNode.children.Add(nodes.CurrentIndex);

            glTF.Manipulator.Schema.Mesh newMesh = new glTF.Manipulator.Schema.Mesh
            {
                name = currentElement.Name,
                primitives = new List<MeshPrimitive>()
            };

            meshes.AddOrUpdateCurrent(currentElement.UniqueId, newMesh);
            nodes.CurrentItem.mesh = meshes.CurrentIndex;

            foreach (KeyValuePair<string, GeometryDataObject> kvp in dataObject.Dict)
            {
                MeshPrimitive primitive = new MeshPrimitive();
                GLTFBinaryData gLTFBinaryDataElement = globalBuffer;

                if (preferences.materials == MaterialsEnum.textures)
                {
                    GLTFBinaryDataUtils.ExportUVs(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);
                }

                GLTFBinaryDataUtils.ExportVertices(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);

                if (preferences.normals)
                {
                    GLTFBinaryDataUtils.ExportNormals(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);
                }

                if (preferences.batchId)
                {
                    GLTFBinaryDataUtils.ExportBatchId(elmId, kvp.Value, gLTFBinaryDataElement, bufferViews, accessors, primitive);
                }

                int indexAcessor = GLTFBinaryDataUtils.ExportFaces(kvp.Value, gLTFBinaryDataElement, bufferViews, accessors);

                primitive.indices = indexAcessor;

                if (preferences.materials != MaterialsEnum.nonematerials)
                {
                    primitive.material = materials.GetIndexFromUUID(kvp.Value.MaterialInfo.uuid);
                }

                meshes.CurrentItem.primitives.Add(primitive);
                meshes.CurrentItem.name = currentElement.Name;

                var g = kvp.Value;
                g.Vertices.Clear();
                g.Normals.Clear();
                g.Uvs.Clear();
                g.Faces.Clear();
            }
        } // 
    }
}
