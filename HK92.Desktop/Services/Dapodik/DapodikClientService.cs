using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services.Dapodik;

public sealed class DapodikClientService : IDisposable
{
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<DapodikConnectionTestResult> TestConnectionAsync(DapodikConnectionConfig config, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(config.BaseUrl))
            return new DapodikConnectionTestResult { IsConnected = false, Message = "URL Host Dapodik belum diisi." };
        if (string.IsNullOrWhiteSpace(config.Npsn))
            return new DapodikConnectionTestResult { IsConnected = false, Message = "NPSN Sekolah belum diisi." };
        if (string.IsNullOrWhiteSpace(config.WebServiceToken))
            return new DapodikConnectionTestResult { IsConnected = false, Message = "Token Web Service Dapodik belum diisi." };

        try
        {
            var schools = await GetListAsync<DapodikSekolahDto>(config, "getSekolah", ct);
            var school = schools.FirstOrDefault();
            if (school is null)
            {
                return new DapodikConnectionTestResult
                {
                    IsConnected = true,
                    Message = "Terhubung ke Web Service Dapodik, tetapi data sekolah tidak ditemukan untuk NPSN tersebut.",
                    Npsn = config.Npsn.Trim()
                };
            }

            return new DapodikConnectionTestResult
            {
                IsConnected = true,
                Message = $"Terhubung ke Dapodik Lokal ({school.Nama} — NPSN {school.Npsn}).",
                SchoolName = school.Nama,
                Npsn = school.Npsn,
                SekolahId = school.SekolahId
            };
        }
        catch (TaskCanceledException)
        {
            return new DapodikConnectionTestResult { IsConnected = false, Message = "Koneksi timeout. Pastikan aplikasi Dapodik lokal berjalan di port 5774." };
        }
        catch (Exception ex)
        {
            return new DapodikConnectionTestResult { IsConnected = false, Message = $"Gagal terhubung ke Web Service Dapodik: {ex.Message}" };
        }
    }

    public Task<List<DapodikSekolahDto>> GetSekolahAsync(DapodikConnectionConfig config, CancellationToken ct = default) =>
        GetListAsync<DapodikSekolahDto>(config, "getSekolah", ct);

    public Task<List<DapodikGtkDto>> GetGtkAsync(DapodikConnectionConfig config, CancellationToken ct = default) =>
        GetListAsync<DapodikGtkDto>(config, "getGtk", ct);

    public Task<List<DapodikRombelDto>> GetRombonganBelajarAsync(DapodikConnectionConfig config, CancellationToken ct = default) =>
        GetListAsync<DapodikRombelDto>(config, "getRombonganBelajar", ct);

    public Task<List<DapodikPesertaDidikDto>> GetPesertaDidikAsync(DapodikConnectionConfig config, CancellationToken ct = default) =>
        GetListAsync<DapodikPesertaDidikDto>(config, "getPesertaDidik", ct);

    public async Task<(bool Success, string Message)> PushGradesAsync(
        DapodikConnectionConfig config,
        IReadOnlyList<DapodikGradePushItem> items,
        CancellationToken ct = default)
    {
        if (items.Count == 0)
            return (false, "Tidak ada paket nilai siap kirim.");

        string baseUrl = config.BaseUrl.Trim().TrimEnd('/');
        string endpoint = $"{baseUrl}/WebService/postNilai?npsn={Uri.EscapeDataString(config.Npsn.Trim())}";

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.WebServiceToken.Trim());

        var payload = new
        {
            npsn = config.Npsn.Trim(),
            semester_id = config.SemesterId.Trim(),
            rows = items.Select(x => new
            {
                anggota_rombel_id = x.AnggotaRombelId,
                peserta_didik_id = x.PesertaDidikId,
                nisn = x.Nisn,
                mata_pelajaran_id = x.MataPelajaranId,
                nama_mapel = x.SubjectName,
                semester_id = x.SemesterId,
                nilai_akhir = x.FinalScore,
                predikat = x.Predicate,
                deskripsi_capaian = x.CompetencyDescription
            })
        };

        request.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json");

        try
        {
            using var response = await _httpClient.SendAsync(request, ct);
            string body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
                return (false, $"Server merespons HTTP {(int)response.StatusCode}. Gunakan tombol 'Ekspor Excel Cadangan e-Rapor' jika endpoint POST belum aktif.");

            return (true, $"Berhasil mengirimkan {items.Count} baris nilai ke Web Service Dapodik/e-Rapor. Respons: {Truncate(body, 120)}");
        }
        catch (Exception ex)
        {
            return (false, $"Gagal mengirim ke Web Service ({ex.Message}). Gunakan jalur cadangan Ekspor Excel e-Rapor.");
        }
    }

    private async Task<List<T>> GetListAsync<T>(DapodikConnectionConfig config, string endpointName, CancellationToken ct)
    {
        string baseUrl = config.BaseUrl.Trim().TrimEnd('/');
        string url = $"{baseUrl}/WebService/{endpointName}?npsn={Uri.EscapeDataString(config.Npsn.Trim())}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.WebServiceToken.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await _httpClient.SendAsync(request, ct);
        string rawJson = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)response.StatusCode} — {Truncate(rawJson, 140)}");

        using var doc = JsonDocument.Parse(rawJson);
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
            return JsonSerializer.Deserialize<List<T>>(rawJson, JsonOptions) ?? new List<T>();

        if (doc.RootElement.ValueKind == JsonValueKind.Object &&
            doc.RootElement.TryGetProperty("rows", out var rowsElem) &&
            rowsElem.ValueKind == JsonValueKind.Array)
            return JsonSerializer.Deserialize<List<T>>(rowsElem.GetRawText(), JsonOptions) ?? new List<T>();

        return new List<T>();
    }

    private static string Truncate(string text, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        string clean = text.Replace("\r", " ").Replace("\n", " ").Trim();
        return clean.Length <= maxLen ? clean : clean[..maxLen] + "...";
    }

    public void Dispose() => _httpClient.Dispose();
}