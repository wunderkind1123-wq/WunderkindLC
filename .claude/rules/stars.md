# «Yulduzlar» — o'quvchilar o'yin ballari (gamification)

2026-12-07, egasining talabi («Sinf-Reytingi.html» asosida). Rasmiy **«Reyting»** (`rating.md`) bilan ARALASHMAYDI —
alohida ball, alohida sahifa, alohida sozlama. Egasining qarorlari:

| Savol | Qaror |
|---|---|
| Ball qayerda kiritiladi | **Tezkor davomat** ekranining O'ZIDA (alohida ekran yo'q) |
| Reyting | ALOHIDA «Yulduzlar»; mavjud reyting tegilmaydi |
| Kim ko'radi | ustoz (o'z guruhi), o'quvchi/ota-ona kabineti, admin hisobotlari. Telegram oylik xabar YO'Q |
| Sozlama | har ustoz O'Z guruhi uchun (admin ham o'zgartira oladi) |
| Ishga tushirish | `off` → **`pilot`** (tanlangan ustozlar) → `all` |

## 1. Ball — manba CRM'ning O'Z ma'lumoti (ikki marta kiritish YO'Q)

| Qism | Manba | Standart |
|---|---|---|
| Darsga kelgan | `MembershipAttendance` (yagona ta'rif: kech kelgan = KELGAN, davomat olinmagan dars sanalmaydi) | +2 |
| O'z vaqtida | kelgan − kech kelgan (`AbsenceReason.IsLate`) | +1 |
| Uy vazifasi | `JournalEntry.Homework`: 1 = ✓, 3 = ½, 2/0 = 0 | ✓ +3 · ½ +1 |
| Faollik | **yangi** `JournalEntry.Participation` (0..5), guruh chegarasi `ParticipationMax` gacha qirqiladi | 0–3 ★ |
| Test | `TestScores` foizi (`RatingFormula.Percent`) × `TestMax` | 100% = 20 |

⚠️ Uy vazifasi va faollik faqat KELGAN (yoki kech kelgan) darsda sanaladi — kelmagan (sababli/sababsiz) katakdagi
qiymat hisobga OLINMAYDI. Hisob — SQL GROUP BY (jurnal qatorma-qator yuklanmaydi). Jami 1 xonagacha yaxlitlanadi.

Sof qoidalar — `Application/Services/Stars/StarsRules.cs` (`Score`, `Rank`, `Normalize`, `EnabledFor`);
hisob — `StarsService` (`BoardAsync`, `OverviewAsync`, `StudentAsync`, `SaveLessonAsync`, `SetGivenAsync`).

## 2. Reyting va ▲▼

- Davr: oy (`yyyy-MM`) yoki `all` (umumiy). Kelajak oy — xato.
- O'rin — musobaqa usulida (teng ball = bir xil o'rin, keyingisi sakraydi), teng bo'lsa ism bo'yicha.
- **▲▼** — oxirgi davomat olingan darsdan OLDINGI kungacha hisoblangan o'rin bilan solishtiriladi (`PrevRank`).
- Ro'yxat: tirik faol/sinov a'zolari (arxivda emas) + davrda balli bo'lgan sobiq a'zolar.

## 3. Mukofotlar

- **Zinapoya** (`RewardsJson`, ≤ 10 ta, ball takrorlanmaydi): o'quvchining guruhdagi UMUMIY (all-time) bali pog'onaga
  yetganda. Standart: 30 Stiker · 60 Uy vazifasidan 1 marta ozod · 100 Sertifikat.
- «Berildi» belgisi — `StarRewardsGiven` (guruh, o'quvchi, pog'ona — unique). Faqat pog'onaga YETGAN o'quvchiga
  qo'yiladi; olib tashlash — qatorni o'chiradi. Audit: `StarReward` (bo'lim `students`).
- **Oy g'oliblari** — oyning 1–3-o'rni, `PrizesJson` dagi sovg'a nomi bilan (faqat ko'rsatish, yozuv yo'q).

## 4. Kim uchun yoqilgan — `CenterMeta.StarsMode` + `StarsPilotTeacherIds`

- `off` · `pilot` (standart; ro'yxatdagi ustozlar) · `all`. Guruh yoqilganmi — **guruh EGASI** (`Group.TeacherId`)
  bo'yicha (`StarsService.EnabledForGroupAsync`), ya'ni o'rinbosar ham egasining guruhida ✓★ ko'radi.
- Admin: Hisobotlar → Yulduzlar → «Kimlar uchun yoqilgan» (`PUT api/admin/stars/access`, audit `CenterMeta`).
- Ustoz menyusidagi «Yulduzlar» — `TeacherProfile.starsEnabled` (`GET api/teacher/me`) va `journal` ruxsati
  (`TEACHER_NAV` dagi `starsOnly`). Kabinetda yoqilmagan guruh UMUMAN kelmaydi.

## 5. Kiritish — tezkor davomat (`TeacherAttendancePage`)

- `GET api/teacher/groups/{id}/stars/lesson-config?date` → `{ enabled, participationMax }` (egasi yoki shu kuni
  o'rinbosar; aks holda `enabled=false`, ekran oddiy davomat).
- Kelgan/kech qatori ostida: **Vazifa ✓ ½ ✗** va **Faollik ★** (qayta bosish — tozalaydi). «Vazifa: qolganlari ✓»
  — faqat belgilanmaganlarga.
- Saqlash: AVVAL davomat (`bulk-attendance`, tasdiqlash oynasi bilan), KEYIN `POST api/teacher/journal/lesson-stars`
  FAQAT o'zgargan kelgan o'quvchilar bilan. Davomat o'zgarmay faqat yulduz o'zgarsa — oynasiz saqlanadi (xabar ketmaydi).
- Server darvozasi `bulk-attendance` bilan AYNAN bir xil (egasi/o'rinbosar sanasi, `JournalPolicy.CheckAsync`,
  to'lov darvozasi, `MemberWriteError`). ⚠️ Davomat OLINMAGAN darsga yozilmaydi («Avval davomatni saqlang»).
  Kelmaganga 0/0 yoziladi, davomat/baho/sabab TEGILMAYDI, faqat qiymat ≠ 0 bo'lsa yangi qator yaratiladi.

## 6. Sozlama — `GroupStarSettings` (guruhga bitta qator; yo'q bo'lsa standart)

Chegaralar (`StarsRules.Normalize`, xato matni o'zbekcha): ballar 0..50, test 0..200, faollik 1..5; mukofot nomi
≤ 100, sovg'a ≤ 150. Audit: `GroupStarSettings` (bo'lim `classes`). Ustoz — faqat o'z guruhi; admin — `classes.rating`
tahrir huquqi. Sozlama o'zgarsa — butun tarix qayta hisoblanadi (ball saqlanmaydi, har safar hisoblanadi).

## 7. Sahifalar va API

| Kim | Sahifa | API |
|---|---|---|
| Ustoz | `/teacher/stars?group=` (Reyting · Mukofotlar · Sozlamalar) | `GET api/teacher/stars`, `GET/PUT groups/{id}/stars…` |
| Admin | `/admin/hisobotlar/yulduzlar` (`classes.rating`, katalog `reports.ts`, `inNav`) | `api/admin/stars/*` |
| Kabinet | `/student/stars` (+ «Reyting» ekranidagi karta) | `GET api/student/stars` |

Taxta komponenti BITTA — `components/stars/StarsBoardView.tsx` (ustoz va admin, API `StarsBoardApi` orqali).
Kabinetda boshqa o'quvchilarning faqat ismi va bali (TOP 10 + o'zi), id berilmaydi.

## 8. Testlar

`WunderkindLC.Tests/StarsTests.cs` — formula, o'rin, mukofot, sozlama tekshiruvi, rejim; SQLite'da taxta (a=27, b=23),
dars yulduzlari darvozasi, mukofot berish. Klient — `teacherPortal.test.ts` («Yulduzlar» menyu bandi).
