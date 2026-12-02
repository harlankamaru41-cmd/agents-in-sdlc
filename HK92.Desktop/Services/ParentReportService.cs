using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services;

public sealed class ParentReportService
{
    public string BuildStudentSummaryMessage(
        SchoolProfile school,
        AcademicPeriod? period,
        GradingSettings settings,
        string classroomName,
        string subjectName,
        GradeRow grade,
        string? customTeacherNote = null)
    {
        var schoolName = string.IsNullOrWhiteSpace(school.SchoolName) ? "Sekolah" : school.SchoolName.Trim();
        var teacherName = string.IsNullOrWhiteSpace(school.TeacherName) ? "Guru Mata Pelajaran" : school.TeacherName.Trim();
        var periodText = period is null
            ? "Tahun Ajaran Berjalan"
            : $"{period.AcademicYear} (Semester {period.Semester})";

        var sb = new StringBuilder();
        sb.AppendLine("Assalamu'alaikum Wr. Wb. / Salam Sejahtera,");
        sb.AppendLine($"Yth. Bapak/Ibu Orang Tua/Wali dari *{grade.FullName}*,");
        sb.AppendLine();
        sb.AppendLine($"Berikut kami sampaikan ringkasan perkembangan belajar ananda pada *{schoolName}* ({periodText}):");
        sb.AppendLine($"- Kelas : {classroomName}");
        sb.AppendLine($"- Mata Pelajaran : {subjectName}");
        sb.AppendLine($"- Nilai Harian (NH) : {FormatScore(grade.DailyAverage)}");
        sb.AppendLine($"- Sumatif Awal : {FormatScore(grade.EarlySummative)}");
        sb.AppendLine($"- Sumatif Akhir : {FormatScore(grade.FinalSummative)}");
        sb.AppendLine($"- *Nilai Akhir* : *{FormatScore(grade.FinalScore)}* (KKTP: {settings.PassingScore:F0})");
        sb.AppendLine($"- Status Capaian : *{grade.Status}*");
        sb.AppendLine();

        var recommendation = BuildAutomaticNote(grade, settings.PassingScore);
        sb.AppendLine("*Catatan & Tindak Lanjut:*");
        sb.AppendLine(recommendation);

        if (!string.IsNullOrWhiteSpace(customTeacherNote))
        {
            sb.AppendLine();
            sb.AppendLine("*Pesan Tambahan Guru:*");
            sb.AppendLine(customTeacherNote.Trim());
        }

        sb.AppendLine();
        sb.AppendLine("Terima kasih atas kerja sama dan pendampingan belajar ananda di rumah.");
        sb.AppendLine("Hormat kami,");
        sb.AppendLine($"*{teacherName}*");

        return sb.ToString();
    }

    public string NormalizeIndonesianPhoneNumber(string rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            return string.Empty;
        }

        var digits = new StringBuilder();
        foreach (var ch in rawPhone)
        {
            if (char.IsDigit(ch))
            {
                digits.Append(ch);
            }
        }

        var normalized = digits.ToString();
        if (normalized.StartsWith("620"))
        {
            normalized = "62" + normalized[3..];
        }
        else if (normalized.StartsWith("0"))
        {
            normalized = "62" + normalized[1..];
        }
        else if (normalized.StartsWith("8"))
        {
            normalized = "62" + normalized;
        }

        return normalized;
    }

    public bool IsValidWhatsAppNumber(string rawPhone)
    {
        var cleanPhone = NormalizeIndonesianPhoneNumber(rawPhone);
        return cleanPhone.StartsWith("62") && cleanPhone.Length is >= 11 and <= 15;
    }

    public string BuildWhatsAppDesktopUri(string phoneNumber, string message)
    {
        var cleanPhone = NormalizeIndonesianPhoneNumber(phoneNumber);
        var encodedText = Uri.EscapeDataString(message);
        return cleanPhone.Length >= 10
            ? $"whatsapp://send?phone={cleanPhone}&text={encodedText}"
            : $"whatsapp://send?text={encodedText}";
    }

    public string BuildWhatsAppWebUrl(string phoneNumber, string message)
    {
        var cleanPhone = NormalizeIndonesianPhoneNumber(phoneNumber);
        var encodedText = Uri.EscapeDataString(message);
        return cleanPhone.Length >= 10
            ? $"https://web.whatsapp.com/send?phone={cleanPhone}&text={encodedText}"
            : $"https://web.whatsapp.com/send?text={encodedText}";
    }

    public void OpenInWhatsApp(string phoneNumber, string message)
    {
        TryCopyToClipboard(message);

        try
        {
            var desktopUri = BuildWhatsAppDesktopUri(phoneNumber, message);
            Process.Start(new ProcessStartInfo
            {
                FileName = desktopUri,
                UseShellExecute = true
            });
        }
        catch
        {
            var webUrl = BuildWhatsAppWebUrl(phoneNumber, message);
            Process.Start(new ProcessStartInfo
            {
                FileName = webUrl,
                UseShellExecute = true
            });
        }
    }

    private static void TryCopyToClipboard(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        try
        {
            Clipboard.SetDataObject(message, true, 3, 100);
        }
        catch
        {
            // Abaikan jika clipboard sedang dipakai proses Windows lain
        }
    }

    private static string BuildAutomaticNote(GradeRow grade, decimal passingScore)
    {
        if (!grade.FinalScore.HasValue)
        {
            return "Nilai akhir ananda belum lengkap. Mohon konfirmasi kepada guru kelas apabila ada tugas/asesmen susulan.";
        }

        var score = grade.FinalScore.Value;
        var advancedThreshold = Math.Min(95m, passingScore + 12m);

        if (score < passingScore)
        {
            return "Ananda perlu pendampingan penguatan konsep dasar pada materi ini. Di sekolah akan diberikan bimbingan kelompok kecil, dan mohon bantuan Bapak/Ibu untuk mendampingi latihan ringan di rumah.";
        }

        if (score <= advancedThreshold)
        {
            return "Capaian ananda sudah tuntas melampaui KKTP. Terus pertahankan semangat belajar dan ketelitian dalam mengerjakan latihan soal.";
        }

        return "Capaian ananda sangat baik (mahir). Ananda akan diberikan tantangan pengayaan HOTS serta kesempatan membantu teman sebagai tutor sebaya di kelas.";
    }

    private static string FormatScore(decimal? value) =>
        value.HasValue ? value.Value.ToString("0.##") : "-";
}