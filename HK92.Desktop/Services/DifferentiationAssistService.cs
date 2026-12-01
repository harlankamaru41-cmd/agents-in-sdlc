using System.Text;
using System.Text.Json;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services;

public sealed class DifferentiationAssistService
{
    private const string PrimaryGeminiModel = "gemini-2.5-flash";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    public async Task<string> GenerateWithGeminiAsync(
        string apiKey,
        SchoolProfile school,
        AcademicPeriod? period,
        DifferentiationAnalysisResult analysis,
        CancellationToken cancellationToken = default)
    {
        var trimmedKey = apiKey.Trim();
        if (trimmedKey.Length == 0)
        {
            throw new InvalidOperationException("API Key Gemini belum diisi.");
        }

        var prompt = BuildPrompt(school, period, analysis);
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
        var endpoint =
            $"https://googleapis.com{PrimaryGeminiModel}:generateContent?key={Uri.EscapeDataString(trimmedKey)}";

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        using var response = await Http.SendAsync(httpRequest, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gagal menyusun LKPD berdiferensiasi dengan Gemini AI (HTTP {(int)response.StatusCode}).");
        }

        using var doc = JsonDocument.Parse(responseBody);
        if (doc.RootElement.TryGetProperty("candidates", out var candidates)
            && candidates.GetArrayLength() > 0)
        {
            var firstCandidate = candidates[0];
            if (firstCandidate.TryGetProperty("content", out var content)
                && content.TryGetProperty("parts", out var parts)
                && parts.GetArrayLength() > 0
                && parts[0].TryGetProperty("text", out var textProp))
            {
                var resultText = textProp.GetString();
                if (!string.IsNullOrWhiteSpace(resultText))
                {
                    return resultText.Trim();
                }
            }
        }

        throw new InvalidOperationException("Respons Gemini AI kosong atau tidak sesuai format.");
    }

    public string BuildPrompt(SchoolProfile school, AcademicPeriod? period, DifferentiationAnalysisResult analysis)
    {
        var schoolName = Fallback(school.SchoolName, "Sekolah Dasar");
        var teacherName = Fallback(school.TeacherName, "Guru Kelas / Mata Pelajaran");
        var teacherNip = Fallback(school.TeacherNip, "-");
        var principalName = Fallback(school.PrincipalName, "Kepala Sekolah");
        var principalNip = Fallback(school.PrincipalNip, "-");
        var academicYear = period?.AcademicYear ?? "2026/2027";
        var semester = period?.Semester ?? "Ganjil";

        var listA = analysis.NeedsGuidanceGroup.Count > 0
            ? string.Join(", ", analysis.NeedsGuidanceGroup.Select(s => $"{s.FullName} ({s.FinalScore:F0})"))
            : "Tidak ada siswa pada kelompok ini";

        var listB = analysis.ProficientGroup.Count > 0
            ? string.Join(", ", analysis.ProficientGroup.Select(s => s.FullName))
            : "Tidak ada siswa pada kelompok ini";

        var listC = analysis.AdvancedGroup.Count > 0
            ? string.Join(", ", analysis.AdvancedGroup.Select(s => s.FullName))
            : "Tidak ada siswa pada kelompok ini";

        var sb = new StringBuilder();
        sb.AppendLine("Anda adalah pakar kurikulum Sekolah Dasar di Indonesia. Susunlah MODUL AJAR TINDAK LANJUT & LKPD PEMBELAJARAN BERDIFERENSIASI yang siap cetak berdasarkan data asesmen kelas berikut:");
        sb.AppendLine();
        sb.AppendLine($"- Satuan Pendidikan : {schoolName}");
        sb.AppendLine($"- Tahun Ajaran      : {academicYear} (Semester {semester})");
        sb.AppendLine($"- Mata Pelajaran    : {analysis.SubjectName}");
        sb.AppendLine($"- Kelas / Fase      : {analysis.ClassroomName} / {analysis.Phase}");
        sb.AppendLine($"- Topik / Materi    : {analysis.Topic}");
        sb.AppendLine($"- KKTP / KKM        : {analysis.PassingScore:F0} (Rata-rata Kelas: {analysis.ClassAverage:F1})");
        sb.AppendLine($"- Catatan Diagnostik: {analysis.WeakestMeetingNote}");
        sb.AppendLine($"- Kelompok A (Perlu Bimbingan - {analysis.NeedsGuidanceGroup.Count} siswa): {listA}");
        sb.AppendLine($"- Kelompok B (Cukup Mahir - {analysis.ProficientGroup.Count} siswa): {listB}");
        sb.AppendLine($"- Kelompok C (Sangat Mahir - {analysis.AdvancedGroup.Count} siswa): {listC}");
        sb.AppendLine();
        sb.AppendLine("Gunakan format heading persis seperti berikut agar sistem dapat mengekspor ke dokumen Word secara otomatis (tanpa basa-basi pembuka/penutup):");
        sb.AppendLine();
        sb.AppendLine("MODUL AJAR TINDAK LANJUT & LKPD BERDIFERENSIASI");
        sb.AppendLine("I. HASIL ANALISIS DIAGNOSTIK KELAS");
        sb.AppendLine("A. Rekapitulasi Capaian & Pemetaan Siswa (tampilkan daftar kelompok A, B, dan C di atas secara rapi)");
        sb.AppendLine("B. Strategi Pengelolaan Kelas (jelaskan langkah konkret guru mendampingi Kelompok A, latihan mandiri Kelompok B, dan peran tutor sebaya/pengayaan Kelompok C dalam 1 pertemuan)");
        sb.AppendLine();
        sb.AppendLine("II. LEMBAR KERJA PESERTA DIDIK (LKPD) BERDIFERENSIASI");
        sb.AppendLine("A. LKPD Kelompok A - Perlu Bimbingan (Penguatan Konsep Dasar)");
        sb.AppendLine("   (Berikan ringkasan materi 1 paragraf dengan bahasa sangat sederhana + 3 soal latihan bertahap beserta kunci jawaban)");
        sb.AppendLine("B. LKPD Kelompok B - Cukup Mahir (Pemantapan & Penerapan)");
        sb.AppendLine("   (Berikan 3 soal latihan kontekstual tingkat sedang beserta kunci jawaban)");
        sb.AppendLine("C. LKPD Kelompok C - Sangat Mahir (Pengayaan & Tantangan HOTS)");
        sb.AppendLine("   (Berikan 2 studi kasus/soal pemecahan masalah tingkat tinggi beserta rubrik/kunci jawaban)");
        sb.AppendLine();
        sb.AppendLine("III. CATATAN REFLEKSI GURU");
        sb.AppendLine("Sediakan 3 poin panduan observasi singkat bagi guru setelah melaksanakan pembelajaran berdiferensiasi ini.");
        sb.AppendLine();
        sb.AppendLine("IV. LEMBAR PENGESAHAN");
        sb.AppendLine($"Mengetahui Kepala {schoolName} ({principalName}, NIP. {principalNip}) dan Guru Kelas/Mata Pelajaran ({teacherName}, NIP. {teacherNip}).");
        return sb.ToString();
    }

    public string BuildOfflineTemplate(SchoolProfile school, AcademicPeriod? period, DifferentiationAnalysisResult analysis)
    {
        var schoolName = Fallback(school.SchoolName, "[Nama Sekolah]");
        var teacherName = Fallback(school.TeacherName, "[Nama Guru]");
        var teacherNip = Fallback(school.TeacherNip, "-");
        var principalName = Fallback(school.PrincipalName, "[Nama Kepala Sekolah]");
        var principalNip = Fallback(school.PrincipalNip, "-");
        var academicYear = period?.AcademicYear ?? "2026/2027";
        var semester = period?.Semester ?? "Ganjil";

        var listA = analysis.NeedsGuidanceGroup.Count > 0 ? string.Join(", ", analysis.NeedsGuidanceGroup.Select(s => $"{s.FullName} ({s.FinalScore:F0})")) : "-";
        var listB = analysis.ProficientGroup.Count > 0 ? string.Join(", ", analysis.ProficientGroup.Select(s => s.FullName)) : "-";
        var listC = analysis.AdvancedGroup.Count > 0 ? string.Join(", ", analysis.AdvancedGroup.Select(s => s.FullName)) : "-";

        var sb = new StringBuilder();
        sb.AppendLine("MODUL AJAR TINDAK LANJUT & LKPD BERDIFERENSIASI");
        sb.AppendLine("====================================================================");
        sb.AppendLine("I. HASIL ANALISIS DIAGNOSTIK KELAS");
        sb.AppendLine("A. Identitas & Rekapitulasi Pemetaan");
        sb.AppendLine($"- Satuan Pendidikan : {schoolName} ({academicYear} / Semester {semester})");
        sb.AppendLine($"- Mapel / Kelas     : {analysis.SubjectName} - {analysis.ClassroomName} ({analysis.Phase})");
        sb.AppendLine($"- Topik / Materi    : {analysis.Topic}");
        sb.AppendLine($"- KKTP / Rata-rata  : {analysis.PassingScore:F0} / {analysis.ClassAverage:F1}");
        sb.AppendLine($"- Temuan Utama      : {analysis.WeakestMeetingNote}");
        sb.AppendLine($"- Kelompok A (Perlu Bimbingan - {analysis.NeedsGuidanceGroup.Count} siswa): {listA}");
        sb.AppendLine($"- Kelompok B (Cukup Mahir - {analysis.ProficientGroup.Count} siswa): {listB}");
        sb.AppendLine($"- Kelompok C (Sangat Mahir - {analysis.AdvancedGroup.Count} siswa): {listC}");
        sb.AppendLine();
        sb.AppendLine("B. Strategi Pengelolaan Kelas (Teaching at the Right Level)");
        sb.AppendLine($"1. Guru membimbing langsung Kelompok A pada konsep dasar {analysis.Topic}.");
        sb.AppendLine($"2. Kelompok B mengerjakan latihan penerapan {analysis.Topic} secara berpasangan.");
        sb.AppendLine("3. Kelompok C mengerjakan tantangan HOTS dan membantu rekan sebagai tutor sebaya.");
        sb.AppendLine();
        sb.AppendLine("II. LEMBAR KERJA PESERTA DIDIK (LKPD) BERDIFERENSIASI");
        sb.AppendLine("A. LKPD Kelompok A - Perlu Bimbingan (Penguatan Konsep Dasar)");
        sb.AppendLine($"1. Jelaskan dengan bahasamu sendiri apa yang dimaksud dengan {analysis.Topic}!");
            sb.AppendLine("III. CATATAN REFLEKSI GURU");
        sb.AppendLine("- Ketercapaian pendampingan Kelompok A: ........................................");
        sb.AppendLine("- Efektivitas tutor sebaya & kemandirian kelas: ................................");
        sb.AppendLine();
        sb.AppendLine("IV. LEMBAR PENGESAHAN");
        sb.AppendLine($"Mengetahui Kepala {schoolName} ({principalName}, NIP. {principalNip}) dan Guru ({teacherName}, NIP. {teacherNip}).");
        return sb.ToString();
    }

    private static string Fallback(string? value, string defaultValue) => string.IsNullOrWhiteSpace(value) ? defaultValue : value.Trim();
}
