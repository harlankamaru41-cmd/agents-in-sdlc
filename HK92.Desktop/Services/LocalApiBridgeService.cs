using System.Net;
using System.Text;
using System.Text.Json;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Services;

public sealed class LocalApiBridgeService : IDisposable
{
    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly LessonPlanRepository _lessonPlans;
    private readonly TeacherAssistService _assistService = new();
    private readonly LessonPlanExportService _lessonExportService = new();
    private readonly GoogleDriveSyncService _driveSync = new();
    private readonly int _port;
    private readonly HttpListener _listener = new();
    private CancellationTokenSource? _cts;
    private Task? _listenTask;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public LocalApiBridgeService(
        AcademicRepository academic,
        GradeRepository grades,
        LessonPlanRepository? lessonPlans = null,
        int port = 5092)
    {
        _academic = academic;
        _grades = grades;
        _lessonPlans = lessonPlans ?? new LessonPlanRepository(new Database());
        _port = port;
        _listener.Prefixes.Add($"http://localhost:{_port}/");
        _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
    }

    public void Start()
    {
        if (_listener.IsListening) return;

        _cts = new CancellationTokenSource();
        _listener.Start();
        _listenTask = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    private async Task ListenLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && _listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                break;
            }

            _ = Task.Run(() => HandleRequestAsync(context), token);
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context)
    {
        var response = context.Response;
        response.Headers.Add("Access-Control-Allow-Origin", "*");
        response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
        response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

        string method = context.Request.HttpMethod.ToUpperInvariant();
        if (method == "OPTIONS")
        {
            response.StatusCode = 204;
            response.Close();
            return;
        }

        string path = context.Request.Url?.AbsolutePath.TrimEnd('/').ToLowerInvariant() ?? string.Empty;

        try
        {
            if (method == "GET" && path == "/api/health")
            {
                var activePeriod = _academic.GetActivePeriod();
                await WriteJsonAsync(response, 200, new
                {
                    status = "OK",
                    service = "HK92.Desktop Local Bridge API",
                    port = _port,
                    active_period = activePeriod is null ? null : new
                    {
                        id = activePeriod.Id,
                        academic_year = activePeriod.AcademicYear,
                        semester = activePeriod.Semester
                    }
                }).ConfigureAwait(false);
                return;
            }

            if (method == "GET" && path == "/api/metadata")
            {
                var activePeriod = _academic.GetActivePeriod();
                var classrooms = _academic.GetClassrooms().Select(c => new { id = c.Id, name = c.Name });
                var subjects = _academic.GetSubjects().Select(s => new { id = s.Id, name = s.Name });

                await WriteJsonAsync(response, 200, new
                {
                    active_period = activePeriod is null ? null : new
                    {
                        id = activePeriod.Id,
                        academic_year = activePeriod.AcademicYear,
                        semester = activePeriod.Semester
                    },
                    classrooms,
                    subjects
                }).ConfigureAwait(false);
                return;
            }

            if (method == "GET" && path == "/api/grades/export-preview")
            {
                var query = context.Request.QueryString;

                int? periodId = int.TryParse(query["periodId"], out var parsedPeriodId)
                    ? parsedPeriodId
                    : _academic.GetActivePeriod()?.Id;

                if (periodId is null)
                {
                    await WriteJsonAsync(response, 400, new { error = "Periode akademik aktif belum diatur di HK92." }).ConfigureAwait(false);
                    return;
                }

                int? classroomId = int.TryParse(query["classroomId"], out var parsedClassId) ? parsedClassId : null;
                if (classroomId is null && !string.IsNullOrWhiteSpace(query["classroom"]))
                {
                    string clsName = query["classroom"]!.Trim();
                    classroomId = ResolveClassroomId(clsName);
                }

                int? subjectId = int.TryParse(query["subjectId"], out var parsedSubjId) ? parsedSubjId : null;
                if (subjectId is null && !string.IsNullOrWhiteSpace(query["subject"]))
                {
                    string subjName = query["subject"]!.Trim();
                    subjectId = _academic.GetSubjects()
                        .FirstOrDefault(s => string.Equals(s.Name.Trim(), subjName, StringComparison.OrdinalIgnoreCase))?.Id;
                }

                if (classroomId is null || subjectId is null)
                {
                    await WriteJsonAsync(response, 400, new
                    {
                        error = "Parameter kelas dan mata pelajaran wajib diisi dan cocok dengan data HK92.",
                        hint = "Cek daftar valid di /api/metadata."
                    }).ConfigureAwait(false);
                    return;
                }

                var payload = _grades.BuildN8nSyncPayload(periodId.Value, classroomId.Value, subjectId.Value);
                var directScores = ReadDirectReportScores(periodId.Value, classroomId.Value, subjectId.Value);

                await WriteJsonAsync(response, 200, new
                {
                    source_priority = "DirectReportGrades (Menu Input Nilai Rapor Langsung)",
                    direct_report_entries = directScores,
                    recap_payload = payload
                }).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/api/grades/synthesize-daily")
            {
                using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding ?? Encoding.UTF8);
                string body = await reader.ReadToEndAsync().ConfigureAwait(false);

                string? classroomParam = null;
                string? subjectParam = null;
                int? classroomId = null;
                int? subjectId = null;
                int? periodId = _academic.GetActivePeriod()?.Id;
                int? year = null;
                int? month = null;

                if (!string.IsNullOrWhiteSpace(body))
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("classroom", out var cProp) && cProp.ValueKind == JsonValueKind.String)
                        classroomParam = cProp.GetString();
                    if (root.TryGetProperty("subject", out var sProp) && sProp.ValueKind == JsonValueKind.String)
                        subjectParam = sProp.GetString();
                    if (root.TryGetProperty("classroomId", out var cidProp) && cidProp.ValueKind == JsonValueKind.Number)
                        classroomId = cidProp.GetInt32();
                    if (root.TryGetProperty("subjectId", out var sidProp) && sidProp.ValueKind == JsonValueKind.Number)
                        subjectId = sidProp.GetInt32();
                    if (root.TryGetProperty("periodId", out var pidProp) && pidProp.ValueKind == JsonValueKind.Number)
                        periodId = pidProp.GetInt32();
                    if (root.TryGetProperty("year", out var yProp) && yProp.ValueKind == JsonValueKind.Number)
                        year = yProp.GetInt32();
                    if (root.TryGetProperty("month", out var mProp) && mProp.ValueKind == JsonValueKind.Number)
                        month = mProp.GetInt32();
                }

                if (periodId is null)
                {
                    await WriteJsonAsync(response, 400, new { error = "Periode akademik aktif belum diatur di HK92." }).ConfigureAwait(false);
                    return;
                }

                if (classroomId is null && !string.IsNullOrWhiteSpace(classroomParam))
                    classroomId = ResolveClassroomId(classroomParam.Trim());

                if (subjectId is null && !string.IsNullOrWhiteSpace(subjectParam))
                {
                    string subjName = subjectParam.Trim();
                    subjectId = _academic.GetSubjects()
                        .FirstOrDefault(s => string.Equals(s.Name.Trim(), subjName, StringComparison.OrdinalIgnoreCase))?.Id;
                }

                if (classroomId is null || subjectId is null)
                {
                    await WriteJsonAsync(response, 400, new
                    {
                        error = "Parameter classroom dan subject wajib valid.",
                        received_classroom = classroomParam,
                        received_subject = subjectParam
                    }).ConfigureAwait(false);
                    return;
                }

                var summary = _grades.SynthesizeAndSaveDailyScoresFromReport(
                    periodId.Value,
                    classroomId.Value,
                    subjectId.Value,
                    year,
                    month);

                await WriteJsonAsync(response, 200, new
                {
                    status = "SUCCESS",
                    message = $"Berhasil mensintesis dan menyimpan nilai harian otomatis untuk {summary.ProcessedStudents} siswa berdasarkan nilai rapor.",
                    summary
                }).ConfigureAwait(false);
                return;
            }

                        if (method == "POST" && path == "/api/lesson-plan/generate")
            {
                await HandleGenerateLessonPlanAsync(context, response).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/api/cloud/backup")
            {
                var result = await _driveSync.BackupDatabaseAsync().ConfigureAwait(false);
                await WriteJsonAsync(response, result.Success ? 200 : 400, new
                {
                    status = result.Success ? "SUCCESS" : "FAILED",
                    message = result.Message,
                    web_view_link = result.WebViewLink
                }).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && path == "/api/cloud/upload")
            {
                using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding ?? Encoding.UTF8);
                string body = await reader.ReadToEndAsync().ConfigureAwait(false);
                string? filePath = null;
                string? cloudName = null;

                if (!string.IsNullOrWhiteSpace(body))
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("filePath", out var fpProp) && fpProp.ValueKind == JsonValueKind.String)
                        filePath = fpProp.GetString();
                    if (root.TryGetProperty("cloudName", out var cnProp) && cnProp.ValueKind == JsonValueKind.String)
                        cloudName = cnProp.GetString();
                }

                if (string.IsNullOrWhiteSpace(filePath))
                {
                    await WriteJsonAsync(response, 400, new { error = "Parameter 'filePath' wajib diisi." }).ConfigureAwait(false);
                    return;
                }

                var result = await _driveSync.UploadFileAsync(filePath, cloudName).ConfigureAwait(false);
                await WriteJsonAsync(response, result.Success ? 200 : 400, new
                {
                    status = result.Success ? "SUCCESS" : "FAILED",
                    message = result.Message,
                    file_id = result.FileId,
                    web_view_link = result.WebViewLink
                }).ConfigureAwait(false);
                return;
            }

            await WriteJsonAsync(response, 404, new
            {
                error = "Endpoint tidak ditemukan.",
                available_endpoints = new[]
                {
                    "GET /api/health",
                    "GET /api/metadata",
                    "GET /api/grades/export-preview?classroom={NamaKelas}&subject={NamaMapel}",
                    "POST /api/grades/synthesize-daily",
                    "POST /api/lesson-plan/generate", "POST /api/cloud/backup", "POST /api/cloud/upload"
                }
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await WriteJsonAsync(response, 500, new { error = ex.Message }).ConfigureAwait(false);
        }
    }

    private async Task HandleGenerateLessonPlanAsync(HttpListenerContext context, HttpListenerResponse response)
    {
        using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding ?? Encoding.UTF8);
        string body = await reader.ReadToEndAsync().ConfigureAwait(false);

        string classroom = "Kelas 4";
        string subject = string.Empty;
        string topic = string.Empty;
        string phase = string.Empty;
        string duration = "2 x 35 menit";
        string objectives = string.Empty;
        string teachingModel = "Problem Based Learning (PBL)";
        string additionalNotes = string.Empty;
        bool exportWord = true;

        if (!string.IsNullOrWhiteSpace(body))
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("classroom", out var cProp) && cProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(cProp.GetString()))
                classroom = cProp.GetString()!.Trim();
            if (root.TryGetProperty("subject", out var sProp) && sProp.ValueKind == JsonValueKind.String)
                subject = sProp.GetString()?.Trim() ?? string.Empty;
            if (root.TryGetProperty("topic", out var tProp) && tProp.ValueKind == JsonValueKind.String)
                topic = tProp.GetString()?.Trim() ?? string.Empty;
            if (root.TryGetProperty("phase", out var pProp) && pProp.ValueKind == JsonValueKind.String)
                phase = pProp.GetString()?.Trim() ?? string.Empty;
            if (root.TryGetProperty("jp", out var jpProp) && jpProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(jpProp.GetString()))
                duration = jpProp.GetString()!.Trim();
            if (root.TryGetProperty("duration", out var dProp) && dProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(dProp.GetString()))
                duration = dProp.GetString()!.Trim();
            if (root.TryGetProperty("objectives", out var oProp) && oProp.ValueKind == JsonValueKind.String)
                objectives = oProp.GetString()?.Trim() ?? string.Empty;
            if (root.TryGetProperty("teachingModel", out var tmProp) && tmProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(tmProp.GetString()))
                teachingModel = tmProp.GetString()!.Trim();
            if (root.TryGetProperty("notes", out var nProp) && nProp.ValueKind == JsonValueKind.String)
                additionalNotes = nProp.GetString()?.Trim() ?? string.Empty;
            if (root.TryGetProperty("exportWord", out var ewProp) && (ewProp.ValueKind == JsonValueKind.True || ewProp.ValueKind == JsonValueKind.False))
                exportWord = ewProp.GetBoolean();
        }

        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(topic))
        {
            await WriteJsonAsync(response, 400, new
            {
                error = "Parameter 'subject' (mata pelajaran) dan 'topic' (materi pokok) wajib diisi."
            }).ConfigureAwait(false);
            return;
        }

        if (string.IsNullOrWhiteSpace(phase))
        {
            phase = InferPhaseFromClassroom(classroom);
        }

        string apiKey = _lessonPlans.GetGeminiApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            await WriteJsonAsync(response, 400, new
            {
                error = "API Key Gemini di menu Teacher Assist AI HK92 belum diisi. Silakan atur API Key di aplikasi HK92 terlebih dahulu."
            }).ConfigureAwait(false);
            return;
        }

        var school = _academic.GetSchoolProfile();
        var period = _academic.GetActivePeriod();

        var draftRequest = new LessonPlanDraftRequest(
            School: school,
            Period: period,
            ClassroomName: classroom,
            SubjectName: subject,
            Phase: phase,
            Topic: topic,
            Duration: duration,
            LearningObjectives: objectives,
            TeachingModel: teachingModel,
            AdditionalNotes: additionalNotes);

        string generatedMarkdown = await _assistService.GenerateWithGeminiAsync(apiKey, draftRequest).ConfigureAwait(false);

        var record = new LessonPlanRecord(
            Id: 0,
            AcademicPeriodId: period?.Id,
            ClassroomName: classroom,
            SubjectName: subject,
            Phase: phase,
            Topic: topic,
            Duration: duration,
            LearningObjectives: objectives,
            ContentMarkdown: generatedMarkdown,
            CreatedAt: string.Empty,
            UpdatedAt: string.Empty);

        int savedId = _lessonPlans.Save(record);
        var savedRecord = record with { Id = savedId };

        string? exportedFilePath = null;
        if (exportWord)
        {
            string outputDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "HK92_Modul_Ajar");
            Directory.CreateDirectory(outputDir);

            string safeSubj = SanitizeFileName(subject);
            string safeTopic = SanitizeFileName(topic);
            string fileName = $"Modul_Ajar_{safeSubj}_{safeTopic}_{DateTime.Now:yyyyMMdd_HHmm}.docx";
            exportedFilePath = Path.Combine(outputDir, fileName);

            _lessonExportService.ExportToDocx(exportedFilePath, savedRecord, school);
        }

        await WriteJsonAsync(response, 200, new
        {
            status = "SUCCESS",
            message = $"Modul Ajar {subject} ({classroom}) materi '{topic}' berhasil dibuat, disimpan ke arsip HK92, dan diekspor ke Word.",
            lesson_plan_id = savedId,
            classroom,
            subject,
            phase,
            topic,
            duration,
            exported_word_path = exportedFilePath
        }).ConfigureAwait(false);
    }

    private static string InferPhaseFromClassroom(string classroom)
    {
        string digits = new string(classroom.Where(char.IsDigit).ToArray());
        return digits switch
        {
            "1" or "2" => "Fase A (Kelas 1–2)",
            "3" or "4" => "Fase B (Kelas 3–4)",
            "5" or "6" => "Fase C (Kelas 5–6)",
            _ => "Fase B (Kelas 3–4)"
        };
    }

    private static string SanitizeFileName(string raw)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(raw.Trim().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return cleaned.Replace(' ', '_');
    }

    private int? ResolveClassroomId(string input)
    {
        var classrooms = _academic.GetClassrooms();
        var exact = classrooms.FirstOrDefault(c => string.Equals(c.Name.Trim(), input, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact.Id;

        string digits = new string(input.Where(char.IsDigit).ToArray());
        if (!string.IsNullOrEmpty(digits))
        {
            var byDigit = classrooms.FirstOrDefault(c => new string(c.Name.Where(char.IsDigit).ToArray()) == digits);
            if (byDigit != null) return byDigit.Id;
        }
        return null;
    }

    private static List<object> ReadDirectReportScores(int periodId, int classroomId, int subjectId)
    {
        var result = new List<object>();
        string dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HK92",
            "hk92.db");

        if (!File.Exists(dbPath)) return result;

        using var conn = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly;");
        conn.Open();

        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name='DirectReportGrades' LIMIT 1;";
        if (checkCmd.ExecuteScalar() is null) return result;

        string clsName = "", subjName = "", acadYear = "", semester = "";
        using (var metaCmd = conn.CreateCommand())
        {
            metaCmd.CommandText = """
                SELECT
                    (SELECT Name FROM Classrooms WHERE Id = @cid LIMIT 1),
                    (SELECT Name FROM Subjects WHERE Id = @sid LIMIT 1),
                    (SELECT AcademicYear FROM AcademicPeriods WHERE Id = @pid LIMIT 1),
                    (SELECT Semester FROM AcademicPeriods WHERE Id = @pid LIMIT 1);
                """;
            metaCmd.Parameters.AddWithValue("@cid", classroomId);
            metaCmd.Parameters.AddWithValue("@sid", subjectId);
            metaCmd.Parameters.AddWithValue("@pid", periodId);
            using var mr = metaCmd.ExecuteReader();
            if (mr.Read())
            {
                clsName = mr.IsDBNull(0) ? "" : mr.GetString(0).Trim();
                subjName = mr.IsDBNull(1) ? "" : mr.GetString(1).Trim();
                acadYear = mr.IsDBNull(2) ? "" : mr.GetString(2).Trim();
                semester = mr.IsDBNull(3) ? "" : mr.GetString(3).Trim();
            }
        }

        string digits = new string(clsName.Where(char.IsDigit).ToArray());
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT StudentLocalId, StudentName, FinalScore, Predicate
            FROM DirectReportGrades
            WHERE LOWER(TRIM(SubjectName)) = LOWER(TRIM(@subj))
              AND LOWER(TRIM(AcademicYear)) = LOWER(TRIM(@year))
              AND LOWER(TRIM(Semester)) = LOWER(TRIM(@sem))
              AND (
                  LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                  OR (@digits <> '' AND LOWER(TRIM(ClassroomName)) = LOWER('kelas ' || @digits))
                  OR (@digits <> '' AND TRIM(ClassroomName) = @digits)
              )
            ORDER BY StudentName;
            """;
        cmd.Parameters.AddWithValue("@subj", subjName);
        cmd.Parameters.AddWithValue("@year", acadYear);
        cmd.Parameters.AddWithValue("@sem", semester);
        cmd.Parameters.AddWithValue("@cls", clsName);
        cmd.Parameters.AddWithValue("@digits", digits);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new
            {
                student_id = reader.GetInt32(0),
                student_name = reader.IsDBNull(1) ? "" : reader.GetString(1),
                direct_report_score = reader.IsDBNull(2) ? (double?)null : reader.GetDouble(2),
                predicate = reader.IsDBNull(3) ? "-" : reader.GetString(3)
            });
        }
        return result;
    }

    private static async Task WriteJsonAsync(HttpListenerResponse response, int statusCode, object data)
    {
        string json = JsonSerializer.Serialize(data, JsonOptions);
        byte[] buffer = Encoding.UTF8.GetBytes(json);
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = buffer.Length;
        await response.OutputStream.WriteAsync(buffer).ConfigureAwait(false);
        response.Close();
    }

    public void Dispose()
    {
        try
        {
            _cts?.Cancel();
            if (_listener.IsListening)
                _listener.Stop();
            _listener.Close();
        }
        catch
        {
        }
        finally
        {
            _cts?.Dispose();
        }
    }
}
