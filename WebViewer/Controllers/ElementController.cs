using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using System.Reflection.PortableExecutable;

namespace ASPNET_WebCoreEmpty.Controllers
{
    // Controllers/ElementController.cs
    [ApiController]
    [Route("api/[controller]")]
    public class ElementController : ControllerBase
    {
        private readonly string _connectionString;

        public ElementController(IConfiguration config)
        {
            _connectionString = config.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
        }

        // ▼ 바로 이 부분에 추가하시면 됩니다 (데이터를 담는 단순 클래스)
        public class ElementRequest
        {
            public string? FilePath { get; set; }
            public string? UniqueId { get; set; }
        }

        [HttpPost]
        public async Task<IActionResult> GetByUniqueId([FromBody] ElementRequest req)
        {
            await using var conn = new Microsoft.Data.SqlClient.SqlConnection(_connectionString);
            await conn.OpenAsync();
            int? ElementId = null;
            string? ElementName = null, FileName = Path.GetFileName(req.FilePath), UniqueId = req.UniqueId,
                CategoryInternalName, CategoryDisplayName = null, ParameterInternalName = null, ParameterDisplayName = null, Value = null;
            //double? bboxMinX = null, bboxMinY = null, bboxMinZ = null, bboxMaxX = null, bboxMaxY = null, bboxMaxZ = null;
            Dictionary<string, string> ElementData = new Dictionary<string, string>();

            string sql;
            try
            { // JOIN 
                sql = """
                    SELECT
                        f.Name AS FileName,
                        e.ElementId,
                        e.UniqueId,
                        e.Name,
                        bic.InternalName AS CategoryInternalName,
                        bic.DisplayName AS CategoryDisplayName,
                        bip.InternalName AS ParameterInternalName,
                        bip.DisplayName AS ParameterDisplayName,
                        p.Value AS ParameterValue
                    FROM T5_Element e
                    INNER JOIN T4_File f
                        ON e.FileDbId = f.Id
                    LEFT JOIN T3_BuiltInCategory bic
                        ON e.BicDbId = bic.Id
                    LEFT JOIN T6_Parameter p
                        ON e.Id = p.ElementDbId
                    LEFT JOIN T2_BuiltInParameter bip
                        ON p.BipDbId = bip.Id
                    WHERE e.UniqueId = @UniqueId
                      AND f.Name = @FileName
                    """;
                await using var cmd = new Microsoft.Data.SqlClient.SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@FileName", FileName);
                cmd.Parameters.AddWithValue("@UniqueId", UniqueId);
                await using var reader = await cmd.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                    return NotFound();
                int FieldCount, Depth;
                bool bHasRows;
                bool bElementSet = false;
                while (await reader.ReadAsync())
                {
                    FieldCount = reader.FieldCount;
                    Depth = reader.Depth;
                    bHasRows = reader.HasRows;
                    if (bElementSet == false)
                    {
                        FileName = reader.GetString(0);
                        ElementId = reader.GetInt32(1);
                        UniqueId = reader.GetString(2);
                        ElementName = reader.GetString(3);
                        CategoryInternalName = reader.GetString(4); // 
                        CategoryDisplayName = reader.GetString(5);
                        bElementSet = true;
                        ElementData["FileName"] = FileName;
                        ElementData["ElementId"] = ElementId.Value.ToString();
                        ElementData["UniqueId"] = UniqueId;
                        ElementData["ElementName"] = ElementName;
                        ElementData["CategoryDisplayName"] = CategoryDisplayName;
                    }
                    ParameterInternalName = reader.GetString(6); // 
                    ParameterDisplayName = reader.GetString(7);
                    Value = reader.GetString(8);
                    ElementData[ParameterDisplayName] = Value;
                }

                await reader.DisposeAsync(); // 또는 await using이 끝나게
            }
            catch (Exception ex)
            {
                ex.ToString();
            }
            return Ok(ElementData);
        } // GetByUniqueId() 

    }
}

