@echo off
title HK92 - Pengolahan Nilai Akademik
cd /d "C:\Users\Digitalisasi\Downloads\HK92"
echo Membuka aplikasi HK92, harap tunggu sebentar...
dotnet run --project ".\HK92.Desktop\HK92.Desktop.csproj"
if %errorlevel% neq 0 (
    echo.
    echo Terjadi kesalahan saat membuka aplikasi. Tekan tombol apa saja untuk keluar...
    pause >nul
)
