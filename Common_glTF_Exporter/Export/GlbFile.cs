using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Common_glTF_Exporter.Core;
using Common_glTF_Exporter.Utils;
//using Common_glTF_Exporter.Windows.MainWindow;
using glTF.Manipulator.GenericSchema;
using RED;

namespace Common_glTF_Exporter.Export
{
    internal class GlbFile
    {/*
        public static void Create(Preferences preferences, GLTFBinaryData binaryFileData, string json)
        {
            byte[] jsonChunk = GlbJsonInfo.Get(json);
            int lenggg = jsonChunk.Length;
            byte[] binChunk = GlbBinInfo.Get(binaryFileData);
            byte[] headerChunk = GlbHeaderInfo.Get(jsonChunk, binChunk);

            string fileDirectory = string.Concat(preferences.path, ".glb");
            byte[] exportArray = headerChunk.Concat(jsonChunk).Concat(binChunk).ToArray();

            File.WriteAllBytes(fileDirectory, exportArray);
        }
        */

        // 위에 있는 원본 함수는 jsonChunk, binChunk, headerChunk 배열을 Concat 함수를 사용하다가 메모리 에러 발생
        // Concat 함수는 두개의 배열을 이어붙일때 메모리를 2배씩 늘려 할당하는 방식인데 이과정에서 버려지는 대용량 메모리 공간이 급증함
        // 3개의 배열 용량이 수백MB, 수GB 수준이면 Concat 함수 사용시 메모리 사용 과다로 문제 발생함. 특히 Concat 함수를 두번 연속 사용하다보니 메모리 문제 발생 가능성 더욱 높아짐 
        // 3개의 배열 Length 값을 더해서 최종 exportArray 크기를 정확히 계산후 메모리를 한번만 할당하여 해결 
        // 하지만 개선한 코드도 메모리를 대용량으로 사용하므로 잠재적 메모리 오류 가능성 남아있다 
        // 
        // 파일 스트림에 write 하는 방식으로 개선 필요함 
        // 
        //public static void Create(Preferences preferences, GLTFBinaryData binaryFileData, string json)
        //{ // 두 함수에서 배열들의 exportArray 길이값 동일한지 체크 
        //    try
        //    {
        //        string path = string.Concat(preferences.dirOutput, preferences.fileName);
        //        byte[] jsonChunk = GlbJsonInfo.Get(json);
        //        byte[] binChunk = GlbBinInfo.Get(binaryFileData);
        //        byte[] headerChunk = GlbHeaderInfo.Get(jsonChunk, binChunk);
        //        string fileDirectory = string.Concat(path, ".glb");
        //        int totalLength = headerChunk.Length + jsonChunk.Length + binChunk.Length; // 필요한 메모리 버퍼 크기를 미리 정확하게 계산 (int 범위 내) 
        //        byte[] exportArray = new byte[totalLength]; // 정확한 크기만큼 메모리 할당 

        //        // Buffer.BlockCopy를 사용하여 빠르게 메모리 복사 (LINQ보다 수십 배 빠름)  바로 아래처럼 3개의 스트림을 순서대로 이어서 쓴다 
        //        // exportArray : |--- headerChunk ---|------------------------ jsonChunk ------------------------|------ binChunk ------| 
        //        // 
        //        Buffer.BlockCopy(headerChunk, 0, exportArray, 0, headerChunk.Length); // exportArray 메모리에 headerChunk 복사 
        //        Buffer.BlockCopy(jsonChunk, 0, exportArray, headerChunk.Length, jsonChunk.Length); // exportArray 메모리에 jsonChunk 복사 
        //        Buffer.BlockCopy(binChunk, 0, exportArray, headerChunk.Length + jsonChunk.Length, binChunk.Length); // exportArray 메모리에 binChunk 복사 

        //        File.WriteAllBytes(fileDirectory, exportArray);
        //        Log.d($"fileDirectory[{fileDirectory}]");
        //    }
        //    catch (Exception ex)
        //    {
        //        Log.d(ex);
        //    }
        //}

        public static void Create(string dirOutput, string fileName, GLTFBinaryData binaryFileData, string json)
        { // 두 함수에서 배열들의 exportArray 길이값 동일한지 체크 
            try
            {
                string path = string.Concat(dirOutput, "\\", fileName);
                byte[] jsonChunk = GlbJsonInfo.Get(json);
                byte[] binChunk = GlbBinInfo.Get(binaryFileData);
                byte[] headerChunk = GlbHeaderInfo.Get(jsonChunk, binChunk);
                string fileDirectory = string.Concat(path, ".glb");
                int totalLength = headerChunk.Length + jsonChunk.Length + binChunk.Length; // 필요한 메모리 버퍼 크기를 미리 정확하게 계산 (int 범위 내) 
                byte[] exportArray = new byte[totalLength]; // 정확한 크기만큼 메모리 할당 

                // Buffer.BlockCopy를 사용하여 빠르게 메모리 복사 (LINQ보다 수십 배 빠름)  바로 아래처럼 3개의 스트림을 순서대로 이어서 쓴다 
                // exportArray : |--- headerChunk ---|------------------------ jsonChunk ------------------------|------ binChunk ------| 
                // 
                Buffer.BlockCopy(headerChunk, 0, exportArray, 0, headerChunk.Length); // exportArray 메모리에 headerChunk 복사 
                Buffer.BlockCopy(jsonChunk, 0, exportArray, headerChunk.Length, jsonChunk.Length); // exportArray 메모리에 jsonChunk 복사 
                Buffer.BlockCopy(binChunk, 0, exportArray, headerChunk.Length + jsonChunk.Length, binChunk.Length); // exportArray 메모리에 binChunk 복사 

                File.WriteAllBytes(fileDirectory, exportArray);
                Log.d($"[{fileDirectory}] 저장완료");
            }
            catch (Exception ex)
            {
                Log.d(ex);
            }
        }
    }
}
