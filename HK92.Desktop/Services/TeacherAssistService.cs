using System.Text;
using System.Text.Json;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services;

public sealed class TeacherAssistService
{
    private static readonly string[] PreferredGeminiModels =
    [
        "gemini-2.5-flash",
        "gemini-2.5-flash-lite",
        "gemini-2.0-flash"
    ];

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    public string BuildPrompt(LessonPlanDraftRequest request)
    {
        var schoolName = Fallback(request.School.SchoolName, "Sekolah Dasar");
        var address = Fallback(request.School.Address, "Lingkungan sekitar satuan pendidikan");
        var teacherName = Fallback(request.School.TeacherName, "Guru Kelas / Mata Pelajaran");
        var teacherNip = Fallback(request.School.TeacherNip, "-");
        var principalName = Fallback(request.School.PrincipalName, "Kepala Sekolah");
        var principalNip = Fallback(request.School.PrincipalNip, "-");
        var academicYear = request.Period?.AcademicYear ?? "2026/2027";
        var semester = request.Period?.Semester ?? "Ganjil";
        var model = Fallback(request.TeachingModel, "Problem Based Learning (PBL)");
        var duration = Fallback(request.Duration, "2 x 35 menit");

        var objectives = string.IsNullOrWhiteSpace(request.LearningObjectives)
            ? "(Rumuskan 2–3 Tujuan Pembelajaran operasional berbasis taksonomi SOLO / Bloom tingkat tinggi: memahami, mengaplikasikan, dan merefleksikan)"
            : request.LearningObjectives.Trim();

        var contextualNotes = string.IsNullOrWhiteSpace(request.AdditionalNotes)
            ? $"Gunakan benda konkret, fenomena sehari-hari di rumah/sekolah ({address}), dan interaksi sosial nyata peserta didik SD."
            : request.AdditionalNotes.Trim();

        return $"""
            Anda adalah Pakar Kurikulum Merdeka, Pedagogi Pembelajaran Mendalam (Deep Learning), dan Contextual Teaching and Learning (CTL) untuk jenjang Sekolah Dasar di Indonesia.

            TUGAS UTAMA:
            Susunlah MODUL AJAR KURIKULUM MERDEKA BERBASIS DEEP LEARNING & CONTEXTUAL TEACHING AND LEARNING (CTL) yang mendalam, kontekstual, praktis dipraktikkan di kelas, kaya dialog pemantik berpikir tingkat tinggi (HOTS), dan siap cetak.

            ATURAN FORMAT OUTPUT (WAJIB DIPATUHI):
            - Tulis dalam format teks dokumen formal yang bersih dan rapi (JANGAN gunakan simbol Markdown seperti #, ##, ###, **, atau ***).
            - Gunakan huruf KAPITAL untuk judul bab/sub-bab dan penomoran standar (I., A., 1., a.) agar langsung siap dibaca dan dicetak ke Word.
            - Langsung mulai dari judul MODUL AJAR KURIKULUM MERDEKA tanpa kalimat pembuka atau penutup.

            ====================================================================
            DATA IDENTITAS & KONTEKS PEMBELAJARAN (GUNAKAN SECARA PERSIS):
            - Satuan Pendidikan : {schoolName}
            - Alamat / Lokasi   : {address}
            - Tahun Ajaran      : {academicYear} (Semester {semester})
            - Mata Pelajaran    : {request.SubjectName}
            - Kelas / Fase      : {request.ClassroomName} / {request.Phase}
            - Topik / Materi    : {request.Topic}
            - Alokasi Waktu     : {duration}
            - Model Pembelajaran: {model}
            - Nama Penyusun     : {teacherName} (NIP: {teacherNip})
            - Kepala Sekolah    : {principalName} (NIP: {principalNip})
            - Tujuan Pembelajaran: {objectives}
            - Konteks Lokal & Catatan CTL: {contextualNotes}
            ====================================================================

            STANDAR PEDAGOGI WAJIB YANG HARUS TERINTEGRASI DI DALAM MODUL:
            1. 3 Prinsip Deep Learning (Pembelajaran Mendalam):
               - Berkesadaran (Mindful): Siswa hadir utuh, fokus, menyadari tujuan dan proses berpikirnya (metakognisi), serta peka terhadap lingkungan sekitar.
               - Bermakna (Meaningful): Materi terhubung langsung dengan pengalaman hidup nyata siswa, nilai guna sehari-hari, dan pengetahuan awal mereka.
               - Menggembirakan (Joyful): Suasana belajar aman, menantang rasa ingin tahu, melibatkan eksplorasi aktif, permainan edukatif, dan ekspresi kreatif.
            2. 3 Tahap Pengalaman Belajar Deep Learning:
               - Memahami (Understanding) -> Mengaplikasi (Applying) -> Merefleksi (Reflecting).
            3. 7 Komponen Contextual Teaching and Learning (CTL):
               - Konstruktivisme (Constructivism), Inkuiri (Inquiry), Bertanya (Questioning), Masyarakat Belajar (Learning Community), Pemodelan (Modeling), Refleksi (Reflection), dan Penilaian Autentik (Authentic Assessment).

            SUSUN DOKUMEN DENGAN STRUKTUR LENGKAP & SISTEMATIS BERIKUT:

            MODUL AJAR KURIKULUM MERDEKA
            (PENDEKATAN DEEP LEARNING & CONTEXTUAL TEACHING AND LEARNING)

            I. INFORMASI UMUM
            A. Identitas Modul (sajikan seluruh identitas di atas secara rapi)
            B. Identifikasi Kesiapan Peserta Didik & Pengetahuan Awal (kompetensi awal, gaya belajar, dan pengalaman lokal siswa terkait materi)
            C. Dimensi Profil Lulusan (pilih 3–4 dimensi paling relevan dari 8 Dimensi: Keimanan & Ketakwaan, Kewargaan, Penalaran Kritis, Kreativitas, Kolaborasi, Kemandirian, Kesehatan, Komunikasi — sertakan indikator perilaku konkret di kelas)
            D. Desain Pembelajaran Kontekstual (CTL):
               - Keterkaitan Materi dengan Kehidupan Nyata & Lingkungan Sekitar ({address})
               - Pemanfaatan Media Konkret Sekitar & Teknologi Sederhana
               - Kemitraan Pembelajaran (peran teman sebaya / orang tua / lingkungan sekolah)
            E. Target Peserta Didik & Diferensiasi Belajar (kesiapan belajar tinggi, sedang, dan perlu bimbingan)

            II. KOMPONEN INTI
            A. Tujuan Pembelajaran (TP) & Kriteria Ketercapaian Tujuan Pembelajaran (KKTP)
            B. Pemahaman Bermakna (Big Idea yang akan terus diingat siswa di luar kelas)
            C. Pertanyaan Pemantik Kontekstual (4 pertanyaan terbuka berbasis fenomena nyata di sekitar siswa untuk memicu rasa ingin tahu & penalaran kritis)
            D. Pengalaman Belajar Mendalam ({duration}) — Rinci estimasi menit, aktivitas guru, aktivitas siswa, serta tandai label [Mindful], [Meaningful], [Joyful], dan sintaks {model}:
               1. Kegiatan Pendahuluan — Membangun Kesadaran & Koneksi Kontekstual (Mindful & Meaningful):
                  - Salam, doa, cek kesiapan emosi/fokus siswa (mindfulness check-in singkat 1 menit).
                  - Apersepsi kontekstual: menghubungkan pengalaman nyata siswa di rumah/lingkungan sekolah dengan topik {request.Topic}.
                  - Penyampaian tujuan belajar dan manfaat nyatanya dalam kehidupan sehari-hari.
               2. Kegiatan Inti — Eksplorasi Mendalam (Memahami -> Mengaplikasi -> Merefleksi dalam Sintaks {model}):
                  - Tahap 1: Memahami (Constructivism & Questioning) — Orientasi masalah nyata lokal dan penggalian konsep.
                  - Tahap 2: Mengaplikasi (Inquiry, Learning Community & Modeling) — Penyelidikan kelompok, eksperimen/praktik langsung menggunakan konteks sekitar, dan pemecahan masalah nyata.
                  - Tahap 3: Merefleksi & Mengomunikasikan (Reflection) — Presentasi temuan, diskusi lintas kelompok, dan penarikan makna mendalam.
               3. Kegiatan Penutup — Refleksi Metakognitif & Tindak Lanjut:
                  - Siswa merefleksikan: "Apa hal baru yang kupahami hari ini?", "Bagaimana cara menerapkannya di rumah?", dan "Bagaimana perasaanku saat belajar?".
                  - Penguatan konsep oleh guru, umpan balik positif, informasi pertemuan berikutnya, dan doa penutup.
            E. Asesmen Autentik & Pembelajaran Mendalam:
               1. Asesmen Awal (Diagnostik Kontekstual): Pertanyaan pemantik lisan/pemetaan pemahaman awal.
               2. Asesmen Proses / Formatif (Observasi & Kinerja Autentik): Rubrik penilaian diskusi, kolaborasi, dan penalaran kritis (Skala 1–4: Mulai Berkembang, Sedang Berkembang, Berkembang Sesuai Harapan, Sangat Berkembang).
               3. Asesmen Sumatif (Soal HOTS & Kontekstual): 5 soal berbasis studi kasus/cerita kehidupan sehari-hari (pilihan ganda kompleks/uraian singkat) beserta kunci jawaban dan pedoman penskoran.
            F. Pengayaan dan Remedial Berdiferensiasi

            III. LAMPIRAN LENGKAP SIAP CETAK
            A. Lembar Kerja Peserta Didik (LKPD) Kontekstual (Judul menarik, Identitas Kelompok, Tujuan, Masalah Nyata/Studi Kasus Lokal, Langkah Penyelidikan, Tabel Pengamatan, dan Pertanyaan Refleksi HOTS)
            B. Bahan Bacaan Kontekstual Guru & Peserta Didik (narasi ringan, contoh konkret di sekitar siswa, dan fakta menarik)
            C. Glosarium & Daftar Pustaka

            IV. LEMBAR PENGESAHAN
            Mengetahui Kepala {schoolName} ({principalName}, NIP. {principalNip}) dan Guru Kelas/Mata Pelajaran ({teacherName}, NIP. {teacherNip}).
            """;
    }

    public string BuildOfflineTemplate(LessonPlanDraftRequest request)
    {
        var schoolName = Fallback(request.School.SchoolName, "[Nama Sekolah]");
        var address = Fallback(request.School.Address, "Lingkungan sekitar sekolah");
        var teacherName = Fallback(request.School.TeacherName, "[Nama Guru]");
        var teacherNip = Fallback(request.School.TeacherNip, "-");
        var principalName = Fallback(request.School.PrincipalName, "[Nama Kepala Sekolah]");
        var principalNip = Fallback(request.School.PrincipalNip, "-");
        var academicYear = request.Period?.AcademicYear ?? "2026/2027";
        var semester = request.Period?.Semester ?? "Ganjil";
        var duration = Fallback(request.Duration, "2 x 35 menit");
        var model = Fallback(request.TeachingModel, "Problem Based Learning (PBL)");
        var contextNote = string.IsNullOrWhiteSpace(request.AdditionalNotes)
            ? $"Benda dan peristiwa nyata di lingkungan {address}"
            : request.AdditionalNotes.Trim();

        var objectives = string.IsNullOrWhiteSpace(request.LearningObjectives)
            ? $"1. [Memahami] Melalui pengamatan fenomena nyata di sekitar, peserta didik mampu menjelaskan konsep {request.Topic} dengan bahasa sendiri secara tepat.\r\n2. [Mengaplikasi] Peserta didik mampu menerapkan pemahaman tentang {request.Topic} untuk memecahkan masalah sehari-hari secara kolaboratif.\r\n3. [Merefleksi] Peserta didik mampu menyimpulkan manfaat mempelajari {request.Topic} bagi kehidupan di rumah dan sekolah."
            : request.LearningObjectives.Trim();

        return $"""
            MODUL AJAR KURIKULUM MERDEKA
            (PENDEKATAN DEEP LEARNING & CONTEXTUAL TEACHING AND LEARNING)
            ====================================================================

            I. INFORMASI UMUM
            A. Identitas Modul
            - Satuan Pendidikan : {schoolName}
            - Alamat / Konteks  : {address}
            - Tahun Ajaran      : {academicYear} / Semester {semester}
            - Mata Pelajaran    : {request.SubjectName}
            - Kelas / Fase      : {request.ClassroomName} / {request.Phase}
            - Materi Pokok      : {request.Topic}
            - Alokasi Waktu     : {duration}
            - Model Pembelajaran: {model}
            - Penyusun          : {teacherName} (NIP. {teacherNip})

            B. Kesiapan & Kompetensi Awal Peserta Didik
            Peserta didik telah memiliki pengalaman awal dalam kehidupan sehari-hari di rumah maupun lingkungan sekolah yang berkaitan dengan {request.Topic}.

            C. Dimensi Profil Lulusan (Deep Learning)
            1. Penalaran Kritis: Menganalisis fenomena nyata dan menarik kesimpulan logis terkait {request.Topic}.
            2. Kolaborasi: Bekerja sama secara aktif dan saling menghargai dalam kelompok belajar (Learning Community).
            3. Kreativitas & Komunikasi: Menyajikan gagasan serta solusi kontekstual dengan percaya diri.

            D. Desain Pembelajaran Kontekstual (CTL) & Sarana Prasarana
            - Konteks Lokal Utama : {contextNote}
            - Media & Sumber      : Buku Guru/Siswa {request.SubjectName} {request.ClassroomName}, LKPD Kontekstual, serta benda konkret di sekitar kelas/halaman sekolah.

            II. KOMPONEN INTI
            A. Tujuan Pembelajaran (TP)
            {objectives}

            B. Pemahaman Bermakna (Meaningful Learning)
            Menguasai konsep {request.Topic} membantu peserta didik memahami peristiwa di lingkungan sekitarnya dan mengambil keputusan yang tepat dalam kehidupan sehari-hari.

            C. Pertanyaan Pemantik Kontekstual
            1. Pernahkah kalian melihat atau mengalami kejadian yang berhubungan dengan {request.Topic} di sekitar rumah atau sekolah kita? Ceritakan!
            2. Menurut kalian, apa yang akan terjadi jika prinsip {request.Topic} tidak kita pahami dengan baik?
            3. Bagaimana cara kita memanfaatkan pengetahuan tentang {request.Topic} untuk membantu kegiatan sehari-hari?

            D. Pengalaman Belajar Mendalam ({duration})
            1. Kegiatan Pendahuluan — Mindful & Meaningful Check-In (10 Menit)
               - [Mindful] Guru membuka pelajaran dengan salam hangat, doa, dan latihan fokus 1 menit (mengajak siswa menyadari napas dan kesiapan belajar).
               - [Meaningful] Guru menggali pengalaman nyata siswa terkait {contextNote} sebagai jembatan menuju materi {request.Topic}.
               - Guru menyampaikan tujuan pembelajaran serta manfaat praktis yang akan dikuasai hari ini.

            2. Kegiatan Inti — Siklus Deep Learning & Sintaks {model} (50 Menit)
               a. Tahap Memahami (Constructivism & Questioning):
                  - Guru menyajikan studi kasus nyata/benda konkret tentang {request.Topic} di depan kelas (Modeling).
                  - Siswa diajak mengamati dan merumuskan pertanyaan rasa ingin tahu mereka sendiri.
               b. Tahap Mengaplikasi (Inquiry & Learning Community):
                  - [Joyful] Siswa dibagi ke dalam kelompok belajar heterogen untuk melakukan penyelidikan/praktik kontekstual menggunakan LKPD.
                  - Guru berkeliling memberikan pertanyaan pemandu (scaffolding) tanpa langsung memberi jawaban jadi.
               c. Tahap Merefleksi & Mengomunikasikan (Reflection):
                  - Setiap kelompok mempresentasikan hasil temuan dan mengaitkannya dengan situasi nyata di lingkungan sekitar.
                  - Kelompok lain memberikan tanggapan apresiatif dan pertanyaan kritis.

            3. Kegiatan Penutup — Refleksi Metakognitif (10 Menit)
               - Siswa menuliskan/menyampaikan 3 hal: (1) Konsep baru yang dipahami, (2) Penerapannya di rumah, (3) Bagian kegiatan yang paling menyenangkan.
               - Guru memberikan umpan balik penguatan, informasi pertemuan berikutnya, dan menutup dengan doa.

            E. Asesmen Autentik (Penilaian Mendalam)
            1. Asesmen Diagnostik: Tanya jawab pemetaan pengalaman awal siswa di awal sesi.
            2. Asesmen Formatif (Kinerja & Sikap): Observasi proses inkuiri, kolaborasi, dan penalaran kritis menggunakan rubrik skala 1–4.
            3. Asesmen Sumatif (Soal Cerita Kontekstual / HOTS): 5 butir soal pemecahan masalah kehidupan sehari-hari (skor 0–100).

            F. Pengayaan dan Remedial
            - Pengayaan: Tantangan proyek mini mengamati penerapan {request.Topic} di lingkungan rumah.
            - Remedial: Pendampingan kelompok kecil menggunakan alat peraga konkret langkah demi langkah.

            III. LAMPIRAN — LEMBAR KERJA PESERTA DIDIK (LKPD) KONTEKSTUAL
            Nama Kelompok : _______________________     Kelas : {request.ClassroomName}
            Topik         : {request.Topic}
            Konteks Kasus : {contextNote}
            Petunjuk      : Amati permasalahan nyata di sekitar kalian sesuai petunjuk guru, diskusikan penyebab dan solusinya bersama kelompok, lalu tuliskan kesimpulan kalian di bawah ini!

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
        var triedModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? lastError = null;

        foreach (var candidateModel in PreferredGeminiModels)
        {
            triedModels.Add(candidateModel);
            var attempt = await TrySendWithRetryAsync(trimmedKey, candidateModel, json, cancellationToken);
            if (attempt.Success && !string.IsNullOrWhiteSpace(attempt.Text))
            {
                return attempt.Text;
            }

            lastError = attempt.ErrorMessage;
            if (!attempt.ShouldTryNextModel)
            {
                throw new InvalidOperationException(lastError ?? "Gagal menyusun modul ajar dengan Gemini AI.");
            }
        }

        var discoveredModels = await DiscoverAvailableFlashModelsAsync(trimmedKey, cancellationToken);
        foreach (var extraModel in discoveredModels)
        {
            var clean = extraModel.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
                ? extraModel["models/".Length..]
                : extraModel;

            if (!triedModels.Add(clean))
            {
                continue;
            }

            var attempt = await TrySendWithRetryAsync(trimmedKey, clean, json, cancellationToken);
            if (attempt.Success && !string.IsNullOrWhiteSpace(attempt.Text))
            {
                return attempt.Text;
            }

            lastError = attempt.ErrorMessage;
        }

        throw new InvalidOperationException(lastError ?? "Server Gemini AI sedang padat sementara. Silakan coba lagi beberapa saat lagi.");
    }

    private static async Task<(bool Success, string? Text, string? ErrorMessage, bool ShouldTryNextModel)> TrySendWithRetryAsync(
        string apiKey,
        string modelName,
        string jsonPayload,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var result = await TrySendGenerateContentAsync(apiKey, modelName, jsonPayload, cancellationToken);
            if (result.Success && !string.IsNullOrWhiteSpace(result.Text))
            {
                return result;
            }

            if (!result.ShouldTryNextModel)
            {
                return result;
            }

            if (attempt == 1)
            {
                await Task.Delay(TimeSpan.FromSeconds(1.5), cancellationToken);
            }
            else
            {
                return result;
            }
        }

        return (false, null, "Model AI sedang padat.", true);
    }

    private static async Task<(bool Success, string? Text, string? ErrorMessage, bool ShouldTryNextModel)> TrySendGenerateContentAsync(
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
            var statusCode = (int)response.StatusCode;
            var apiError = TryExtractErrorMessage(responseBody);

            var isAuthError = statusCode is 400 or 401 or 403
                && !string.IsNullOrWhiteSpace(apiError)
                && (apiError.Contains("API key", StringComparison.OrdinalIgnoreCase)
                    || apiError.Contains("permission", StringComparison.OrdinalIgnoreCase));

            var shouldSwitchModel = !isAuthError && (
                statusCode is 404 or 429 or 500 or 502 or 503 or 504
                || (!string.IsNullOrWhiteSpace(apiError)
                    && (apiError.Contains("high demand", StringComparison.OrdinalIgnoreCase)
                        || apiError.Contains("overloaded", StringComparison.OrdinalIgnoreCase)
                        || apiError.Contains("no longer available", StringComparison.OrdinalIgnoreCase)
                        || apiError.Contains("not found", StringComparison.OrdinalIgnoreCase)
                        || apiError.Contains("not supported", StringComparison.OrdinalIgnoreCase)
                        || apiError.Contains("quota", StringComparison.OrdinalIgnoreCase))));

            var formattedError = string.IsNullOrWhiteSpace(apiError)
                ? $"Layanan Gemini mengembalikan status {statusCode}."
                : $"Gagal menghubungi Gemini AI ({cleanModel}): {apiError}";

            return (false, null, formattedError, shouldSwitchModel);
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

        return (false, null, "Gemini AI tidak mengembalikan teks modul ajar. Silakan coba lagi.", true);
    }

    private static async Task<List<string>> DiscoverAvailableFlashModelsAsync(
        string apiKey,
        CancellationToken cancellationToken)
    {
        var results = new List<string>();
        try
        {
            var endpoint =
                $"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(apiKey)}";
            using var response = await Http.GetAsync(endpoint, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return results;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("models", out var models))
            {
                return results;
            }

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
                        results.Add(fullName);
                    }
                }
            }

            results.Sort((a, b) => string.Compare(b, a, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
        }

        return results;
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