using System.Text;
using System.Text.Json;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services;

public sealed class TeacherAssistService
{
    private const string PrimaryGeminiModel = "gemini-3.8-flash";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    public string BuildPrompt(LessonPlanDraftRequest request)
    {
        var schoolName = Fallback(request.School.SchoolName, "Sekolah Dasar");
        var teacherName = Fallback(request.School.TeacherName, "Guru Kelas / Mata Pelajaran");
        var teacherNip = Fallback(request.School.TeacherNip, "-");
        var principalName = Fallback(request.School.PrincipalName, "Kepala Sekolah");
        var principalNip = Fallback(request.School.PrincipalNip, "-");
        var academicYear = request.Period?.AcademicYear ?? "2026/2027";
        var semester = request.Period?.Semester ?? "Ganjil";
        var objectives = string.IsNullOrWhiteSpace(request.LearningObjectives)
            ? "(Rumuskan 2–3 Tujuan Pembelajaran yang operasional, terukur, dan sesuai Capaian Pembelajaran SD terbaru)"
            : request.LearningObjectives.Trim();
        var notes = string.IsNullOrWhiteSpace(request.AdditionalNotes)
            ? "Sesuaikan aktivitas dengan karakteristik siswa Sekolah Dasar yang aktif, konkret, dan menyenangkan."
            : request.AdditionalNotes.Trim();

        return $"""
            Anda adalah pakar kurikulum Sekolah Dasar di Indonesia. Susunlah **MODUL AJAR KURIKULUM MERDEKA** yang lengkap, praktis, siap cetak, dan menggunakan bahasa Indonesia yang baku serta mudah dipraktikkan guru di kelas.

            Gunakan data identitas berikut secara persis:
            - Satuan Pendidikan : {schoolName}
            - Alamat Sekolah    : {Fallback(request.School.Address, "-")}
            - Tahun Ajaran      : {academicYear} (Semester {semester})
            - Mata Pelajaran    : {request.SubjectName}
            - Kelas / Fase      : {request.ClassroomName} / {request.Phase}
            - Topik / Materi    : {request.Topic}
            - Alokasi Waktu     : {Fallback(request.Duration, "2 x 35 menit")}
            - Model Pembelajaran: {Fallback(request.TeachingModel, "Problem Based Learning (PBL)")}
            - Nama Penyusun     : {teacherName} (NIP: {teacherNip})
            - Kepala Sekolah    : {principalName} (NIP: {principalNip})
            - Tujuan Pembelajaran: {objectives}
            - Catatan Tambahan  : {notes}

            Susun dokumen dengan struktur rapi berikut (gunakan teks bersih tanpa basa-basi pembuka/penutup):

            MODUL AJAR KURIKULUM MERDEKA
            I. INFORMASI UMUM
            A. Identitas Modul (tampilkan semua identitas di atas dalam format rapi)
            B. Kompetensi Awal
            C. Dimensi Profil Lulusan / Profil Pelajar Pancasila (pilih 3 dimensi paling relevan beserta indikatornya)
            D. Sarana dan Prasarana
            E. Target Peserta Didik & Jumlah Siswa
            F. Pendekatan, Model, dan Metode Pembelajaran

            II. KOMPONEN INTI
            A. Tujuan Pembelajaran (TP)
            B. Pemahaman Bermakna
            C. Pertanyaan Pemantik (3 pertanyaan kontekstual untuk memancing rasa ingin tahu siswa)
            D. Kegiatan Pembelajaran (rinci estimasi menitnya):
               1. Kegiatan Pendahuluan (apersepsi, doa/salam, motivasi, penyampaian tujuan)
               2. Kegiatan Inti (uraikan langkah demi langkah sesuai sintaks {Fallback(request.TeachingModel, "Problem Based Learning")} dengan aktivitas guru dan siswa yang konkret)
               3. Kegiatan Penutup (refleksi bersama, kesimpulan, umpan balik, doa penutup)
            E. Asesmen / Penilaian:
               1. Asesmen Awal (Diagnostik non-kognitif & kognitif singkat)
               2. Asesmen Formatif (Observasi sikap & kinerja kelompok beserta rubrik skala 1–4)
               3. Asesmen Sumatif (5 soal latihan evaluasi beserta kunci jawaban)
            F. Pengayaan dan Remedial

            III. LAMPIRAN
            A. Lembar Kerja Peserta Didik (LKPD) siap pakai (Judul, Tujuan, Petunjuk Kerja, Langkah Kegiatan, dan Pertanyaan Diskusi)
            B. Bahan Bacaan Singkat Guru & Peserta Didik
            C. Glosarium & Daftar Pustaka

            IV. LEMBAR PENGESAHAN
            Mengetahui Kepala {schoolName} ({principalName}, NIP. {principalNip}) dan Guru Kelas/Mata Pelajaran ({teacherName}, NIP. {teacherNip}).
            """;
    }

    public string BuildOfflineTemplate(LessonPlanDraftRequest request)
    {
        var schoolName = Fallback(request.School.SchoolName, "[Nama Sekolah]");
        var teacherName = Fallback(request.School.TeacherName, "[Nama Guru]");
        var teacherNip = Fallback(request.School.TeacherNip, "-");
        var principalName = Fallback(request.School.PrincipalName, "[Nama Kepala Sekolah]");
        var principalNip = Fallback(request.School.PrincipalNip, "-");
        var academicYear = request.Period?.AcademicYear ?? "2026/2027";
        var semester = request.Period?.Semester ?? "Ganjil";
        var duration = Fallback(request.Duration, "2 x 35 menit");
        var model = Fallback(request.TeachingModel, "Problem Based Learning (PBL)");
        var objectives = string.IsNullOrWhiteSpace(request.LearningObjectives)
            ? $"1. Melalui kegiatan pengamatan dan diskusi, peserta didik mampu menjelaskan konsep dasar {request.Topic} dengan benar.\r\n2. Peserta didik mampu menerapkan pemahaman tentang {request.Topic} dalam kegiatan praktik/latihan secara mandiri dan berkelompok."
            : request.LearningObjectives.Trim();

        return $"""
            MODUL AJAR KURIKULUM MERDEKA
            ====================================================================

            I. INFORMASI UMUM
            A. Identitas Modul
            - Satuan Pendidikan : {schoolName}
            - Tahun Ajaran      : {academicYear} / Semester {semester}
            - Mata Pelajaran    : {request.SubjectName}
            - Kelas / Fase      : {request.ClassroomName} / {request.Phase}
            - Materi Pokok      : {request.Topic}
            - Alokasi Waktu     : {duration}
            - Penyusun          : {teacherName} (NIP. {teacherNip})

            B. Kompetensi Awal
            Peserta didik telah mengenal pengalaman sehari-hari yang berkaitan dengan {request.Topic}.

            C. Dimensi Profil Lulusan / Profil Pelajar Pancasila
            1. Bernalar Kritis: Mengajukan pertanyaan dan mengolah informasi terkait {request.Topic}.
            2. Gotong Royong: Bekerja sama menyelesaikan tugas kelompok dengan penuh tanggung jawab.
            3. Mandiri: Menyelesaikan latihan individu secara percaya diri.

            D. Sarana dan Prasarana
            - Buku Guru & Buku Siswa {request.SubjectName} {request.ClassroomName}
            - Papan tulis, spidol, LKPD, dan media konkret di lingkungan kelas.

            E. Model Pembelajaran
            - {model}

            II. KOMPONEN INTI
            A. Tujuan Pembelajaran
            {objectives}

            B. Pemahaman Bermakna
            Memahami {request.Topic} membantu peserta didik memecahkan persoalan sederhana dalam kehidupan sehari-hari.

            C. Pertanyaan Pemantik
            1. Pernahkah kalian menjumpai peristiwa yang berkaitan dengan {request.Topic} di sekitar rumah atau sekolah?
            2. Mengapa kita perlu mempelajari {request.Topic}?

            D. Kegiatan Pembelajaran ({duration})
            1. Kegiatan Pendahuluan (10 Menit)
               - Guru membuka pembelajaran dengan salam, menanyakan kabar, dan mengajak berdoa bersama.
               - Guru mengecek kehadiran siswa dan melakukan apersepsi yang dikaitkan dengan {request.Topic}.
               - Guru menyampaikan tujuan pembelajaran dan garis besar kegiatan hari ini.

            2. Kegiatan Inti (50 Menit — Sintaks {model})
               - Orientasi Masalah: Guru menyajikan situasi/contoh nyata tentang {request.Topic} dan memancing pertanyaan siswa.
               - Pengorganisasian Belajar: Siswa dibagi menjadi beberapa kelompok kecil dan menerima LKPD.
               - Penyelidikan & Diskusi: Siswa berdiskusi, mengamati, dan menyelesaikan permasalahan pada LKPD dengan bimbingan guru.
               - Penyajian Hasil: Perwakilan kelompok mempresentasikan hasil diskusinya di depan kelas.
               - Analisis & Evaluasi: Guru bersama siswa memberikan apresiasi, meluruskan konsep, dan menyimpulkan temuan.

            3. Kegiatan Penutup (10 Menit)
               - Siswa bersama guru menyimpulkan materi {request.Topic} yang telah dipelajari.
               - Guru melakukan refleksi singkat (perasaan siswa dan bagian materi yang paling disukai).
               - Guru menyampaikan informasi pertemuan berikutnya dan menutup dengan doa.

            E. Asesmen / Penilaian
            1. Asesmen Diagnostik: Tanya jawab lisan pada awal pembelajaran.
            2. Asesmen Formatif: Penilaian keaktifan diskusi kelompok dan ketepatan pengerjaan LKPD (Skala 1–4: Perlu Bimbingan, Cukup, Baik, Sangat Baik).
            3. Asesmen Sumatif: Latihan soal tertulis di akhir pembelajaran (rentang skor 0–100).

            F. Pengayaan dan Remedial
            - Pengayaan: Peserta didik yang telah mencapai ketuntasan diberikan soal tantangan penerapan {request.Topic}.
            - Remedial: Peserta didik yang belum tuntas diberikan pendampingan ulang dengan contoh yang lebih konkret.

            III. LAMPIRAN — LEMBAR KERJA PESERTA DIDIK (LKPD)
            Nama Kelompok : _______________________
            Kelas          : {request.ClassroomName}
            Materi         : {request.Topic}
            Petunjuk       : Diskusikan bersama kelompokmu, lalu tuliskan hasil pengamatan dan jawaban pada lembar kerja berikut!

            IV. LEMBAR PENGESAHAN
            Mengetahui,
            Kepala {schoolName}                         Guru Kelas / Mata Pelajaran


            {principalName}                                 {teacherName}
            NIP. {principalNip}                             NIP. {teacherNip}
            """;
    }

    public async Task<string> GenerateWithGeminiAsync(
        string apiKey,
        LessonPlanDraftRequest request,
        CancellationToken cancellationToken = default)
    {
        var trimmedKey = apiKey.Trim();
        if (trimmedKey.Length == 0)
        {
            throw new InvalidOperationException("API Key Gemini belum diisi.");
        }

        var prompt = BuildPrompt(request);
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.7
            }
        };

        var json = JsonSerializer.Serialize(payload);
        var primaryAttempt = await TrySendGenerateContentAsync(trimmedKey, PrimaryGeminiModel, json, cancellationToken);
        if (primaryAttempt.Success && !string.IsNullOrWhiteSpace(primaryAttempt.Text))
        {
            return primaryAttempt.Text;
        }

        if (primaryAttempt.IsModelUnavailable)
        {
            var fallbackModel = await DiscoverAvailableFlashModelAsync(trimmedKey, cancellationToken);
            if (!string.IsNullOrWhiteSpace(fallbackModel)
                && !string.Equals(fallbackModel, PrimaryGeminiModel, StringComparison.OrdinalIgnoreCase))
            {
                var fallbackAttempt = await TrySendGenerateContentAsync(trimmedKey, fallbackModel, json, cancellationToken);
                if (fallbackAttempt.Success && !string.IsNullOrWhiteSpace(fallbackAttempt.Text))
                {
                    return fallbackAttempt.Text;
                }

                throw new InvalidOperationException(fallbackAttempt.ErrorMessage ?? "Gagal menyusun modul ajar dengan Gemini AI.");
            }
        }

        throw new InvalidOperationException(primaryAttempt.ErrorMessage ?? "Gagal menyusun modul ajar dengan Gemini AI.");
    }

    private static async Task<(bool Success, string? Text, string? ErrorMessage, bool IsModelUnavailable)> TrySendGenerateContentAsync(
        string apiKey,
        string modelName,
        string jsonPayload,
        CancellationToken cancellationToken)
    {
        var cleanModel = modelName.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
            ? modelName["models/".Length..]
            : modelName;

        var endpoint =
            $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(cleanModel)}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
        };

        using var response = await Http.SendAsync(httpRequest, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var apiError = TryExtractErrorMessage(responseBody);
            var isUnavailable = (int)response.StatusCode == 404
                || (!string.IsNullOrWhiteSpace(apiError)
                    && (apiError.Contains("no longer available", StringComparison.OrdinalIgnoreCase)
                        || apiError.Contains("not found", StringComparison.OrdinalIgnoreCase)
                        || apiError.Contains("not supported", StringComparison.OrdinalIgnoreCase)));

            var formattedError = string.IsNullOrWhiteSpace(apiError)
                ? $"Layanan Gemini mengembalikan status {(int)response.StatusCode}."
                : $"Gagal menghubungi Gemini AI: {apiError}";

            return (false, null, formattedError, isUnavailable);
        }

        using var document = JsonDocument.Parse(responseBody);
        if (document.RootElement.TryGetProperty("candidates", out var candidates)
            && candidates.GetArrayLength() > 0)
        {
            var first = candidates[0];
            if (first.TryGetProperty("content", out var content)
                && content.TryGetProperty("parts", out var parts)
                && parts.GetArrayLength() > 0
                && parts[0].TryGetProperty("text", out var textNode))
            {
                var result = textNode.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(result))
                {
                    return (true, result, null, false);
                }
            }
        }

        return (false, null, "Gemini AI tidak mengembalikan teks modul ajar. Silakan coba lagi.", false);
    }

    private static async Task<string?> DiscoverAvailableFlashModelAsync(
        string apiKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var endpoint =
                $"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(apiKey)}";
            using var response = await Http.GetAsync(endpoint, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("models", out var models))
            {
                return null;
            }

            var candidates = new List<string>();
            foreach (var model in models.EnumerateArray())
            {
                if (!model.TryGetProperty("name", out var nameElement))
                {
                    continue;
                }

                var fullName = nameElement.GetString() ?? string.Empty;
                if (!fullName.Contains("gemini", StringComparison.OrdinalIgnoreCase)
                    || !fullName.Contains("flash", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (model.TryGetProperty("supportedGenerationMethods", out var methods))
                {
                    var supportsGenerate = methods.EnumerateArray()
                        .Any(m => string.Equals(m.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase));
                    if (supportsGenerate)
                    {
                        candidates.Add(fullName);
                    }
                }
            }

            return candidates
                .OrderByDescending(name => name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private static string Fallback(string? value, string defaultValue) =>
        string.IsNullOrWhiteSpace(value) ? defaultValue : value.Trim();

    private static string? TryExtractErrorMessage(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var error)
                && error.TryGetProperty("message", out var message))
            {
                return message.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }
}