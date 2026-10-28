namespace Common_glTF_Exporter.Export
{
    using Common_glTF_Exporter.Utils;
    using dracowrapper;
    using System.Collections.Generic;
    using System.IO;

    public class Compression
    {
        /// <summary>
        /// Run compression.
        /// </summary>
        public static void Run()
        {
            switch (MySettings.Values.compression)
            {
                case CompressionEnum.ZIP:
                    ZIP.Compress();
                    break;
                case CompressionEnum.Draco:
                    Draco.Compress();
                    break;
                case CompressionEnum.Meshopt:
                    MeshOpt.Compress();
                    break;
                default:
                    break;
            }
        }

    }
}
