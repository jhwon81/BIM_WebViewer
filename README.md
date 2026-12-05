# BIM_WebViewer
<<<<<<< HEAD
### revit 프로젝트 형상정보를 저장한 gltf/glb 파일을 웹뷰어에 로딩하고 사용자가 선택한 객체의 BIM 속성정보를 표시한다
![image](./Asset/00.webp)  
![image](./Asset/01.webp)  

<br><br><br><br>

## 1. 구조
### - Revit Addin, Docker Container(WSL2), Web Viewer 로 구성된다 
![image](./Asset/02.png)  

<br><br>

### 1.1 Revit Addin
- rvt 파일들이 있는 폴더를 지정하면 일괄적으로 gltf/glb 으로 저장 
#### 1.1.1 revit-glTF-exporter 오픈소스 수정 
https://github.com/EverseDevelopment/revit-glTF-exporter
- 위 오픈소스는 

#### 1.1.2 실행폴더
C:\Users\[사용자계정]\AppData\Roaming\Autodesk\ApplicationPlugins\RevitExporter.bundle

#### 1.1.3 데이터폴더
C:\Users\[사용자계정]\AppData\Local\RevitExporter

Revit 설치폴더 C:\Program Files\Autodesk\Revit 2023\Samples 에 있는 rvt 프로젝트 파일 13개를 Input 폴더에 복사하여 테스트함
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
- bToMSSQL
           <br>Parameter 속성정보를 MSSQL DB에 저장할지 여부 
- bToSqlite
           <br>Parameter 속성정보를 Sqlite DB애 저장할지 여부
- bExportModelDataToSQL
           <br>bToSqlite 가 true 일때만 적용되며 INSERT SQL 문을 sql 파일로 저장할지 여부
- bExportModelDataToJson
           <br>Element/Parameter 데이터들을 json으로 저장할지 여부.
<br><br>
그외 나머지 설정값들은 그대로 둔다
<br>


<br><br><br><br>
### 1.2 docker container
### 1.3 WebViewer

<br><br><br><br>
=======

## 구조
![image](./Asset/02.png)  

>>>>>>> 9c89db3b7205d6379f1c9de04a85423bab458d6b
## 웹뷰어
![image](./Asset/00.webp)  
![image](./Asset/01.webp)  





This addin allow you can export glTF out of Revit</h3>
<br/>

If you appreciate the work put into this free add-in, please give a review on the Autodesk AppStore. 

## Getting Started

1. Go to a 3D View

2. Hide the elements you dont want to exporter

3. Select the properties to export

4. Hit export button

 
You are done! 

## Current Version
glTF exporter is currently built against Revit 2023 only


## Credits & License
This project is a modified version of [revit-glTF-exporter](https://github.com/EverseDevelopment/revit-glTF-exporter) by EverseDevelopment, originally licensed under the MIT License.
