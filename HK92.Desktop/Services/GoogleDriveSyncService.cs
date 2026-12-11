using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Util.Store;

namespace HK92.Desktop.Services
{
    public class GoogleDriveSyncService
    {
        private static readonly string[] Scopes = { DriveService.Scope.DriveFile };
        private const string ApplicationName = "HK92 Desktop";
        private const string BackupFolderName = "HK92_Cloud_Backup";

        private readonly string _credentialsPath;
        private readonly string _tokenStorePath;

        public GoogleDriveSyncService()
        {
            _credentialsPath = Path.Combine(AppContext.BaseDirectory, "google_credentials.json");
            var appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HK92");
            Directory.CreateDirectory(appDataDir);
            _tokenStorePath = Path.Combine(appDataDir, "GoogleDriveToken");
        }

        private async Task<DriveService> GetDriveServiceAsync(CancellationToken cancellationToken = default)
        {
            if (!File.Exists(_credentialsPath))
            {
                throw new FileNotFoundException(
                    "File google_credentials.json tidak ditemukan di folder aplikasi.",
                    _credentialsPath);
            }

            UserCredential credential;
            using (var stream = new FileStream(_credentialsPath, FileMode.Open, FileAccess.Read))
            {
                credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                    GoogleClientSecrets.FromStream(stream).Secrets,
                    Scopes,
                    "user",
                    cancellationToken,
                    new FileDataStore(_tokenStorePath, true));
            }

            return new DriveService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = ApplicationName
            });
        }

        private async Task<string> GetOrCreateBackupFolderIdAsync(DriveService service, CancellationToken cancellationToken)
        {
            var listRequest = service.Files.List();
            listRequest.Q = $"mimeType = 'application/vnd.google-apps.folder' and name = '{BackupFolderName}' and trashed = false";
            listRequest.Fields = "files(id, name)";

            var result = await listRequest.ExecuteAsync(cancellationToken);
            var existingFolder = result.Files?.FirstOrDefault();
            if (existingFolder != null)
            {
                return existingFolder.Id;
            }

            var folderMetadata = new Google.Apis.Drive.v3.Data.File
            {
                Name = BackupFolderName,
                MimeType = "application/vnd.google-apps.folder"
            };

            var createRequest = service.Files.Create(folderMetadata);
            createRequest.Fields = "id";
            var createdFolder = await createRequest.ExecuteAsync(cancellationToken);
            return createdFolder.Id;
        }

        public async Task<(bool Success, string Message, string? FileId, string? WebViewLink)> UploadFileAsync(
            string localFilePath,
            string? customCloudFileName = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(localFilePath) || !File.Exists(localFilePath))
            {
                return (false, $"File lokal tidak ditemukan: {localFilePath}", null, null);
            }

            var service = await GetDriveServiceAsync(cancellationToken);
            var folderId = await GetOrCreateBackupFolderIdAsync(service, cancellationToken);

            // Salin ke file temp terlebih dahulu agar aman jika database SQLite sedang dipakai aplikasi
            var tempCopyPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}_{Path.GetFileName(localFilePath)}");
            File.Copy(localFilePath, tempCopyPath, true);

            try
            {
                var fileName = string.IsNullOrWhiteSpace(customCloudFileName)
                    ? Path.GetFileName(localFilePath)
                    : customCloudFileName;

                var fileMetadata = new Google.Apis.Drive.v3.Data.File
                {
                    Name = fileName,
                    Parents = new List<string> { folderId }
                };

                using var uploadStream = new FileStream(tempCopyPath, FileMode.Open, FileAccess.Read);
                var request = service.Files.Create(fileMetadata, uploadStream, "application/octet-stream");
                request.Fields = "id, name, webViewLink";

                var progress = await request.UploadAsync(cancellationToken);
                if (progress.Status != Google.Apis.Upload.UploadStatus.Completed)
                {
                    return (false, $"Gagal mengunggah ke Google Drive: {progress.Exception?.Message}", null, null);
                }

                var uploadedFile = request.ResponseBody;
                return (
                    true,
                    $"Berhasil dicadangkan ke Google Drive ({BackupFolderName}/{uploadedFile.Name})",
                    uploadedFile.Id,
                    uploadedFile.WebViewLink
                );
            }
            finally
            {
                if (File.Exists(tempCopyPath))
                {
                    try { File.Delete(tempCopyPath); } catch { }
                }
            }
        }

        public async Task<(bool Success, string Message, string? WebViewLink)> BackupDatabaseAsync(CancellationToken cancellationToken = default)
        {
            // Cari lokasi database hk92.db (di AppContext.BaseDirectory atau LocalAppData\HK92)
            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "hk92.db"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HK92", "hk92.db"),
                @"D:\HK92\HK92.Desktop\hk92.db"
            };

            var dbPath = candidates.FirstOrDefault(File.Exists);
            if (dbPath == null)
            {
                return (false, "File database hk92.db tidak ditemukan di lokasi standar.", null);
            }

            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var cloudName = $"hk92_backup_{timestamp}.db";
            var res = await UploadFileAsync(dbPath, cloudName, cancellationToken);
            return (res.Success, res.Message, res.WebViewLink);
        }

        public bool IsLoggedIn()
        {
            return Directory.Exists(_tokenStorePath) && Directory.GetFiles(_tokenStorePath).Length > 0;
        }

        public void DisconnectAccount()
        {
            if (Directory.Exists(_tokenStorePath))
            {
                Directory.Delete(_tokenStorePath, true);
            }
        }
    }
}
