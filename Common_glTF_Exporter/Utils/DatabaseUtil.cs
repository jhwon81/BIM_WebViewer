
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Runtime.CompilerServices;
using Common_glTF_Exporter.Utils;
using Microsoft.Data.Sqlite;

namespace Revit_glTF_Exporter
{
    public static class DatabaseUtil
    {
        static string path = SettingsConfig.GetValue("path");
        static string dir = Path.GetDirectoryName(path);
        static string filenameNoExt = Path.GetFileName(path);
        static string filename = $"{filenameNoExt}.db";
        static string dbpath = Path.Combine(dir, filename);
        static string connectionString = $"Data Source = {dbpath}";
        static string tableName = "ElementParameters";

        // Dictionary에 담아서 sqlite에 저장 
        public static void InsertToSqlite(Dictionary<string, string> dict)
        {
            if (dict == null || dict.Count == 0)
                return;
            try
            {
                using (var connection = new SqliteConnection(connectionString))
                {
                    connection.Open();

                    // 1. 대용량 처리를 위해 트랜잭션 시작 (대폭적인 성능 향상 및 메모리 안정성)
                    using (var transaction = connection.BeginTransaction())
                    {
                        // 2. SQL 쿼리 준비 (Upsert 구조: 키가 이미 존재하면 값을 업데이트, 없으면 삽입)
                        string query = $@"
                    CREATE TABLE IF NOT EXISTS {tableName} (
                        KeyColumn TEXT PRIMARY KEY,
                        ValueColumn TEXT
                    );

                    INSERT INTO {tableName} (KeyColumn, ValueColumn) 
                    VALUES (@Key, @Value)
                    ON CONFLICT(KeyColumn) DO UPDATE SET ValueColumn = @Value;";

                        using (SqliteCommand command = new SqliteCommand(query, connection, transaction))
                        {
                            // 매 루프마다 Parameter 객체를 새로 만들면 LOH/GC 부하가 생기므로 틀을 미리 만들어두고 값만 교체하는 방식을 사용 
                            SqliteParameter keyParam = new SqliteParameter("@Key", SqliteType.Text);
                            SqliteParameter valueParam = new SqliteParameter("@Value", SqliteType.Text);
                            SqliteParameter paramKey = command.Parameters.Add(keyParam);
                            SqliteParameter paramVal = command.Parameters.Add(valueParam);

                            // 데이터 순회하며 바인딩 후 실행 
                            int rowIndex;
                            foreach (var kvp in dict)
                            {
                                // 기존 매개변수의 '값'만 변경하므로 추가적인 메모리 할당이 최소화됩니다.
                                keyParam.Value = kvp.Key;
                                valueParam.Value = kvp.Value ?? (object)DBNull.Value; // Null 방어 코드

                                rowIndex = command.ExecuteNonQuery();
                            }
                        }

                        // 5. 모든 데이터가 정상적으로 실행되면 디스크에 최종 기록
                        transaction.Commit();
                    }
                }
            }
            catch (Exception ex)
            {
                ExportLog.WriteException(ex);
            }

        }
    }
}
