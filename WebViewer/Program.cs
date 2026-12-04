using Microsoft.AspNetCore.StaticFiles;

namespace ASPNET_WebCoreEmpty
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddCors(options =>
            {
                options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
            });
            builder.Services.AddControllers();  // 이게 있어야 함
            var app = builder.Build();
            app.UseCors();
            app.UseDefaultFiles();

            // ★ 핵심: .glb 및 .gltf 확장자를 서버가 인식하도록 MIME 타입 매핑 추가
            var provider = new FileExtensionContentTypeProvider();
            provider.Mappings[".glb"] = "model/gltf-binary";
            provider.Mappings[".gltf"] = "model/gltf+json";

            app.UseStaticFiles(new StaticFileOptions
            {
                ContentTypeProvider = provider
            });
            app.MapControllers();   // ← 이게 있어야 /api/... 동작
            // API 엔드포인트 예시
            //app.MapGet("/", () => "Hello World! ASP.NET 도커 단독 실행 성공!");
            //app.MapGet("/api/property", (string id) =>
            //{
            //    return Results.Ok(new { Id = id, Material = "콘크리트", Strength = "24MPa" });
            //});

            app.Run();
        }
    }
}
