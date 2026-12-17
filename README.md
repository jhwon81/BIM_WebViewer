# BIM_WebViewer

### gltf/glb를 웹뷰어에 로딩하고 사용자가 선택한 객체의 BIM 속성정보를 표시하는 기본적인 수준의 웹뷰어

![image](./Asset/00.webp)  
![image](./Asset/01.webp)  

<br><br><br><br>

## 1. 구조
- Revit Addin
- Docker Container(WSL2)
- Web Viewer

![image](./Asset/02.png)  

<br><br>

## 1.1 Revit Addin
- rvt 파일들의 형상정보는 gltf/glb파일로 저장하고 Element/Parameter 속성정보들은 DB에 저장 
- 현재 Revit 2023 버전만 지원

![image](./Asset/03.png)

<br>

### 1.1.1 revit-glTF-exporter 오픈소스 사용
- https://github.com/EverseDevelopment/revit-glTF-exporter
<br>
이 오픈소스는 팝업창을 띄워 사용자가 rvt 파일 하나씩 선택하여 gltf/glb파일을 저장하는 구조라서 일괄 추출에 부적합하여 소스 수정이 필요
<br>

- 수정사항
<br>사용자가 rvt 파일 하나씩 선택하여 gltf/glb 파일 추출하는 구조 -> UI 팝업 제거하고 rvt파일 폴더를 지정하여 일괄 추출하도록 수정
<br>gltf/glb에 형상정보, 속성정보 두가지 모두 저장하는 구조 -> 속성정보는 DB에 저장하도록 수정 
<br>대용량 파일 저장시 에러 발생 -> 수정 

### 1.1.2 실행폴더
C:\Users\[사용자계정]\AppData\Roaming\Autodesk\ApplicationPlugins\RevitExporter.bundle\Contents\2023
<br><br>
C:\Users\[사용자계정]\AppData\Roaming\Autodesk\ApplicationPlugins\RevitExporter.bundle\Contents\2023\Data 폴더 파일 목록
<br>
- ConnectionString.json
            <br>MSSQL2025 연결문자열: DB명, ID, PW 포함 
- CREATE_TABLE.sql
            <br>sqlite 용 테이블 생성 sql 파일 
- EnumTypes.json
            <br>Revit 2023 API BuiltInParameter, BuiltInCategory 열거형 정보
            <br>열거형 값, 열거형 InternalName, 열거형 DisplayName, StorageType 
- INSERT_EnumTypes.sql
            <br>DB에 EnumTypes.json 데이터를 테이블에 추가하도록 생성한 sql 
- JOIN.sql
            <br>미사용

### 1.1.3 데이터폴더
C:\Users\[사용자계정]\AppData\Local\RevitExporter
<br>
이 폴더에는 3개 폴더 Input, Output, Log 와 설정파일 MySettings.json이 있다

### 1.1.3.1 Input 폴더
C:\Users\[사용자계정]\AppData\Local\RevitExporter\Input
<br>
Input 폴더에는 C:\Program Files\Autodesk\Revit 2023\Samples 경로의 rvt 파일 13개를 복사함
- 설정파일 MySettings.json (default설정값)
<br>

```json
{
  "materials": "materials",
  "format": "gltf",
  "normals": true,
  "levels": true,
  "grids": true,
  "batchId": true,
  "properties": true,
  "relocateTo0": true,
  "flipAxis": true,
  "compression": "None",
  "units": "autodesk.unit.unit:feet-1.0.1",
  "bShouldStopOnError": false,
  "bAppendRvtPath": true,
  "bShouldPrependTimeStampToFilename": true,
  "bToMSSQL": true,
  "bToSqlite": true,
  "bExportModelDataToSQL": true,
  "bExportModelDataToJson": true
}
```

- format
           <br>gltf, glb 둘중 하나 지정
- bShouldPrependTimeStampToFilename
           <br>Revit Addin 이 생성하는 gltf/glb, sql, sqlite, json 파일명에 "261204_172240_613" 형태의 TimeStamp를 파일명 앞부분에 포함할지 여부
           <br>
           ex) "rac_basic_sample_project.glb" 또는 "261204_172240_613 rac_basic_sample_project.glb" 
- bToMSSQL
           <br>Parameter 속성정보를 MSSQL DB에 저장할지 여부 
- bToSqlite
           <br>Parameter 속성정보를 Sqlite DB애 저장할지 여부
- bExportModelDataToSQL
           <br>bToSqlite 가 true 일때만 적용되며 INSERT SQL 문을 sql 파일로 저장할지 여부
- bExportModelDataToJson
           <br>Element/Parameter 데이터들을 json으로 저장할지 여부.
<br><br>
위 6개 설정만 사용하고 나머지 설정은 건드리지 말자 
<br>

### 1.1.3.2 Output 폴더 
Revit Addin으로 추출한 파일들 저장 
- gltf+bin/glb : Revit 프로젝트 형상정보 저장 
- json : Revit 속성정보 저장 
- sql : Revit 속성정보를 sqlite 저장할 때의 INSERT SQL문 저장

### 1.1.3.3 Log 폴더
Revit Addin 실행 로그 저장 


<br><br>
## 1.2 docker container
### 1.2.1 compose.yaml 파일
WSL2(Windows Subsystem for Linux 2) 사용
<br>도커 컨테이너 2개 : aspnet, mssql2025
```yaml
services:
  webapp:
    image: mcr.microsoft.com/dotnet/aspnet:8.0
    container_name: aspnet
    ports:
      - "${WEB_PORT}:${WEB_PORT}"
    environment:
      - ASPNETCORE_ENVIRONMENT=${ASPNETCORE_ENVIRONMENT}
      - ASPNETCORE_URLS=http://+:${WEB_PORT}
      - ConnectionStrings__DefaultConnection=Server=mssql;Database=${DB_NAME};User Id=${DB_ID};Password=${DB_PASSWORD};TrustServerCertificate=True;
    volumes:
      - "${ASPNET_PUBLISH_DIR}:/app"
      - "${MODELS_DIR}:/app/gltf-models:ro"
    working_dir: /app
    command: ["dotnet", "WebViewer.dll"]
    depends_on:
      - mssql
    networks:
      - app-network

  mssql:
    image: mcr.microsoft.com/mssql/server:2025-latest
    container_name: mssql2025
    ports:
      - "${DB_PORT}:${DB_PORT}"
    environment:
      - ACCEPT_EULA=Y
      - MSSQL_SA_PASSWORD=${DB_PASSWORD}
      - MSSQL_PID=Developer
    volumes:
      - "mssql-data:${DB_DIR}"
    networks:
      - app-network

volumes:
  mssql-data:

networks:
  app-network:
```
웹 포트, DB 연결 문자열, DB ID/PW 등은 .env에 환경변수로 정의

### 1.2.2 DB 엔티티 관계
<br>

![image](./Asset/DB_Entities.png)

<br>

## 1.3 WebViewer
### 1.3.1 사양
- Backend : NET8.0 ASP.NET 
- Frontend : html, js, css, Three.js 

<br>

웹브라우저 주소창에 127.0.0.1:8080 또는 localhost:8080 입력
<br>

### 1.3.2 설명
- gltf(+bin)/glb 파일을 웹브라우저에 드래그 하여 로딩
- 마우스로 객체 선택시 BIM 속성정보 표시

<br>

![image](./Asset/00.webp)  
![image](./Asset/01.webp)  
<br><br><br><br>

## Credits & License
This project is a modified version of [revit-glTF-exporter](https://github.com/EverseDevelopment/revit-glTF-exporter) by EverseDevelopment, originally licensed under the MIT License.
