SELECT 
    e.UniqueId       AS [레빗 고유ID],
    e.ElementName    AS [객체 이름],
    e.CategoryName   AS [카테고리],
    p.ParamName      AS [파라미터 이름],
    ep.ParamValue    AS [설정된 값],
    p.StorageType    AS [데이터 타입]
FROM 
    ElementParameters ep
-- 1. 값 테이블의 ElementId와 객체 마스터 테이블을 결합 (UniqueId, 객체명 획득)
INNER JOIN Elements e 
    ON ep.ElementId = e.ElementId
-- 2. 값 테이블의 ParamKey와 파라미터 정의 테이블을 결합 (실제 파라미터 이름 획득)
INNER JOIN ParameterDefinitions p 
    ON ep.ParamKey = p.ParamKey;
-- 3. 스토리지 타입명 
INNER JOIN StorageTypes s 
    ON ep.StorageType = s.TypeName;