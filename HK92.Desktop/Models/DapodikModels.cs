using System;
using System.Text.Json.Serialization;

namespace HK92.Desktop.Models;

public sealed class DapodikConnectionConfig
{
    public string BaseUrl { get; set; } = "http://localhost:5774";
    public string Npsn { get; set; } = string.Empty;
    public string WebServiceToken { get; set; } = string.Empty;
    public string SemesterId { get; set; } = "20261";
    public string LastTestedAt { get; set; } = string.Empty;
    public string LastStatusMessage { get; set; } = "Belum diuji";
}

public sealed class DapodikConnectionTestResult
{
    public bool IsConnected { get; init; }
    public string Message { get; init; } = string.Empty;
    public string SchoolName { get; init; } = string.Empty;
    public string Npsn { get; init; } = string.Empty;
    public string SekolahId { get; init; } = string.Empty;
}

public sealed class DapodikSekolahDto
{
    [JsonPropertyName("sekolah_id")] public string SekolahId { get; set; } = string.Empty;
    [JsonPropertyName("nama")] public string Nama { get; set; } = string.Empty;
    [JsonPropertyName("npsn")] public string Npsn { get; set; } = string.Empty;
    [JsonPropertyName("alamat_jalan")] public string AlamatJalan { get; set; } = string.Empty;
    [JsonPropertyName("desa_kelurahan")] public string DesaKelurahan { get; set; } = string.Empty;
    [JsonPropertyName("kecamatan")] public string Kecamatan { get; set; } = string.Empty;
}

public sealed class DapodikGtkDto
{
    [JsonPropertyName("ptk_id")] public string PtkId { get; set; } = string.Empty;
    [JsonPropertyName("ptk_terdaftar_id")] public string PtkTerdaftarId { get; set; } = string.Empty;
    [JsonPropertyName("nama")] public string Nama { get; set; } = string.Empty;
    [JsonPropertyName("nip")] public string Nip { get; set; } = string.Empty;
    [JsonPropertyName("jenis_ptk_id_str")] public string JenisPtk { get; set; } = string.Empty;
}

public sealed class DapodikRombelDto
{
    [JsonPropertyName("rombongan_belajar_id")] public string RombonganBelajarId { get; set; } = string.Empty;
    [JsonPropertyName("nama")] public string Nama { get; set; } = string.Empty;
    [JsonPropertyName("tingkat_pendidikan_id")] public string TingkatPendidikanId { get; set; } = string.Empty;
    [JsonPropertyName("ptk_id")] public string WaliKelasPtkId { get; set; } = string.Empty;
}

public sealed class DapodikPesertaDidikDto
{
    [JsonPropertyName("peserta_didik_id")] public string PesertaDidikId { get; set; } = string.Empty;
    [JsonPropertyName("registrasi_id")] public string RegistrasiId { get; set; } = string.Empty;
    [JsonPropertyName("anggota_rombel_id")] public string AnggotaRombelId { get; set; } = string.Empty;
    [JsonPropertyName("rombongan_belajar_id")] public string RombonganBelajarId { get; set; } = string.Empty;
    [JsonPropertyName("nama_rombel")] public string NamaRombel { get; set; } = string.Empty;
    [JsonPropertyName("nama")] public string Nama { get; set; } = string.Empty;
    [JsonPropertyName("nisn")] public string Nisn { get; set; } = string.Empty;
    [JsonPropertyName("nipd")] public string Nipd { get; set; } = string.Empty;
    [JsonPropertyName("nomor_telepon_seluler")] public string NomorHp { get; set; } = string.Empty;
}

public sealed class DapodikGradePushItem
{
    public string AnggotaRombelId { get; set; } = string.Empty;
    public string PesertaDidikId { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string Nisn { get; set; } = string.Empty;
    public string ClassroomName { get; set; } = string.Empty;
    public string MataPelajaranId { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string SemesterId { get; set; } = "20261";
    public decimal FinalScore { get; set; }
    public string Predicate { get; set; } = "-";
    public string CompetencyDescription { get; set; } = string.Empty;
    public bool IsReadyForWebService => !string.IsNullOrWhiteSpace(AnggotaRombelId) || !string.IsNullOrWhiteSpace(PesertaDidikId);
}

public sealed class DapodikSyncLogEntry
{
    public int Id { get; set; }
    public string Timestamp { get; set; } = string.Empty;
    public string Direction { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public bool IsSuccess { get; set; }
}