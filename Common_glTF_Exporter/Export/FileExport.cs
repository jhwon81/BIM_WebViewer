
using Common_glTF_Exporter.Core;
using Common_glTF_Exporter.Model;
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
            FormatEnum format,
            string dirOutput,
            string fileName,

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
            if (format == FormatEnum.gltf)
            {
                string fileDirectory, gltfJson, gltfName;
                UTF8Encoding utf8WithoutBom;
                try
                {
                    string path = string.Concat(dirOutput, "\\", fileName); // 확장자 제외한 path 
                    BufferConfig.Run(bufferViews, buffers, format, fileName);
                    fileDirectory = string.Concat(path, BIN);
                    BinFile.Create(fileDirectory, binaryFileData);
                    gltfJson = GltfJson.Get(scenes, nodes.List, meshes.List, materials.List, buffers, bufferViews, accessors, textures, images, preferences);
                    gltfName = string.Concat(path, GLTF);
                    utf8WithoutBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
                    File.WriteAllText(gltfName, gltfJson, utf8WithoutBom);
                    Log.d($"[{fileDirectory}] [{gltfName}] 저장완료");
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
                    BufferConfig.Run(bufferViews, buffers, format, fileName);
                    string gltfJson = GltfJson.Get(scenes, nodes.List, meshes.List, materials.List, buffers, bufferViews, accessors, textures, images, preferences);
                    GlbFile.Create(dirOutput, fileName, binaryFileData, gltfJson);
                }
                catch (Exception ex)
                {
                    Log.d(ex);
                }
            }
        }
    }
}
