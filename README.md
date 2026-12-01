# HK92

Aplikasi desktop Windows Forms untuk pengolahan nilai akademik, dirancang offline-first dan menyimpan data secara lokal. Proyek ini terpisah dari aplikasi Administrasi Sekolah.

## Menjalankan

Memerlukan .NET SDK 10 di Windows. Dari folder HK92, jalankan:

```powershell
dotnet run --project .\HK92.Desktop\HK92.Desktop.csproj
```

Untuk membangun tanpa menjalankan:

```powershell
dotnet build .\HK92.Desktop\HK92.Desktop.csproj
```

## Status

- Dashboard dengan jumlah siswa aktif yang dibaca dari database.
- Pengelolaan data siswa: tambah, ubah, cari, arsipkan, dan aktifkan kembali.
- Pengaturan profil sekolah, guru dan kepala sekolah, periode aktif, bobot nilai, dan batas ketuntasan.
- Pengelolaan daftar kelas dan mata pelajaran; empat mapel umum (IPAS, Matematika, Bahasa Indonesia, Pendidikan Pancasila) diisi saat database baru dibuat.
- Input nilai harian per tanggal pertemuan untuk setiap siswa; tanggal Senin–Kamis dibuat otomatis dan Jumat–Minggu dikecualikan.
- Kalender pertemuan dapat disesuaikan untuk menghapus hari libur/nonpembelajaran; rata-rata NH dihitung dari nilai pertemuan yang sudah diisi dan rumusnya ditampilkan.
- Input nilai sumatif awal dan sumatif akhir per siswa, kelas, mata pelajaran, serta periode.
- Perhitungan nilai akhir dan status ketuntasan otomatis; rekap tersedia untuk periode aktif.
- Data disimpan dalam SQLite di `%LocalAppData%\HK92\hk92.db`.
- Logo `HK92-Logo-Awal.svg` dipertahankan tanpa perubahan.
- Import Excel, ekspor/cetak PDF, absensi, dan rentang kalender akademik per semester masih perlu dikembangkan.

Nomor induk dan NISN boleh dikosongkan, tetapi jika diisi harus unik. Data siswa yang tidak lagi aktif sebaiknya diarsipkan, bukan dihapus, agar riwayat tetap terjaga.
Bobot dan batas ketuntasan wajib diisi melalui Pengaturan sebelum nilai akhir dapat dihitung. Nilai masih dapat disimpan jika bobot belum diatur, tetapi rekap akan menunjukkan bahwa bobot belum diatur.

## Pengujian

```powershell
dotnet test .\HK92.Tests\HK92.Tests.csproj
```
