using System.Text.Json;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services.LessonExport;

public sealed class LessonHeaderSettings
{
    public string DinasTitle { get; set; } = "PEMERINTAH KABUPATEN / DINAS PENDIDIKAN";
    public string SchoolName { get; set; } = string.Empty;
    public string SchoolAddress { get; set; } = string.Empty;
    public string LeftLogoPath { get; set; } = string.Empty;
    public string RightLogoPath { get; set; } = string.Empty;
}

public static class LessonHeaderStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static string GetConfigFilePath()
    {
        var baseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HK92.Desktop");
        Directory.CreateDirectory(baseDir);
        return Path.Combine(baseDir, "lesson_plan_kop_settings.json");
    }

    public static LessonHeaderSettings Load(SchoolProfile? fallbackSchool = null)
    {
        LessonHeaderSettings settings;
        var path = GetConfigFilePath();

        if (File.Exists(path))
        {
            try
            {
                var json = File.ReadAllText(path);
                settings = JsonSerializer.Deserialize<LessonHeaderSettings>(json) ?? new LessonHeaderSettings();
            }
            catch
            {
                settings = new LessonHeaderSettings();
            }
        }
        else
        {
            settings = new LessonHeaderSettings();
        }

        if (string.IsNullOrWhiteSpace(settings.SchoolName) && !string.IsNullOrWhiteSpace(fallbackSchool?.SchoolName))
        {
            settings.SchoolName = fallbackSchool.SchoolName.Trim();
        }

        if (string.IsNullOrWhiteSpace(settings.SchoolAddress) && !string.IsNullOrWhiteSpace(fallbackSchool?.Address))
        {
            settings.SchoolAddress = fallbackSchool.Address.Trim();
        }

        return settings;
    }

    public static void Save(LessonHeaderSettings settings)
    {
        var path = GetConfigFilePath();
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(path, json);
    }
}