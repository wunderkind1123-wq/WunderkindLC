---
description: Sozlamalar bo'limi — edutizim tuzilishi (guruhlar, chap bo'limlar kartasi, Funksionallik qatorlari), yagona katalog.
paths:
  - "WunderkindLC.Client/src/config/settingsGroups.ts"
  - "WunderkindLC.Client/src/pages/admin/settings/**"
  - "WunderkindLC.Client/src/config/navigation.ts"
---

# Sozlamalar bo'limi qoidalari

Foydalanuvchi talabi (2026-09-27): Sozlamalar edutizim bilan BIR XIL bo'lsin. Tanlangan yo'l —
"ko'rinish + borlarini joylash": edutizim tuzilishi, lekin FAQAT bizda BOR sozlamalar.

## 1. YAGONA MANBA — `config/settingsGroups.ts`

Undan IKKALASI quriladi: yon menyudagi "Sozlamalar" guruhi (`navigation.ts`) va guruh sahifasi
(`SettingsGroupPage`, `/admin/sozlamalar/:group`). Menyuga band QO'LDA yozilmaydi —
`settingsGroups.test.ts` menyu katalog bilan bir xilligini qulflaydi.

Guruhlar (edutizim tartibida): Umumiy sozlamalar · Moliya · O'quv · Sotuv va marketing · Ilova
sozlamalari. **Gamifikatsiya YO'Q** (modul yo'q). edutizimdagi Obuna, Bayram kunlari, Ommaviy
oferta, Yon panel modullari, Foydalanuvchi nazorati, Tizim va jadval — bizda ekvivalenti yo'q,
ATAYIN ko'rsatilmaydi (soxta bo'sh sahifa qilinmaydi). Kerak bo'lsa — alohida ish.

## 2. Ko'rinish (edutizim skrinshoti: `docs/edutizim/screens/settings-general.jpg`)

- Chapda oq karta: bo'limlar (ikonka + nom, tanlangani ko'k), 386px, ekran bo'yi.
- O'ngda: `rows` → kulrang `#f0f2f2` qatorlar (44px rangli ikonka + sarlavha + izoh + strelka);
  `panel` → tayyor sozlama komponenti o'z kartasi bilan; `link` → alohida sahifa (↗ belgisi).
- Tanlangan bo'lim — `?bolim=`. ⚠️ `?tab=` EMAS: "Xabar kanallari" paneli `tab` ni o'z ichki
  tablari uchun ishlatardi (2026-10 dan panelda faqat Telegram bot qoldi — SMS/Firebase/Local SMS/APK
  bo'limlari olib tashlandi; eski `?bolim=` qiymatlari `SettingsPage` da umumiy bo'limga yo'naltiriladi).

## 3. Ruxsat

Marshrutda `RequirePerm` YO'Q — sahifa har band/qatorni o'zi filtrlaydi (`visibleSettingsGroups`),
hisobotlar hub'idagi naqsh. Jurnal siyosati qatorlari (`JournalPolicyModal`, server ruxsati
`classes`) faqat TAHRIRLASH huquqi bilan ko'rinadi — oyna faqat saqlash uchun.
Menyuda guruh — undagi birorta kalit bo'lsa (`groupPermAny`); ruxsatsiz band (Foydalanuvchi
sozlamalari) bor guruh hammaga ko'rinadi.

## 4. Eski manzillar

`/admin/settings/{school,check,reasons,channels,azure-speech,gemini}` →
`LEGACY_SETTINGS_REDIRECTS` bo'yicha yangi guruh sahifasiga (xatcho'plar buzilmasin). `apk` (ilova
fayli) 2026-10 da olib tashlandi — `SettingsPage` uni `/admin/sozlamalar/ilova` ga, boshqa noma'lum yoki
olib tashlangan bo'limlarni (`eskiz`, `firebase`, `local-sms`) umumiy sozlamalarga yo'naltiradi.
Integratsiyalar (Zaxira, Turniket, Kamera, PostHog) edutizimda yo'q — `/admin/settings/*` da va
menyuda Future → Sozlamalar ostida QOLADI.

## 5. Yangi sozlama qo'shganda

1. `settingsGroups.ts` ga band yoki qator qo'shing (edutizimdagi mos guruhga), `perm` — haqiqiy kalit.
2. `panel` bo'lsa — `SettingsGroupPage.Panel` ga kalit → komponent qo'shing.
3. Eski joyida menyu bandi bo'lsa — O'CHIRING (bir band ikki joyda turmasin; test ushlaydi).

## 6. «Avtoxabarlar» (2026-11-30, egasi)

Umumiy sozlamalar → **Avtoxabarlar** (`?bolim=avtoxabarlar`, panel `autoMessages` → `AutoMessagesSettings`,
ruxsat `messages.broadcast`). Ichida — avvalgi «Telegram xabarlar» → «Avto xabarlar» tabi (`AutoMessagesTab`,
o'zgarishsiz). O'sha tab «Telegram xabarlar» sahifasidan OLIB TASHLANDI; eski `/admin/messages?tab=avto` shu
bo'limga yo'naltiriladi (`MessagesPage`). Xodimlar avtoxabarlari — egasi keyin aytadi (bo'sh tab qo'yilmagan).
Matnlardagi yo'l: «Sozlamalar → Avtoxabarlar». Tablar `?kimga=` bilan: «O'quvchi va ota-onalar» (standart) · `ustozlar`.

### 6.1. «Ustozlar» tabi (2026-11-30, egasi)

Egasi: «ustozlarga avtoxabarlar bo'limi — hozirgi xabarlarning sozlamasi: qachon, qaysi vaqt, qaysi shart bilan, kimga».
Qarorlari: (1) ustoz xabarlarining sozlamasi eski joylardan KO'CHIRILDI (bir narsa ikki joyda turmaydi); jarima summasi/
muddati «Davomat intizomi»da QOLDI; (2) topshiriq xabarlari ustozlar uchun ALOHIDA (xodimlarniki «Topshiriqlar →
Sozlamalar»da); (3) har kartada yoqish/o'chirish + vaqt/shart + matn (tokenli); (4) yangi xabarlar ham qo'shildi
(standart O'CHIQ): guruhga yangi o'quvchi, qarzdorlar ro'yxati. **Kechki davomat eslatmasi** — standart YOQIQ, 17:00 · 18:30 · 19:30
(egasi, 2026-12-07: «17:00 dan davomat qilmagan ustozga xabar borsin»): shu soatgacha boshlangan bugungi darsidan birortasida
davomat olinmagan ustozga.

- Katalog — `TeacherMessageCatalog` (Application/Services/TeacherMessages): 13 xabar, 4 bo'lim (Davomat · Topshiriqlar ·
  O'quvchilar · Support darslari). Qiymat — `OperationalMessageSetting` (migratsiya `AddOperationalMessageSettings`,
  unikal `(Audience, Key)`, `Audience = "teachers"`; xodimlar keyin shu jadvalda `staff` bo'ladi).
- O'qish — `TeacherMessageSettings.LoadAsync`. ⚠️ Qator yo'q bo'lsa standart ESKI sozlamalardan: davomat eslatmasi ←
  `CenterMeta.AttendanceDisciplineEnabled` + `AttendanceReminderMinutes`; ro'yxatlar/eslatmalar ← `HrSettings`. Startupda
  `EnsureRowsAsync` yo'q qatorlarni SHU qiymatlar bilan yozadi — deploy kuni xatti-harakat o'zgarmaydi.
- API — `TeacherAutoMessagesController` (`GET/PUT api/admin/auto-messages/teachers[/{key}]`, `messages.broadcast`),
  audit `OperationalMessageSetting` («Xabarlar» bo'limi, nima o'zgargani matnda). Noma'lum `{token}` — 400.
- Kim yuboradi: davomat eslatmasi/kechki eslatma/jarima xabari — `AttendanceDisciplineService` (eslatmalar intizom
  O'CHIQ bo'lsa ham ishlaydi; «Davomat intizomi» endi faqat jarima + administratorga xabar); topshiriqlar —
  `HrTasksService` (ustoz = rol `teacher`, `HrTasksService.TeacherMessages.cs`; ro'yxatlar alohida HR ishlari
  `morning_teachers`/`afternoon_teachers`); yangi o'quvchi — `AutoMessageService.DispatchStudentAsync` boshida
  (`TeacherEventMessages`, qoidalardan mustaqil); support — `StudentPortalController` → `TeacherEventMessages.SupportAsync`;
  qarzdorlar ro'yxati — `TeacherDebtorsService` (5 daqiqalik fon, kuniga bir marta `JobRunMarker`, SUMMASIZ, joriy oy qarzi
  faqat 10-sanadan keyin).
- «Davomat intizomi» oynasida eslatma daqiqalari maydoni YO'Q (o'rniga yo'llanma); server `ReminderMinutes` ni e'tiborsiz
  qoldiradi va `CenterMeta.AttendanceReminderMinutes` ni o'zgartirmaydi (faqat eski standart manbai).
