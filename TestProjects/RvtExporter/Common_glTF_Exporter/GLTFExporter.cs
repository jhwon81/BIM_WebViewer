// GLTFExporter.cs
// Revit 2023 / .NET Framework 4.8
// Minimal UI-free IExportContext exporter. Geometry is flattened into triangle meshes.
// Supports .gltf + external .bin and self-contained .glb. Materials are basic diffuse colors;
// textures, normals, lights, RPC rendering, metadata, Draco and meshopt compression are not included.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Autodesk.Revit.DB;

namespace StandaloneGltfExport
{
    public enum GltfOutputFormat { Gltf, Glb }

    public static class GLTFExporter
    {
        /// <summary>Exports a Revit document using a 3D view's visibility settings.</summary>
        public static void Export(Document? document, View3D view, string outputPath, GltfOutputFormat format)
        {
            if (document == null) 
                throw new ArgumentNullException(nameof(document));
            if (view == null) 
                throw new ArgumentNullException(nameof(view));
            if (view.IsTemplate) 
                throw new ArgumentException("A view template cannot be exported.", nameof(view));
            if (string.IsNullOrWhiteSpace(outputPath)) 
                throw new ArgumentException("Output path is required.", nameof(outputPath));

            string extension = format == GltfOutputFormat.Glb ? ".glb" : ".gltf";
            if (!string.Equals(Path.GetExtension(outputPath), extension, StringComparison.OrdinalIgnoreCase))
                outputPath = Path.ChangeExtension(outputPath, extension);

            var context = new GLTFExportContext(document);
            var exporter = new CustomExporter(document, context)
            {
                IncludeGeometricObjects = true,
                ShouldStopOnError = false
            };
            exporter.Export(view);
            context.WriteFile(outputPath, format);
        }

        /// <summary>Exports the document's active 3D view, if it is a non-template View3D.</summary>
        public static void ExportActiveView(Document document, string outputPath, GltfOutputFormat format)
        {
            var view = document == null ? null : document.ActiveView as View3D;
            if (view == null) 
                throw new InvalidOperationException("The active view must be a 3D view.");
            Export(document, view, outputPath, format);
        }
    }

    public sealed class GLTFExportContext : IExportContext
    {
        private const float FeetToMeters = 0.3048f;
        private readonly Document _document;
        private readonly Stack<Transform> _transforms = new Stack<Transform>();
        private readonly List<object> _nodes = new List<object>();
        private readonly List<object> _meshes = new List<object>();
        private readonly List<object> _materials = new List<object>();
        private readonly List<object> _bufferViews = new List<object>();
        private readonly List<object> _accessors = new List<object>();
        private readonly List<byte> _binary = new List<byte>();
        private readonly Dictionary<string, int> _materialIds = new Dictionary<string, int>();
        private readonly List<object> _currentPrimitives = new List<object>();
        private ElementId _currentElementId = ElementId.InvalidElementId;
        private string? _currentElementName;
        private int _currentMaterial;
        private bool _cancelled;

        public GLTFExportContext(Document document)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
            _transforms.Push(Transform.Identity);
            _currentMaterial = GetOrCreateMaterial(new Color(190, 190, 190), 1.0);
        }

        public bool Start()
        {
            return true;
        }
        public void Finish() 
        { 
        }
        public bool IsCanceled() 
        { 
            return _cancelled; 
        }
        public void Cancel() 
        { 
            _cancelled = true; 
        }

        public RenderNodeAction OnViewBegin(ViewNode node) 
        { 
            return RenderNodeAction.Proceed; 
        }
        public void OnViewEnd(ElementId elementId) 
        { 
        }

        public RenderNodeAction OnElementBegin(ElementId elementId)
        {
            _currentElementId = elementId;
            Element e = _document.GetElement(elementId);
            _currentElementName = e == null ? "Element_" + elementId.IntegerValue : SafeName(e);
            _currentPrimitives.Clear();
            return RenderNodeAction.Proceed;
        }

        public void OnElementEnd(ElementId elementId)
        {
            if (_currentPrimitives.Count > 0)
            {
                int meshIndex = _meshes.Count;
                _meshes.Add(new { name = _currentElementName, primitives = _currentPrimitives.ToArray() });
                _nodes.Add(new { name = _currentElementName, mesh = meshIndex, extras = new { elementId = elementId.IntegerValue } });
            }
            _currentPrimitives.Clear();
            _currentElementId = ElementId.InvalidElementId;
        }

        public void OnMaterial(MaterialNode node)
        {
            try
            {
                if (node.MaterialId != ElementId.InvalidElementId)
                {
                    var material = _document.GetElement(node.MaterialId) as Autodesk.Revit.DB.Material;
                    if (material != null)
                        _currentMaterial = GetOrCreateMaterial(material.Color, Math.Max(0.0, Math.Min(1.0, 1.0 - material.Transparency / 100.0)));
                }
            }
            catch { /* Keep the last/default material if Revit has no usable material. */ }
        }

        public void OnPolymesh(PolymeshTopology polymesh)
        {
            if (polymesh == null || _currentElementId == ElementId.InvalidElementId) return;
            IList<XYZ> points = polymesh.GetPoints();
            IList<PolymeshFacet> facets = polymesh.GetFacets();
            if (points == null || points.Count < 3 || facets == null || facets.Count == 0) return;

            var positions = new List<float>(points.Count * 3);
            Transform transform = _transforms.Peek();
            foreach (XYZ p in points)
            {
                XYZ q = transform.OfPoint(p);
                // Revit uses Z-up and feet; glTF convention is Y-up and meters.
                positions.Add((float)(q.X * FeetToMeters));
                positions.Add((float)(q.Z * FeetToMeters));
                positions.Add((float)(-q.Y * FeetToMeters));
            }

            var indices = new List<uint>(facets.Count * 3);
            foreach (PolymeshFacet facet in facets)
            {
                IList<int> v = facet.GetVertices();
                if (v == null || v.Count < 3) continue;
                // Axis conversion has positive determinant, so the original winding is preserved.
                indices.Add((uint)v[0]); indices.Add((uint)v[1]); indices.Add((uint)v[2]);
            }
            if (indices.Count == 0) return;

            int positionAccessor = AddFloatAccessor(positions, 34962, 3, "VEC3", true);
            int indexAccessor = AddIndexAccessor(indices);
            _currentPrimitives.Add(new { attributes = new Dictionary<string, int> { { "POSITION", positionAccessor } }, indices = indexAccessor, material = _currentMaterial, mode = 4 });
        }

        public RenderNodeAction OnInstanceBegin(InstanceNode node)
        {
            _transforms.Push(_transforms.Peek().Multiply(node.GetTransform()));
            return RenderNodeAction.Proceed;
        }
        public void OnInstanceEnd(InstanceNode node) { if (_transforms.Count > 1) _transforms.Pop(); }

        public RenderNodeAction OnLinkBegin(LinkNode node)
        {
            // Linked model geometry is intentionally excluded in this standalone version.
            return RenderNodeAction.Skip;
        }
        public void OnLinkEnd(LinkNode node) { }
        public RenderNodeAction OnFaceBegin(FaceNode node) { return RenderNodeAction.Proceed; }
        public void OnFaceEnd(FaceNode node) { }
        public void OnRPC(RPCNode node) { }
        public void OnLight(LightNode node) { }

        private int GetOrCreateMaterial(Color color, double alpha)
        {
            string key = color.Red + "," + color.Green + "," + color.Blue + "," + alpha.ToString("R", CultureInfo.InvariantCulture);
            int found;
            if (_materialIds.TryGetValue(key, out found)) return found;
            int id = _materials.Count;
            _materials.Add(new
            {
                name = "Material_" + id,
                pbrMetallicRoughness = new
                {
                    baseColorFactor = new[] { color.Red / 255.0, color.Green / 255.0, color.Blue / 255.0, alpha },
                    metallicFactor = 0.0,
                    roughnessFactor = 0.8
                },
                alphaMode = alpha < 1.0 ? "BLEND" : "OPAQUE",
                doubleSided = true
            });
            _materialIds[key] = id;
            return id;
        }

        private int AddFloatAccessor(List<float> values, int target, int components, string type, bool bounds)
        {
            AlignBinary(4);
            int offset = _binary.Count;
            foreach (float f in values) AddInt32(BitConverter.ToInt32(BitConverter.GetBytes(f), 0));
            int length = _binary.Count - offset;
            int view = _bufferViews.Count;
            _bufferViews.Add(new { buffer = 0, byteOffset = offset, byteLength = length, target = target });
            var accessor = new Dictionary<string, object>
            {
                { "bufferView", view }, { "byteOffset", 0 }, { "componentType", 5126 },
                { "count", values.Count / components }, { "type", type }
            };
            if (bounds && values.Count >= components)
            {
                double[] min = new double[components], max = new double[components];
                for (int c = 0; c < components; c++) min[c] = max[c] = values[c];
                for (int i = components; i < values.Count; i++) { int c = i % components; min[c] = Math.Min(min[c], values[i]); max[c] = Math.Max(max[c], values[i]); }
                accessor["min"] = min; accessor["max"] = max;
            }
            int index = _accessors.Count; _accessors.Add(accessor); return index;
        }

        private int AddIndexAccessor(List<uint> values)
        {
            AlignBinary(4);
            int offset = _binary.Count;
            foreach (uint value in values) AddUInt32(value);
            int view = _bufferViews.Count;
            _bufferViews.Add(new { buffer = 0, byteOffset = offset, byteLength = _binary.Count - offset, target = 34963 });
            int index = _accessors.Count;
            _accessors.Add(new { bufferView = view, byteOffset = 0, componentType = 5125, count = values.Count, type = "SCALAR", min = new[] { (double)values.Min() }, max = new[] { (double)values.Max() } });
            return index;
        }

        private void AlignBinary(int alignment) { while (_binary.Count % alignment != 0) _binary.Add(0); }
        private void AddInt32(int value) { _binary.AddRange(BitConverter.GetBytes(value)); }
        private void AddUInt32(uint value) { _binary.AddRange(BitConverter.GetBytes(value)); }
        private static string SafeName(Element element) { try { return element.Name ?? ("Element_" + element.Id.IntegerValue); } catch { return "Element_" + element.Id.IntegerValue; } }

        public void WriteFile(string outputPath, GltfOutputFormat format)
        {
            if (_meshes.Count == 0 && _nodes.Count == 0)
                throw new InvalidOperationException("No triangle geometry was exported. Check the selected 3D view and its visibility settings.");

            var scene = new
            {
                asset = new { version = "2.0", generator = "Standalone Revit GLTFExportContext" },
                scene = 0,
                scenes = new[] { new { nodes = Enumerable.Range(0, _nodes.Count).ToArray() } },
                nodes = _nodes.ToArray(),
                meshes = _meshes.ToArray(),
                materials = _materials.ToArray(),
                buffers = new object[0],
                bufferViews = _bufferViews.ToArray(),
                accessors = _accessors.ToArray()
            };
            var jsonOptions = new JsonSerializerOptions
            {
                MaxDepth = 100,
                WriteIndented = false
            };
            string json;
            byte[] jsonBytes;
            if (format == GltfOutputFormat.Gltf)
            {
                string binName = Path.GetFileNameWithoutExtension(outputPath) + ".bin";
                var gltf = new
                {
                    asset = scene.asset,
                    scene = scene.scene,
                    scenes = scene.scenes,
                    nodes = scene.nodes,
                    meshes = scene.meshes,
                    materials = scene.materials,
                    buffers = new[] { new { uri = binName, byteLength = _binary.Count } },
                    bufferViews = scene.bufferViews,
                    accessors = scene.accessors
                };
                json = JsonSerializer.Serialize(gltf, jsonOptions);
                jsonBytes = Encoding.UTF8.GetBytes(json);
                File.WriteAllBytes(Path.ChangeExtension(outputPath, ".bin"), _binary.ToArray());
                File.WriteAllBytes(outputPath, jsonBytes);
            }
            else
            {
                var gltf = new
                {
                    asset = scene.asset,
                    scene = scene.scene,
                    scenes = scene.scenes,
                    nodes = scene.nodes,
                    meshes = scene.meshes,
                    materials = scene.materials,
                    buffers = new[] { new { byteLength = _binary.Count } },
                    bufferViews = scene.bufferViews,
                    accessors = scene.accessors
                };
                json = JsonSerializer.Serialize(gltf, jsonOptions);
                jsonBytes = Encoding.UTF8.GetBytes(json);
                WriteGlb(outputPath, jsonBytes, _binary.ToArray());
            }
        }

        private static void WriteGlb(string path, byte[] json, byte[] bin)
        {
            int jsonLength = (json.Length + 3) & ~3;
            int binLength = (bin.Length + 3) & ~3;
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(0x46546C67); // glTF magic
                writer.Write(2u);
                writer.Write((uint)(12 + 8 + jsonLength + 8 + binLength));
                writer.Write((uint)jsonLength); writer.Write(0x4E4F534A); // JSON chunk
                writer.Write(json);
                for (int i = json.Length; i < jsonLength; i++) writer.Write((byte)0x20);
                writer.Write((uint)binLength); writer.Write(0x004E4942); // BIN chunk
                writer.Write(bin);
                for (int i = bin.Length; i < binLength; i++) writer.Write((byte)0);
            }
        }
    }
}
