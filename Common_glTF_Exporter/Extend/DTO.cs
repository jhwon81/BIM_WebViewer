using System.Collections.Generic;

namespace RevitDataExport.DTO
{


    //////////////////////////////////////////////////////////////////////////////
    // Revit 데이터 
    // Document, Element, Parameter 추출 
    public class RvtFileDTO
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public List<ElementDTO> lstElementDTO { get; set; } = new List<ElementDTO>();
    }

    public class ElementDTO
    {
        public int ElementId { get; set; }
        public string UniqueId { get; set; }
        public string Name { get; set; }
        public string CategoryName { get; set; }
        public Point3dDTO BBoxMinPt { get; set; } = new Point3dDTO();
        public Point3dDTO BBoxMaxPt { get; set; } = new Point3dDTO();
        public List<ParameterDTO> Parameters { get; set; } = new List<ParameterDTO>();
    }

    public class ParameterDTO
    {
        public string Value { get; set; }
        public string BuiltInParameter { get; set; } // Key값. Parameter.Definition => InternalDefinition.BuiltInParameter 값. 
    }

    public class Point3dDTO
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }



    //////////////////////////////////////////////////////////////////////////////
    // 열거형 
    // StorageType, BuiltInParameter, BuiltInCategory 추출 
    public class EnumTypesDTO
    {
        public List<StorageTypeDTO> lstStorageTypeDTO { get; set; } = new List<StorageTypeDTO>();
        public List<BuiltInParameterDTO> lstBuiltInParameterDTO { get; set; } = new List<BuiltInParameterDTO>();
        public List<BuiltInCategoryDTO> lstBuiltInCategoryDTO { get; set; } = new List<BuiltInCategoryDTO>();
    }

    public class StorageTypeDTO
    {
        public int? Value { get; set; }
        public string Name { get; set; }
    }

    public class BuiltInParameterDTO
    {
        public int Value { get; set; }
        public string InternalName { get; set; }
        public string DisplayName { get; set; }
        public StorageTypeDTO StorageType { get; set; } = new StorageTypeDTO();
    }

    public class BuiltInCategoryDTO
    {
        public int Value { get; set; }
        public string InternalName { get; set; }
        public string DisplayName { get; set; }
    }

}
