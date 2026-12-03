using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Data;

public sealed class DapodikSyncRepository
{
    private readonly string _dbPath;

    public DapodikSyncRepository() : this(ResolveDefaultDatabasePath()) { }

    public DapodikSyncRepository(string dbPath)
    {
        _dbPath = dbPath;
        EnsureDapodikSchema();
    }

    private static string ResolveDefaultDatabasePath()
    {
        string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HK92");
        Directory.CreateDirectory(appDataDir);
        return Path.Combine(appDataDir, "hk92.db");
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection($"Data Source={_dbPath};Foreign Keys=True");
        conn.Open();
        return conn;
    }

    public void EnsureDapodikSchema()
    {
        using var conn = OpenConnection();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS DapodikConnectionSettings (
                    Id INTEGER PRIMARY KEY CHECK (Id = 1),
                    BaseUrl TEXT NOT NULL DEFAULT 'http://localhost:5774',
                    Npsn TEXT NOT NULL DEFAULT '',
                    WebServiceToken TEXT NOT NULL DEFAULT '',
                    SemesterId TEXT NOT NULL DEFAULT '20261',
                    LastTestedAt TEXT NOT NULL DEFAULT '',
                    LastStatusMessage TEXT NOT NULL DEFAULT 'Belum diuji'
                );

                CREATE TABLE IF NOT EXISTS DapodikSyncLogs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp TEXT NOT NULL,
                    Direction TEXT NOT NULL,
                    Summary TEXT NOT NULL,
                    IsSuccess INTEGER NOT NULL DEFAULT 1
                );
                """;
            cmd.ExecuteNonQuery();
        }

        EnsureColumnIfTableExists(conn, "SchoolProfile", "DapodikSchoolId", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "SchoolProfile", "Npsn", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "SchoolProfile", "TeacherPtkId", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "SchoolProfile", "PrincipalPtkId", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "Classrooms", "DapodikRombelId", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "Subjects", "DapodikMataPelajaranId", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "Students", "DapodikPesertaDidikId", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "Students", "DapodikRegistrasiId", "TEXT NOT NULL DEFAULT ''");
        EnsureColumnIfTableExists(conn, "Students", "DapodikAnggotaRombelId", "TEXT NOT NULL DEFAULT ''");
    }

    private static bool TableExists(SqliteConnection conn, string tableName)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name = @t;";
        cmd.Parameters.AddWithValue("@t", tableName);
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    private static void EnsureColumnIfTableExists(SqliteConnection conn, string tableName, string columnName, string definition)
    {
        if (!TableExists(conn, tableName)) return;
        using var infoCmd = conn.CreateCommand();
        infoCmd.CommandText = $"PRAGMA table_info({tableName});";
        using var r = infoCmd.ExecuteReader();
        while (r.Read())
        {
            if (string.Equals(r.IsDBNull(1) ? "" : r.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                return;
        }
        r.Close();
        using var alterCmd = conn.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {definition};";
        alterCmd.ExecuteNonQuery();
    }

    public string CreateDatabaseBackup()
    {
        if (!File.Exists(_dbPath)) return string.Empty;
        string backupDir = Path.Combine(Path.GetDirectoryName(_dbPath)!, "Backups");
        Directory.CreateDirectory(backupDir);
        string backupPath = Path.Combine(backupDir, $"backup_hk92_{DateTime.Now:yyyyMMdd_HHmmss}.db");
        File.Copy(_dbPath, backupPath, overwrite: true);
        return backupPath;
    }

    public DapodikConnectionConfig LoadConfig()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT BaseUrl, Npsn, WebServiceToken, SemesterId, LastTestedAt, LastStatusMessage FROM DapodikConnectionSettings WHERE Id = 1 LIMIT 1;";
        using var r = cmd.ExecuteReader();
        if (r.Read())
        {
            return new DapodikConnectionConfig
            {
                BaseUrl = r.IsDBNull(0) ? "http://localhost:5774" : r.GetString(0),
                Npsn = r.IsDBNull(1) ? "" : r.GetString(1),
                WebServiceToken = r.IsDBNull(2) ? "" : r.GetString(2),
                SemesterId = r.IsDBNull(3) ? "20261" : r.GetString(3),
                LastTestedAt = r.IsDBNull(4) ? "" : r.GetString(4),
                LastStatusMessage = r.IsDBNull(5) ? "Belum diuji" : r.GetString(5)
            };
        }
        return new DapodikConnectionConfig();
    }

    public void SaveConfig(DapodikConnectionConfig config)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO DapodikConnectionSettings (Id, BaseUrl, Npsn, WebServiceToken, SemesterId, LastTestedAt, LastStatusMessage)
            VALUES (1, @url, @npsn, @token, @sem, @tested, @msg)
            ON CONFLICT(Id) DO UPDATE SET
                BaseUrl = excluded.BaseUrl, Npsn = excluded.Npsn, WebServiceToken = excluded.WebServiceToken,
                SemesterId = excluded.SemesterId, LastTestedAt = excluded.LastTestedAt, LastStatusMessage = excluded.LastStatusMessage;
            """;
        cmd.Parameters.AddWithValue("@url", string.IsNullOrWhiteSpace(config.BaseUrl) ? "http://localhost:5774" : config.BaseUrl.Trim());
        cmd.Parameters.AddWithValue("@npsn", config.Npsn?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("@token", config.WebServiceToken?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("@sem", string.IsNullOrWhiteSpace(config.SemesterId) ? "20261" : config.SemesterId.Trim());
        cmd.Parameters.AddWithValue("@tested", config.LastTestedAt ?? string.Empty);
        cmd.Parameters.AddWithValue("@msg", config.LastStatusMessage ?? string.Empty);
        cmd.ExecuteNonQuery();
    }

    public void AppendSyncLog(string direction, string summary, bool isSuccess)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO DapodikSyncLogs (Timestamp, Direction, Summary, IsSuccess) VALUES (@ts, @dir, @sum, @ok);";
        cmd.Parameters.AddWithValue("@ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@dir", direction);
        cmd.Parameters.AddWithValue("@sum", summary);
        cmd.Parameters.AddWithValue("@ok", isSuccess ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    public List<DapodikSyncLogEntry> GetRecentLogs(int limit = 25)
    {
        var list = new List<DapodikSyncLogEntry>();
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Timestamp, Direction, Summary, IsSuccess FROM DapodikSyncLogs ORDER BY Id DESC LIMIT @lim;";
        cmd.Parameters.AddWithValue("@lim", limit);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new DapodikSyncLogEntry
            {
                Id = r.GetInt32(0),
                Timestamp = r.GetString(1),
                Direction = r.GetString(2),
                Summary = r.GetString(3),
                IsSuccess = r.GetInt32(4) == 1
            });
        }
        return list;
    }

    public (int UpsertedClassrooms, int UpsertedStudents) ApplyMasterPullFromDapodik(
        DapodikSekolahDto? school,
        IReadOnlyList<DapodikGtkDto> gtks,
        IReadOnlyList<DapodikRombelDto> rombels,
        IReadOnlyList<DapodikPesertaDidikDto> students)
    {
        CreateDatabaseBackup();
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        if (school is not null && TableExists(conn, "SchoolProfile"))
        {
            var principal = gtks.FirstOrDefault(g => g.JenisPtk.Contains("Kepala Sekolah", StringComparison.OrdinalIgnoreCase));
            string fullAddress = string.Join(", ", new[] { school.AlamatJalan, school.DesaKelurahan, school.Kecamatan }.Where(s => !string.IsNullOrWhiteSpace(s)));

            using var sCmd = conn.CreateCommand();
            sCmd.Transaction = tx;
            sCmd.CommandText = """
                INSERT INTO SchoolProfile (Id, SchoolName, Address, PrincipalName, PrincipalNip, DapodikSchoolId, Npsn, PrincipalPtkId)
                VALUES (1, @sn, @addr, @pn, @pnip, @sid, @npsn, @pptk)
                ON CONFLICT(Id) DO UPDATE SET
                    SchoolName = CASE WHEN excluded.SchoolName <> '' THEN excluded.SchoolName ELSE SchoolProfile.SchoolName END,
                    Address = CASE WHEN excluded.Address <> '' THEN excluded.Address ELSE SchoolProfile.Address END,
                    PrincipalName = CASE WHEN excluded.PrincipalName <> '' THEN excluded.PrincipalName ELSE SchoolProfile.PrincipalName END,
                    PrincipalNip = CASE WHEN excluded.PrincipalNip <> '' THEN excluded.PrincipalNip ELSE SchoolProfile.PrincipalNip END,
                    DapodikSchoolId = excluded.DapodikSchoolId, Npsn = excluded.Npsn,
                    PrincipalPtkId = CASE WHEN excluded.PrincipalPtkId <> '' THEN excluded.PrincipalPtkId ELSE SchoolProfile.PrincipalPtkId END;
                """;
            sCmd.Parameters.AddWithValue("@sn", school.Nama ?? string.Empty);
            sCmd.Parameters.AddWithValue("@addr", fullAddress);
            sCmd.Parameters.AddWithValue("@pn", principal?.Nama ?? string.Empty);
            sCmd.Parameters.AddWithValue("@pnip", principal?.Nip ?? string.Empty);
            sCmd.Parameters.AddWithValue("@sid", school.SekolahId ?? string.Empty);
            sCmd.Parameters.AddWithValue("@npsn", school.Npsn ?? string.Empty);
            sCmd.Parameters.AddWithValue("@pptk", principal?.PtkId ?? string.Empty);
            sCmd.ExecuteNonQuery();
        }

        int classCount = 0;
        var rombelIdToLocalClassId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (TableExists(conn, "Classrooms"))
        {
            foreach (var rmb in rombels)
            {
                if (string.IsNullOrWhiteSpace(rmb.Nama)) continue;
                string normalizedClass = NormalizeSdClassroomName(rmb.Nama);
                using var cCmd = conn.CreateCommand();
                cCmd.Transaction = tx;
                cCmd.CommandText = "INSERT INTO Classrooms (Name, IsActive, DapodikRombelId) VALUES (@name, 1, @rid) ON CONFLICT(Name) DO UPDATE SET IsActive = 1, DapodikRombelId = excluded.DapodikRombelId;";
                cCmd.Parameters.AddWithValue("@name", normalizedClass);
                cCmd.Parameters.AddWithValue("@rid", rmb.RombonganBelajarId ?? string.Empty);
                cCmd.ExecuteNonQuery();
                classCount++;

                using var idCmd = conn.CreateCommand();
                idCmd.Transaction = tx;
                idCmd.CommandText = "SELECT Id FROM Classrooms WHERE Name = @name LIMIT 1;";
                idCmd.Parameters.AddWithValue("@name", normalizedClass);
                var rawId = idCmd.ExecuteScalar();
                if (rawId != null && rawId != DBNull.Value && !string.IsNullOrWhiteSpace(rmb.RombonganBelajarId))
                    rombelIdToLocalClassId[rmb.RombonganBelajarId] = Convert.ToInt32(rawId);
            }
        }

        int? activePeriodId = null;
        if (TableExists(conn, "AcademicPeriods"))
        {
            using var pCmd = conn.CreateCommand();
            pCmd.Transaction = tx;
            pCmd.CommandText = "SELECT Id FROM AcademicPeriods WHERE IsActive = 1 LIMIT 1;";
            var rawP = pCmd.ExecuteScalar();
            if (rawP != null && rawP != DBNull.Value) activePeriodId = Convert.ToInt32(rawP);
        }

        int studentCount = 0;
        if (TableExists(conn, "Students"))
        {
            foreach (var pd in students)
            {
                if (string.IsNullOrWhiteSpace(pd.Nama)) continue;
                string cleanName = Regex.Replace(pd.Nama.Trim(), @"\s{2,}", " ");
                string cleanNisn = pd.Nisn?.Trim() ?? string.Empty;
                string cleanNis = pd.Nipd?.Trim() ?? string.Empty;

                int? existingStudentId = FindExistingStudentId(conn, tx, pd.PesertaDidikId, cleanNisn, cleanName);
                int localStudentId;

                if (existingStudentId.HasValue)
                {
                    localStudentId = existingStudentId.Value;
                    using var uCmd = conn.CreateCommand();
                    uCmd.Transaction = tx;
                    uCmd.CommandText = """
                        UPDATE Students SET FullName = @name,
                            Nisn = CASE WHEN @nisn <> '' THEN @nisn ELSE Nisn END,
                            StudentNumber = CASE WHEN @nis <> '' THEN @nis ELSE StudentNumber END,
                            ParentWhatsApp = CASE WHEN ParentWhatsApp = '' AND @hp <> '' THEN @hp ELSE ParentWhatsApp END,
                            DapodikPesertaDidikId = @pdid, DapodikRegistrasiId = @regid, DapodikAnggotaRombelId = @arid,
                            IsActive = 1, UpdatedAt = datetime('now')
                        WHERE Id = @id;
                        """;
                    uCmd.Parameters.AddWithValue("@name", cleanName);
                    uCmd.Parameters.AddWithValue("@nisn", cleanNisn);
                    uCmd.Parameters.AddWithValue("@nis", cleanNis);
                    uCmd.Parameters.AddWithValue("@hp", pd.NomorHp?.Trim() ?? string.Empty);
                    uCmd.Parameters.AddWithValue("@pdid", pd.PesertaDidikId ?? string.Empty);
                    uCmd.Parameters.AddWithValue("@regid", pd.RegistrasiId ?? string.Empty);
                    uCmd.Parameters.AddWithValue("@arid", pd.AnggotaRombelId ?? string.Empty);
                    uCmd.Parameters.AddWithValue("@id", localStudentId);
                    uCmd.ExecuteNonQuery();
                }
                else
                {
                    using var iCmd = conn.CreateCommand();
                    iCmd.Transaction = tx;
                    iCmd.CommandText = """
                        INSERT INTO Students (FullName, StudentNumber, Nisn, ParentWhatsApp, IsActive, DapodikPesertaDidikId, DapodikRegistrasiId, DapodikAnggotaRombelId)
                        VALUES (@name, NULLIF(@nis, ''), NULLIF(@nisn, ''), @hp, 1, @pdid, @regid, @arid);
                        SELECT last_insert_rowid();
                        """;
                    iCmd.Parameters.AddWithValue("@name", cleanName);
                    iCmd.Parameters.AddWithValue("@nis", cleanNis);
                    iCmd.Parameters.AddWithValue("@nisn", cleanNisn);
                    iCmd.Parameters.AddWithValue("@hp", pd.NomorHp?.Trim() ?? string.Empty);
                    iCmd.Parameters.AddWithValue("@pdid", pd.PesertaDidikId ?? string.Empty);
                    iCmd.Parameters.AddWithValue("@regid", pd.RegistrasiId ?? string.Empty);
                    iCmd.Parameters.AddWithValue("@arid", pd.AnggotaRombelId ?? string.Empty);
                    localStudentId = Convert.ToInt32(iCmd.ExecuteScalar());
                }

                studentCount++;

                if (activePeriodId.HasValue && TableExists(conn, "Enrollments") &&
                    !string.IsNullOrWhiteSpace(pd.RombonganBelajarId) &&
                    rombelIdToLocalClassId.TryGetValue(pd.RombonganBelajarId, out int localClassId))
                {
                    using var eCmd = conn.CreateCommand();
                    eCmd.Transaction = tx;
                    eCmd.CommandText = "INSERT INTO Enrollments (StudentId, ClassroomId, AcademicPeriodId) VALUES (@sid, @cid, @pid) ON CONFLICT(StudentId, AcademicPeriodId) DO UPDATE SET ClassroomId = excluded.ClassroomId;";
                    eCmd.Parameters.AddWithValue("@sid", localStudentId);
                    eCmd.Parameters.AddWithValue("@cid", localClassId);
                    eCmd.Parameters.AddWithValue("@pid", activePeriodId.Value);
                    eCmd.ExecuteNonQuery();
                }
            }
        }

        tx.Commit();
        return (classCount, studentCount);
    }

    private static int? FindExistingStudentId(SqliteConnection conn, SqliteTransaction tx, string? pdId, string nisn, string fullName)
    {
        if (!string.IsNullOrWhiteSpace(pdId))
        {
            using var c1 = conn.CreateCommand();
            c1.Transaction = tx;
            c1.CommandText = "SELECT Id FROM Students WHERE DapodikPesertaDidikId = @pd LIMIT 1;";
            c1.Parameters.AddWithValue("@pd", pdId.Trim());
            var r1 = c1.ExecuteScalar();
            if (r1 != null && r1 != DBNull.Value) return Convert.ToInt32(r1);
        }

        if (!string.IsNullOrWhiteSpace(nisn))
        {
            using var c2 = conn.CreateCommand();
            c2.Transaction = tx;
            c2.CommandText = "SELECT Id FROM Students WHERE Nisn = @nisn LIMIT 1;";
            c2.Parameters.AddWithValue("@nisn", nisn);
            var r2 = c2.ExecuteScalar();
            if (r2 != null && r2 != DBNull.Value) return Convert.ToInt32(r2);
        }

        using var c3 = conn.CreateCommand();
        c3.Transaction = tx;
        c3.CommandText = "SELECT Id FROM Students WHERE LOWER(TRIM(FullName)) = LOWER(TRIM(@name)) LIMIT 1;";
        c3.Parameters.AddWithValue("@name", fullName);
        var r3 = c3.ExecuteScalar();
        return (r3 != null && r3 != DBNull.Value) ? Convert.ToInt32(r3) : null;
    }

    private static string NormalizeSdClassroomName(string rawRombel)
    {
        var m = Regex.Match(rawRombel, @"\b([1-6])\b");
        return m.Success ? m.Groups[1].Value : rawRombel.Trim();
    }

    public List<DapodikGradePushItem> BuildGradePushPreview(string semesterId)
    {
        var list = new List<DapodikGradePushItem>();
        using var conn = OpenConnection();
        if (!TableExists(conn, "DirectReportGrades")) return list;

        var studentMap = new Dictionary<string, (string PdId, string ArId, string Nisn)>(StringComparer.OrdinalIgnoreCase);
        if (TableExists(conn, "Students"))
        {
            using var sCmd = conn.CreateCommand();
            sCmd.CommandText = "SELECT FullName, COALESCE(Nisn, ''), COALESCE(DapodikPesertaDidikId, ''), COALESCE(DapodikAnggotaRombelId, '') FROM Students WHERE IsActive = 1;";
            using var sr = sCmd.ExecuteReader();
            while (sr.Read()) studentMap[sr.GetString(0).Trim()] = (sr.GetString(2), sr.GetString(3), sr.GetString(1));
        }

        var subjectMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (TableExists(conn, "Subjects"))
        {
            using var mCmd = conn.CreateCommand();
            mCmd.CommandText = "SELECT Name, COALESCE(DapodikMataPelajaranId, '') FROM Subjects;";
            using var mr = mCmd.ExecuteReader();
            while (mr.Read()) subjectMap[mr.GetString(0).Trim()] = mr.GetString(1);
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT ClassroomName, StudentName, Nisn, SubjectName, FinalScore, Predicate, CombinedReportDescription FROM DirectReportGrades WHERE FinalScore IS NOT NULL ORDER BY ClassroomName ASC, StudentName ASC, SubjectOrder ASC;";
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            string cls = r.GetString(0).Trim();
            string stName = r.GetString(1).Trim();
            string nisn = r.IsDBNull(2) ? "" : r.GetString(2).Trim();
            string subj = r.GetString(3).Trim();
            decimal score = Convert.ToDecimal(r.GetDouble(4));
            string pred = r.IsDBNull(5) ? "-" : r.GetString(5);
            string desc = r.IsDBNull(6) ? "" : r.GetString(6);

            string pdId = "", arId = "";
            if (studentMap.TryGetValue(stName, out var stMeta))
            {
                pdId = stMeta.PdId;
                arId = stMeta.ArId;
                if (string.IsNullOrEmpty(nisn)) nisn = stMeta.Nisn;
            }
            subjectMap.TryGetValue(subj, out string? mapelId);

            list.Add(new DapodikGradePushItem
            {
                AnggotaRombelId = arId,
                PesertaDidikId = pdId,
                StudentName = stName,
                Nisn = nisn,
                ClassroomName = cls,
                MataPelajaranId = mapelId ?? string.Empty,
                SubjectName = subj,
                SemesterId = semesterId,
                FinalScore = score,
                Predicate = pred,
                CompetencyDescription = desc
            });
        }
        return list;
    }

    public void ExportERaporFallbackExcel(string filePath, IReadOnlyList<DapodikGradePushItem> items)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Impor_eRapor");
        string[] headers = ["No", "Semester_ID", "Kelas", "NISN", "Nama_Peserta_Didik", "Mata_Pelajaran", "Nilai_Akhir", "Predikat", "Deskripsi_Capaian_Kompetensi", "UUID_Peserta_Didik", "UUID_Anggota_Rombel"];
        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#77216F"));
            cell.Style.Font.SetFontColor(XLColor.White);
        }

        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            int r = i + 2;
            ws.Cell(r, 1).Value = i + 1;
            ws.Cell(r, 2).Value = it.SemesterId;
            ws.Cell(r, 3).Value = it.ClassroomName;
            ws.Cell(r, 4).Value = it.Nisn;
            ws.Cell(r, 5).Value = it.StudentName;
            ws.Cell(r, 6).Value = it.SubjectName;
            ws.Cell(r, 7).Value = (double)it.FinalScore;
            ws.Cell(r, 8).Value = it.Predicate;
            ws.Cell(r, 9).Value = it.CompetencyDescription;
            ws.Cell(r, 10).Value = it.PesertaDidikId;
            ws.Cell(r, 11).Value = it.AnggotaRombelId;
        }
        ws.Columns().AdjustToContents();
        ws.Column(9).Width = 55;
        wb.SaveAs(filePath);
    }
}