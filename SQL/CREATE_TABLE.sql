PRAGMA foreign_keys = ON;

-- 1. Autodesk.Revit.DB.StorageType 열거형 목록 
CREATE TABLE IF NOT EXISTS T1_StorageType (
    Id     INTEGER  NOT NULL PRIMARY KEY,           -- 정수형 식별값 
    Value  INTEGER  NOT NULL,
    Name   TEXT     NOT NULL UNIQUE
);

-- 2. Autodesk.Revit.DB.BuiltInParameter 열거형 목록 
CREATE TABLE IF NOT EXISTS T2_BuiltInParameter (
    Id               INTEGER  NOT NULL PRIMARY KEY, -- 정수형 식별값 
    Value            INTEGER  NOT NULL,             -- -1010106  (enum alias 가능성 때문에 UNIQUE는 지정하지 않음)
    InternalName     TEXT     NOT NULL UNIQUE,      -- BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS.ToString()   "ALL_MODEL_INSTANCE_COMMENTS"
    DisplayName      TEXT,                          -- Revit UI에 표시되는 이름 "Comments" (Display Name 또는 User-Visible Name) 
    StDbId           INTEGER,                       -- StorageType ID (0~4) 
    FOREIGN KEY (StDbId)   REFERENCES T1_StorageType(Id)
);

-- 3. Autodesk.Revit.DB.BuiltInCategory 열거형 목록 
CREATE TABLE IF NOT EXISTS T3_BuiltInCategory (
    Id             INTEGER  NOT NULL PRIMARY KEY,   -- 정수형 식별값 
    Value          INTEGER  NOT NULL,               -- -2000011  (enum alias 가능성 때문에 UNIQUE는 지정하지 않음)
    InternalName   TEXT     NOT NULL UNIQUE,        -- BuiltInCategory.OST_Walls.ToString()   "OST_Walls"
    DisplayName    TEXT                             -- Revit UI에 표시되는 이름 "Walls" (Display Name 또는 User-Visible Name) 
);

-- 4. 파일 목록 
CREATE TABLE IF NOT EXISTS T4_File (
    Id        INTEGER  NOT NULL PRIMARY KEY,        -- 정수형 식별값 
    Path      TEXT     NOT NULL UNIQUE,             -- File Path "d:/모델/project1.rvt"
    Name      TEXT     NOT NULL                     -- File Name "project1.rvt"
);

-- 5. 엘리먼트 목록 (FileId를 포함하여 복합 PRIMARY KEY 구성 💡 충돌 방지)
CREATE TABLE IF NOT EXISTS T5_Element (
    Id            INTEGER NOT NULL PRIMARY KEY,     -- 정수형 식별값 
    FileDbId      INTEGER NOT NULL,
    ElementId     INTEGER NOT NULL,                 -- Revit ElementId
    UniqueId      TEXT NOT NULL,
    BicDbId       INTEGER NOT NULL,                 -- BuiltInCategory 값 
    Name          TEXT,
    bboxMinX      TEXT,                             -- Element BoundingBoxXYZ.Min.X
    bboxMinY      TEXT,                             -- Element BoundingBoxXYZ.Min.Y
    bboxMinZ      TEXT,                             -- Element BoundingBoxXYZ.Min.Z
    bboxMaxX      TEXT,                             -- Element BoundingBoxXYZ.Max.X
    bboxMaxY      TEXT,                             -- Element BoundingBoxXYZ.Max.Y
    bboxMaxZ      TEXT,                             -- Element BoundingBoxXYZ.Max.Z
    FOREIGN KEY (FileDbId)      REFERENCES T4_File(Id)  ON DELETE CASCADE,
    FOREIGN KEY (BicDbId)       REFERENCES T3_BuiltInCategory(Id),
    UNIQUE (FileDbId, ElementId)
);

-- 6. 파라미터 값 (불필요한 TypeId 컬럼 및 외래키 제거 💡 중복 해결)
CREATE TABLE IF NOT EXISTS T6_Parameter (
    Id            INTEGER NOT NULL PRIMARY KEY,
    ElementDbId   INTEGER NOT NULL,
    BipDbId       INTEGER NOT NULL,                 -- BuiltInParameter 값 
    Value         TEXT,
    FOREIGN KEY (ElementDbId)  REFERENCES T5_Element(Id)          ON DELETE CASCADE,
    FOREIGN KEY (BipDbId)      REFERENCES T2_BuiltInParameter(Id) ON DELETE CASCADE, 
    UNIQUE (ElementDbId, BipDbId)                   -- UNIQUE는 인덱스 생성 
);

-- 7. 성능 최적화용 인덱스 
CREATE INDEX IF NOT EXISTS IX_Element_UniqueId           ON T5_Element   (UniqueId);
CREATE INDEX IF NOT EXISTS IX_Element_File_UniqueId      ON T5_Element   (FileDbId, UniqueId);
CREATE INDEX IF NOT EXISTS IX_Parameter_BipDbId          ON T6_Parameter (BipDbId);