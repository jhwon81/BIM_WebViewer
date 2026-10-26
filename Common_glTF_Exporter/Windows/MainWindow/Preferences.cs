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

        public ForgeTypeId units { get; set; }

        public string path { get; set; }

        public string fileName { get; set; }

        ///////////////////////////////////////////////////////////////////////////////////
        public string rvtPath { get; set; }

        public bool bOpenAndActiveDocument { get; set; }

        public bool bAppendRvtPath { get; set; } // 추출한 rvt path 를 gltf/glb 파일에 포함 여부 

        public bool bToDB { get; set; } // Element의 Parameter 정보를 DB에 저장할지 여부, true: gltf/glb에 최소한의 식별값인 Element UniqueId만 저장, false: gltf/glb에 모든 parameter 저장 

        public string create_table_sql_path { get; set; } // 테이블 생성 쿼리 파일 위치 

        public string insert_enum_sql_path { get; set; } // 열거형 타입 insert 쿼리 파일 위치 

        public string dirInput { get; set; }

        public string dirOutput { get; set; }
    }
}
