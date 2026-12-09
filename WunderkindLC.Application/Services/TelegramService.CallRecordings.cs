using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace WunderkindLC.Application.Services;

/// <summary>Telegram'ga yuborish natijasi: xabar id (havola), file_id (tinglash) yoki o'zbekcha xato.</summary>
public sealed record TelegramStoreResult(int MessageId, string? FileId, string? Error);

public partial class TelegramService
{
    /* «Qo'ng'iroq yozuvlari» — ALOHIDA bot (baza boti, AppSecrets.CallRecBotToken). Yuborish, file_id bo'yicha
       yuklab olish va kanal tekshiruvi HAMMASI shu bot bilan: file_id faqat uni olgan bot uchun ishlaydi. */
    private static string CallRecToken => AppSecrets.CallRecBotToken;
    public bool CallRecConfigured => !string.IsNullOrWhiteSpace(CallRecToken);
    private static string CallRecApi => $"https://api.telegram.org/bot{CallRecToken}";

    /// <summary>Baza botining Telegram id'si (token boshidagi raqam). Yo'q bo'lsa 0.</summary>
    public long CallRecBotId()
    {
        var t = CallRecToken;
        var i = t.IndexOf(':');
        return i > 0 && long.TryParse(t[..i], out var id) ? id : 0;
    }

    /// <summary>Baza boti kanalda kim (administrator/creator/...); xato bo'lsa null.</summary>
    public async Task<string?> CallRecMemberStatusAsync(string chatId, CancellationToken ct = default)
    {
        if (!CallRecConfigured) return null;
        try
        {
            var resp = await Client().GetAsync(
                $"{CallRecApi}/getChatMember?chat_id={Uri.EscapeDataString(chatId)}&user_id={CallRecBotId()}", ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            return doc.RootElement.TryGetProperty("result", out var r) && r.TryGetProperty("status", out var st)
                ? st.GetString() : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Telegram getChatMember (qo'ng'iroq yozuvlari boti) xatosi");
            return null;
        }
    }

    /// <summary>
    /// «Qo'ng'iroq yozuvlari»: OGG/Opus yozuvni YOPIQ kanalga «voice» sifatida joylaydi (kanalning o'zida ham
    /// tinglanadi). Javobdan <c>message_id</c> va <c>voice.file_id</c> olinadi — CRM tinglashda shu file_id bilan
    /// faylni qaytarib oladi (<see cref="DownloadByFileIdAsync"/>).
    /// </summary>
    public async Task<TelegramStoreResult> SendCallRecordingAsync(
        long chatId, byte[] ogg, string fileName, string caption, int durationSec, CancellationToken ct = default)
    {
        if (!CallRecConfigured) return new(0, null, "Baza boti tokeni sozlanmagan (BACKUP_BOT_TOKEN)");
        try
        {
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(chatId.ToString()), "chat_id");
            form.Add(new StringContent(caption), "caption");
            if (durationSec > 0) form.Add(new StringContent(durationSec.ToString()), "duration");
            var file = new ByteArrayContent(ogg);
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/ogg");
            form.Add(file, "voice", fileName);

            var resp = await Client().PostAsync($"{CallRecApi}/sendVoice", form, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (!resp.IsSuccessStatusCode || !root.TryGetProperty("result", out var r))
            {
                var desc = root.TryGetProperty("description", out var d) ? d.GetString() : null;
                logger.LogWarning("Telegram sendVoice (qo'ng'iroq yozuvi) rad etdi: chat={Chat} status={Status} {Desc}",
                    chatId, (int)resp.StatusCode, desc);
                return new(0, null, "Telegram rad etdi: " + (desc ?? ((int)resp.StatusCode).ToString()));
            }
            var messageId = r.TryGetProperty("message_id", out var mid) ? mid.GetInt32() : 0;
            string? fileId = null;
            if (r.TryGetProperty("voice", out var v) && v.TryGetProperty("file_id", out var f)) fileId = f.GetString();
            else if (r.TryGetProperty("audio", out var a) && a.TryGetProperty("file_id", out var f2)) fileId = f2.GetString();
            else if (r.TryGetProperty("document", out var doc2) && doc2.TryGetProperty("file_id", out var f3)) fileId = f3.GetString();
            return fileId is null
                ? new(messageId, null, "Telegram javobida file_id yo'q")
                : new(messageId, fileId, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Telegram sendVoice (qo'ng'iroq yozuvi) xatosi: chat={Chat}", chatId);
            return new(0, null, "Telegram bilan aloqa xatosi");
        }
    }

    /// <summary>file_id bo'yicha yozuvni baza botidan yuklab oladi (getFile + yuklash; ≤ 20 MB). Xato bo'lsa null.</summary>
    public async Task<byte[]?> DownloadByFileIdAsync(string fileId, CancellationToken ct = default)
    {
        if (!CallRecConfigured || string.IsNullOrWhiteSpace(fileId)) return null;
        try
        {
            var resp = await Client().GetAsync($"{CallRecApi}/getFile?file_id={Uri.EscapeDataString(fileId)}", ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (!doc.RootElement.TryGetProperty("result", out var r) || !r.TryGetProperty("file_path", out var fp)) return null;
            var file = await Client().GetAsync($"https://api.telegram.org/file/bot{CallRecToken}/{fp.GetString()}", ct);
            return file.IsSuccessStatusCode ? await file.Content.ReadAsByteArrayAsync(ct) : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Telegram yozuvni yuklab olish (qo'ng'iroq yozuvlari boti) xatosi");
            return null;
        }
    }
}
