using System;
using System.IO;
using System.Linq;
using glTF.Manipulator.GenericSchema;
using RED;

public static class BinFile
{
    /// <summary>
    /// Create a new .bin file using the optimized GLTFBinaryData.
    /// "Arithmetic operation resulted in an overflow." 예외 수정 
    /// FileStream 에 1.26GB 같은 대용량 데이터를 한번에 쓰지말고 32MB씩 조금씩 반복해서 쓴다. (Revit 2023 Samples\\rst_basic_sample_project.rvt) 
    /// </summary>
    public static void Create(string filename, GLTFBinaryData globalBuffer)
    {
        int cntWrite = 0;
        try
        {
            byte[] data = globalBuffer.ToArray();
            const int chunkSize = 32 * 1024 * 1024; // 32 MB
            using (FileStream fs = new FileStream(filename, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                for (int offset = 0; offset < data.Length;)
                {
                    int count = Math.Min(chunkSize, data.Length - offset);
                    fs.Write(data, offset, count);
                    offset += count;
                    cntWrite++; // fs.Write() 몇번호출하는지 확인용 
                }
                fs.Flush();
            }
            Log.d($"data.Length[{data.Length:#,##0}] chunkSize[{chunkSize:#,##0}] fs.Write() {cntWrite}회 호출 ");
        }
        catch (Exception ex)
        {
            Log.d(ex.ToString());
        }
    }
}
