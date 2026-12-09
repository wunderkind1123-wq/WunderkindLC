# «Qo'ng'iroq yozuvlari» — Call Center telefoni → CRM → yopiq Telegram kanal

2026-12-09, egasining talabi. Call Center'ning alohida **Samsung** telefoni; Samsung o'zi avtomatik yozadi, bizning ilova
(`WunderkindLC.CallRecorder`, sideload APK) qo'ng'iroqni aniqlaydi, yozuvni topadi va CRM'ga yuboradi. Dizayn — «Klassik
iOS» (variant A). Eski CTI (`CtiAgent`/`CtiCallRecord`, 2026-10 da olib tashlangan) bilan ALOQASI YO'Q.

## 1. Egasining qarorlari

| Savol | Qaror |
|---|---|
| Audio qayerda | Server Opus'ga siqadi va telefondan kelishi bilan **DARHOL** yopiq Telegram kanalga joylaydi (2026-12-09 tuzatish: «30 daqiqada emas, tezda»); asl fayl o'chadi |
| Serverdagi nusxa | siqilgan .ogg **1 kun** turadi (▶ darhol o'ynaydi), keyin o'chadi. Eski yozuv — «Yuklab olish va tinglash»: server Telegram'dan olib keladi, yana 1 kun turadi. Odamlar kanalga KIRMAYDI |
| Tinglash | CRM'da ▶ — Telegram'dan SERVER ORQALI (bot tokeni/fayl manzili brauzerga chiqmaydi) |
| Kim tinglaydi | operator — faqat O'ZINIKI; admin/superadmin va `callRecordingsAll` — hammasi + «Telegram'da ochish» |
| Telefondagi asl fayl | qoladi; CRM tasdiqlagani (STORED) **7 kundan** keyin avtomatik o'chadi; qo'lda «Tozalash» (filtr + oldindan ko'rish) |
| Natija oynasi | ixtiyoriy: Gaplashdik / Javob bermadi / Qayta qo'ng'iroq qilish / Sinovga yozildi + izoh |
| Caller-ID | ha — lid ismi, bosqichi, kursi, oxirgi izoh (ekran ustida) |
| Keyin | direktorga kunlik hisobot; Azure transkripsiya (har qo'ng'iroq uchun tugma) — HALI YO'Q |

## 2. Model (`Domain/CallRecordingEntities.cs`, migratsiya `AddCallRecordings`)

- `CallRecorderDevice` — xodim + telefon; token faqat SHA-256 hash (`TokenHash`, unique); `RevokedAt` — uzilgan.
- `CallRecording` — `ClientId` (telefon yaratgan, UNIQUE — qayta yuborishda dublikat yo'q), operator, raqam + `PhoneKey`,
  `Direction` in/out/missed, `StartedAt` (markaz vaqti), `LeadId?`, `Result?`, `Note?`, `AudioState`
  `none|pending|stored|failed`, `TempFile` (recordings/callrec ichidagi GUID nomi), Telegram chat/xabar/file_id.
- `CenterMeta.CallRecChannelId` — kanal id (`-100…`). Bo'sh — yozuvlar serverda kutadi (o'chirilmaydi).

## 3. Telefon API — `api/callrec` (`CallRecDeviceController`)

`[AllowAnonymous]` + har metodda `Authorization: Device <token>` (`/api/admin` ostida EMAS).

| Endpoint | Nima |
|---|---|
| `POST device/login` | CRM login/parol (lockout `AuthController` bilan bir xil); faqat admin/superadmin yoki `leads.callcenter`/`leads.list`/`leads.calls` xodim |
| `GET lookup?phone=` | caller-ID |
| `POST calls` (multipart, ≤ 150 MB) | qo'ng'iroq + audio; `ClientId` bo'yicha idempotent; lid topilsa `LeadEvent` `call` |
| `PUT calls/{clientId}/result` | natija/izoh keyin |
| `POST calls/{clientId}/lead` | operator tanlovi: `restore` (arxivdagi lidni tiklab biriktirish, `LeadLoss.RestoreAsync`) · `new` (yangi lid, Call Center, mas'ul — operator) · `none`. Xuddi shu `leadAction`/`leadName` `POST calls` formasida ham keladi |
| `POST calls/status` | `received` va `stored` — telefon FAQAT `stored` ni o'chiradi |

⚠️ **Arxivdagi (yo'qotilgan, `LostAt`) lidga JIMGINA biriktirilmaydi** (egasi, 2026-12-10): telefon natija oynasida so'raydi
(Arxivdan chiqarish / Yangi lid yaratish / Lidsiz saqlash — tanlovsiz «Saqlash» o'chiq); raqam lid bo'lmasa — Yangi lid / Lidsiz
(ixtiyoriy). Tanlanmasa — «Biriktirilmagan». `lookup` → `archived`, `lostReason`.
Lid topish — `CallRecordingService.MatchLeadAsync`: avval lidning o'z raqami (`PhoneKey`, ochiq lid birinchi), keyin ota/ona
raqami; `IgnoreQueryFilters` (shaxsiy kontaktlar ham — `LeadIntake` sababi).

## 4. Saqlash — `CallRecordingStoreService` (yuklash bilan darhol — `Wake()`; zaxira har daqiqa)

ffmpeg → OGG/Opus mono 16 kHz 24 kbit/s (20 MB dan oshsa 12 kbit/s) → `sendVoice` → `message_id` + `file_id` → `stored`,
asl vaqtinchalik fayl o'chadi, siqilgani `callrec/cache/{id}.ogg` ga (`CachedFile`/`CachedAt`, migratsiya `AddCallRecordingCache`); `PruneCacheAsync` 1 kundan eskisini o'chiradi. `GET {id}/audio`: kesh → bor bo'lsa beradi; yo'q bo'lsa Telegram'dan olib keshga yozadi (DTO `ready`). 8 urinishdan keyin `failed` (admin «qayta» bosishi mumkin, fayl hali bo'lsa).
**Bot — BAZA (backup) boti** (2026-12-10, egasi): `BACKUP_BOT_TOKEN` → `CallRec__BotToken` (`AppSecrets.CallRecBotToken`).
Asosiy bot EMAS: baza boti getUpdates qilmaydi — to'qnashuv yo'q. Yuborish, `getFile` va kanal tekshiruvi HAMMASI shu bot bilan
(`TelegramService.CallRecordings.cs`) — ⚠️ file_id faqat uni olgan bot uchun ishlaydi, token almashsa eski yozuvlar CRM'dan
tinglanmaydi (kanalda qoladi).
⚠️ Telegram `getFile` faqat ≤ 20 MB beradi — shuning uchun siqish shart. Kanal postida: lid, raqam, yo'nalish, davomiylik,
operator, natija, izoh, CRM havolasi (kanal yopiq, faqat rahbariyat).

## 5. CRM — `api/admin/call-recordings` (`CallRecordingsController`)

Sinf: `[AdminPerm("leads.list", "leads.callcenter", "leads.calls")]`. Lid kartasi «Qo'ng'iroqlar» tabi (`LeadCallsPanel`) —
boshqa operatorning qo'ng'iroqi ko'rinadi (kim/qachon), lekin audio va izoh — yo'q. Sahifa `/admin/leads/qongiroqlar`
(`leads.calls`): Biriktirilmagan (lidga bog'lash — shu raqamning hammasi) · Javobsiz · Hisobot · Telefonlar (uzish).
Sozlama — Sozlamalar → «Xabar kanallari» (`settings.channels`): kanal id + «Tekshirish» (bot admin mi).
Audit: `CallRecording`, `CallRecorderDevice` → «Lidlar»; kanal o'zgarishi — `CenterMeta`.

## 6. Android ilova (`WunderkindLC.CallRecorder`)

Kotlin + Compose, minSdk 29. Yig'ish — Docker (`WunderkindLC-android-build` obrazi, `gradle assembleRelease`).
`CallMonitorService` (foreground, specialUse) — PHONE_STATE: jiringlashda caller-ID, tugaganda natija oynasi + 20 s keyin
sync. `SyncWorker` (WorkManager, 15 daqiqa + qo'ng'iroqdan keyin): call log → Samsung `Recordings/Call` faylini vaqt
bo'yicha topish (3 daqiqa kutadi, keyin yozuvsiz) → yuklash → `status` → tozalash. Shaxsiy raqamlar yuborilmaydi.
Yozuvchi: Samsung'ning o'zi (`Recordings/Call`, `Call`) YOKI — Samsung yozuvchisi yo'q modellarda (Galaxy A6+, Android 10) —
Cube ACR (`CubeCallRecorder/All`, `phone_yyyyMMdd-HHmmss`) / «Auto Call Recorder» (`Android/data/com.asjlnwawal.callrecorder/files/
recordings`, `<raqam>_<yo'nalish>_<epochMs>`; faqat Android 10 da o'qiladi). Hamma papka birga qaraladi (`Recordings.folders`).
⚠️ Android 10+ oddiy ilovaga qo'ng'iroq ovozini yozishni TAQIQLAYDI — shuning uchun o'zimiz yozmaymiz.
**Kuzatiladigan SIM** (2026-12-10, egasi): Sozlamalar → tanlangan SIM'ning `PhoneAccountHandle.id` si; jurnal qatori
`PHONE_ACCOUNT_ID` boshqa bo'lsa — umuman olinmaydi (`Sims.tracked`). Natija oynasi faqat shu tugagan raqam uchun ochiladi.
⚠️ Sideload qilingan ilovada qo'ng'iroqlar ro'yxati ruxsati uchun: Ilova haqida → ⋮ → «Cheklangan sozlamalarga ruxsat».

Testlar: `CallRecordingTests`.
