namespace Common_glTF_Exporter
{
    using Autodesk.Revit.DB;

    public enum CompressionEnum
    {
        None,
        Meshopt,
        Draco,
        ZIP,
    }

    public enum FormatEnum
    {
        gltf,
        glb,
    }

    public enum MaterialsEnum
    {
        textures,
        materials,
        nonematerials
    }

    public class Preferences // SettingsConfig "leia.config" 파일의 데이터들을 Preferences DTO객체로 읽어옴 
    {
        public MaterialsEnum materials { get; set; }

        public FormatEnum format { get; set; }

        public bool normals { get; set; }

        public bool levels { get; set; }

        public bool grids { get; set; }

        public bool batchId { get; set; }

        public bool properties { get; set; }

        public bool relocateTo0 { get; set; }

        public bool flipAxis { get; set; }

        public CompressionEnum compression { get; set; }

#if REVIT2019 || REVIT2020

        public DisplayUnitType units { get; set; }

#else
        public ForgeTypeId units { get; set; }

#endif

        public string path { get; set; }

        public string fileName { get; set; }

        public string rvtPath { get; set; }

        public bool bOpenAndActiveDocument { get; set; }

        public bool bAppendRvtPath { get; set; } // 추출한 rvt path 를 gltf/glb 파일에 포함 여부 

        public bool bParametersToDB { get; set; } // Element의 Parameter 정보를 DB에 저장할지 여부, true: gltf/glb에 최소한의 식별값인 Element UniqueId만 저장, false: gltf/glb에 모든 parameter 저장 
    }
}
