using WunderkindLC.Domain;
using System.Security.Cryptography;
using System.Text.Json;

namespace WunderkindLC.Application.Services.CallRecordings;

/// <summary>Serverdagi joriy ilova versiyasi (telefonlar shu bilan o'zini yangilaydi).</summary>
public sealed record CallRecorderAppInfo(
    int VersionCode, string VersionName, long Size, string Sha256, DateTime UploadedAt, string UploadedBy);

/// <summary>
/// «Qo'ng'iroq yozuvlari» ilovasining YANGILANISHI (egasining talabi, 2026-12-10): admin CRM'da yangi APK yuklaydi →
/// telefondagi ilova o'zi tekshiradi, yuklab oladi va «O'rnatish»ni so'raydi (Android sideload ilovani so'roqsiz
/// o'rnatishga yo'l qo'ymaydi — bitta bosish shart). Fayllar: <c>{TempDir}/app/app.apk</c> + <c>app.json</c>
/// (prod'da recordings volume — restart/deploy'da yo'qolmaydi).
/// </summary>
public static class CallRecorderAppRelease
{
    public const long MaxApkBytes = 100L * 1024 * 1024;
    public static string Dir => Path.Combine(CallRecordingService.TempDir, "app");
    public static string ApkPath => Path.Combine(Dir, "app.apk");
    private static string InfoPath => Path.Combine(Dir, "app.json");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static CallRecorderAppInfo? Current()
    {
        try
        {
            if (!File.Exists(InfoPath) || !File.Exists(ApkPath)) return null;
            return JsonSerializer.Deserialize<CallRecorderAppInfo>(File.ReadAllText(InfoPath), Json);
        }
        catch { return null; }
    }

    /// <summary>Fayl nomidan versiya: <c>WK-Qongiroqlar-1.1.0-2.apk</c> → (2, "1.1.0"). Topilmasa null.</summary>
    public static (int Code, string Name)? ParseFileName(string? fileName)
    {
        var m = System.Text.RegularExpressions.Regex.Match(fileName ?? "", @"(\d+\.\d+(?:\.\d+)?)-(\d+)\.apk$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success && int.TryParse(m.Groups[2].Value, out var c) ? (c, m.Groups[1].Value) : null;
    }

    /// <summary>Tekshiradi va saqlaydi. Xato bo'lsa o'zbekcha matn (Error), aks holda yangi Info.</summary>
    public static async Task<(CallRecorderAppInfo? Info, string? Error)> SaveAsync(
        Stream apk, long length, int versionCode, string versionName, string uploadedBy, CancellationToken ct)
    {
        if (length <= 0 || length > MaxApkBytes) return (null, "APK fayl bo'sh yoki juda katta (≤ 100 MB)");
        if (versionCode <= 0) return (null, "Versiya raqami (versionCode) musbat butun son bo'lishi kerak");
        versionName = (versionName ?? "").Trim();
        if (versionName.Length is 0 or > 32) return (null, "Versiya nomi noto'g'ri (masalan 1.1.0)");
        var cur = Current();
        if (cur is not null && versionCode <= cur.VersionCode)
            return (null, $"Serverdagi versiya {cur.VersionName} ({cur.VersionCode}) — yangisi kattaroq raqamli bo'lishi kerak");

        Directory.CreateDirectory(Dir);
        var tmp = Path.Combine(Dir, "upload-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await using (var fs = File.Create(tmp)) await apk.CopyToAsync(fs, ct);
            byte[] head = new byte[4];
            await using (var fs = File.OpenRead(tmp)) _ = await fs.ReadAsync(head, ct);
            if (head[0] != 'P' || head[1] != 'K') return (null, "Bu APK fayl emas");
            string sha;
            await using (var fs = File.OpenRead(tmp)) sha = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
            var info = new CallRecorderAppInfo(versionCode, versionName, new FileInfo(tmp).Length, sha, AppClock.Now, uploadedBy);
            File.Move(tmp, ApkPath, overwrite: true);
            await File.WriteAllTextAsync(InfoPath, JsonSerializer.Serialize(info, Json), ct);
            return (info, null);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
