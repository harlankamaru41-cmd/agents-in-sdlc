using Microsoft.Data.Sqlite;

namespace HK92.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        try
        {
            var database = new Data.Database();
            database.Initialize();
            var academic = new Data.AcademicRepository(database);
            var students = new Data.StudentRepository(database);
            var grades = new Data.GradeRepository(database, academic);
            var lessonPlans = new Data.LessonPlanRepository(database);
            Application.Run(new MainForm(students, academic, grades, lessonPlans));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException)
        {
            MessageBox.Show(
                $"HK92 tidak dapat dijalankan.\r\n\r\n{exception.Message}",
                "Kesalahan aplikasi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}