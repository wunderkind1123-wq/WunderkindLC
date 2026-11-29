---
description: Olimpiada — tashqi bolalar uchun bepul olimpiada, alohida Telegram bot, QR kirish, natija/sertifikat, rassilka.
paths:
  - "WunderkindLC.Application/Olympiad/**"
  - "WunderkindLC.Server/Controllers/Olympiad*.cs"
  - "WunderkindLC.Domain/Olympiad.cs"
  - "WunderkindLC.Client/src/pages/admin/olympiad/**"
  - "WunderkindLC.Client/src/pages/public/OlympiadScannerPage.tsx"
  - "WunderkindLC.Client/src/api/services/olympiad.ts"
---

# Olimpiada (maktab CRM'dan ko'chirilgan, 2026-11-29)

Oqim: bot /start → majburiy kanallar → ro'yxat (nizom → bola) → raqam `M{kod}-0001` + QR → eslatmalar → kirish (QR) →
natija (qo'lda/Excel) → natija + sertifikat → lidga aylantirish · rassilka. Jadvallar `olympiad_*` (`AddOlympiad`).

- **Bot ALOHIDA.** Token: «Olimpiada sozlamalari» (faqat superadmin, `StoredSecrets` + `CredentialVault`, kalit
  `OLYMPIAD_BOT_TOKEN`) — USTUN; aks holda `.env` `OLYMPIAD_BOT_TOKEN`. ⚠️ Instagram kalitlaridan teskari ustunlik.
  Seyf kaliti (`CREDENTIAL_VAULT_KEY`) yo'q bo'lsa saqlash rad. Boshqa botlar tokeniga teng bo'lsa bot ishlamaydi.
  Token API/audit/zaxiraga tushmaydi. Filialda (`TelegramPollingDisabled`) bot yurmaydi.
- **Ruxsat:** `marketing.olympiad` (hamma narsa, o'qish ham yopiq — bolalar telefoni) va
  `marketing.olympiadCheckin` (faqat kirish). Yalang `marketing` ruxsati ikkalasini ham ochadi.
- **QR skaner** `/olimpiada-skaner` + `api/public/olympiad-scanner`: initData (olimpiada boti tokeni) + botda o'z
  kontaktini yuborgan raqam «Bot adminlari» ro'yxatida.
- **O'rin hisobi** atomar `ExecuteUpdate` + `IAppDbContext.InTransactionAsync` (execution strategy ichida).
- **Lid:** manba «Olimpiada», Call Center, sinf bilan; raqam bazada bor bo'lsa (`IgnoreQueryFilters`) bog'lanadi.
- «Menga test» — xodimning `TelegramRegistrations` chati.
- Testlar: `OlympiadRulesTests`, `OlympiadServiceTests`.
- LMS'dan farq: token sozlanishi (yuqorida), sertifikatda logotip o'rniga matn, HTTP testlar yo'q.
