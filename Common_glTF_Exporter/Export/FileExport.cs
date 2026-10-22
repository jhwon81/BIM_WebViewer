
using Common_glTF_Exporter.Core;
using Common_glTF_Exporter.Model;
using Common_glTF_Exporter.Windows.MainWindow;
using glTF.Manipulator.GenericSchema;
using glTF.Manipulator.Schema;
using glTF.Manipulator.Utils;
using RED;
using Revit_glTF_Exporter;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Buffer = glTF.Manipulator.Schema.Buffer;
using Material = glTF.Manipulator.Schema.Material;

namespace Common_glTF_Exporter.Export
{
    public static class FileExport
    {
        const string BIN = ".bin";
        const string GLTF = ".gltf";

        public static void Run(
            Preferences preferences,
            List<BufferView> bufferViews,
            List<Buffer> buffers,
            GLTFBinaryData binaryFileData,
            List<Scene> scenes,
            IndexedDictionary<Node> nodes,
            IndexedDictionary<glTF.Manipulator.Schema.Mesh> meshes,
            IndexedDictionary<BaseMaterial> materials,
            List<Accessor> accessors,
            List<Texture> textures,
            List<glTFImage> images)
        {
            if (preferences.format == FormatEnum.gltf)
            {
                string fileDirectory, gltfJson, gltfName;
                UTF8Encoding utf8WithoutBom;
                try // "Arithmetic operation resulted in an overflow." 예외가 glTF 에서만 발생하나?? glb 에서는 이런 예외 없었던것같은데. 
                {
                    BufferConfig.Run(bufferViews, buffers, preferences);
                    fileDirectory = string.Concat(preferences.path, BIN);
                    BinFile.Create(fileDirectory, binaryFileData); // 여기서 "Arithmetic operation resulted in an overflow." 예외 
                    gltfJson = GltfJson.Get(scenes, nodes.List, meshes.List, materials.List, buffers, bufferViews, accessors, textures, images, preferences);
                    gltfName = string.Concat(preferences.path, GLTF);
                    utf8WithoutBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                    File.WriteAllText(gltfName, gltfJson, utf8WithoutBom);
                    Log.d($"fileDirectory[{fileDirectory}] gltfName[{gltfName}]");
                }
                catch (Exception ex)
                {
                    Log.d(ex);
                }
            }
            else
            {
                try
                {
                    BufferConfig.Run(bufferViews, buffers, preferences);
                    string gltfJson = GltfJson.Get(scenes, nodes.List, meshes.List, materials.List, buffers, bufferViews, accessors, textures, images, preferences);
                    GlbFile.Create(preferences, binaryFileData, gltfJson);
                }
                catch (Exception ex)
                {
                    Log.d(ex);
                }
            }
        }
    }
}
