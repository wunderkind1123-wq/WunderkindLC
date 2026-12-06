using WunderkindLC.Application.Dtos;

namespace WunderkindLC.Application.Services;

/// <summary>
/// TO'LOVNI OYLARGA TAQSIMLASH (2026-10-23, mijoz shikoyati: "qarzdorlar to'lasa yana" noto'g'ri). Sof qoida
/// (testlangan: <c>PaymentMonthSplitTests</c>), klientdagi nusxasi — <c>lib/paymentSplit.ts</c>.
///
/// <para><b>Muammo:</b> to'lov oynasi eng eski QARZDOR oyni oldindan tanlaydi (masalan sentabr — 1 darslik
/// 20 000 qoldiq). Kassir summani 225 000 ga o'zgartirib, oyni qoldirsa butun to'lov SENTABRGA teglanardi:
/// per-guruh hisobda (to'lov oynasi, guruh ro'yxatidagi "1 oy qarz", to'lov eslatmasi) oktabr to'lanmagan,
/// o'qituvchi maoshidagi «Hozir chiqadigan» esa oktabr pulini ko'rmay, uni «Qarzdorlar to'lasa yana» ga
/// qo'shardi — holbuki o'quvchining umumiy balansi 0.</para>
///
/// <para><b>Qoida:</b> qatorlar — AYNAN to'lov oynasi ko'rsatadigan per-guruh hisob
/// (<see cref="StudentGroupLedger"/>, oylar o'sish tartibida). Tanlangan oydan boshlab har oy o'z QOLDIG'ICHA
/// oladi; oxirgi qatordan ortgani o'sha oxirgi qatorda qoladi (avans — avvalgidek).</para>
/// <list type="bullet">
///   <item>Summa tanlangan oy qoldig'iga sig'sa — BITTA qism, xatti-harakat o'zgarmaydi.</item>
///   <item>Tanlangan oy ro'yxatda yo'q yoki uning qoldig'i 0 (to'langan oy ATAYIN tanlangan) — BITTA qism,
///         tanlangan oyda (kassirning ongli tanlovi; bo'linish faqat qoldiq ORTIB ketganda).</item>
///   <item>Orqaga (tanlangan oydan oldingi qarzga) hech narsa ketmaydi — kassir oyni o'zi tanlagan.</item>
/// </list>
///
/// <para><b>ESKI GURUHLAR QARZI (2026-12-07, prod: Ziyodaxon Rahmatova).</b> O'quvchi oy ichida guruh almashtirsa,
/// o'sha oy hisobi 2–3 guruhga bo'linadi (eski guruhlarda qisman). Kassir to'liq oylikni YANGI guruhga kiritsa,
/// ilgari ortig'i shu guruhning KEYINGI oyiga (avans) ketardi, eski guruhlardagi o'sha oy qarzi esa to'lanmagan
/// qolardi: umumiy balans to'g'ri, lekin oy "qisman", keyingi oy "qisman to'langan", eski ustozlar ulushi esa yangi
/// guruh pulida. Endi <paramref name="others"/> (o'quvchi CHIQIB KETGAN guruhlardagi muddati kelgan qarz — faqat
/// tanlangan oy va undan keyingi oylar) har oy ICHIDA tanlangan guruh qatoridan KEYIN to'lanadi, ya'ni keyingi oyga
/// o'tishdan OLDIN. Bunday qism o'sha eski guruhga teglanadi (<see cref="Part.GroupId"/>). ⚠️ Hozir o'qiyotgan
/// boshqa fan guruhi bu ro'yxatga KIRMAYDI — ota-ona har fan uchun alohida to'laydi, avans o'z guruhida qolsin.</para>
/// </summary>
public static class PaymentMonthSplit
{
    /// <param name="GroupId">null — to'lov tanlangan guruhniki; aks holda o'quvchining ESKI guruhi.</param>
    public readonly record struct Part(string Month, decimal Amount, string? GroupId = null, string? GroupName = null);

    /// <param name="rows">Per-guruh hisob qatorlari (oy, qoldiq) — o'sish tartibida.</param>
    /// <param name="selectedMonth">Kassir tanlagan oy ("yyyy-MM").</param>
    /// <param name="amount">To'lov summasi (musbat).</param>
    public static List<Part> Allocate(IReadOnlyList<(string Month, decimal Remaining)> rows, string selectedMonth, decimal amount) =>
        Allocate(rows, selectedMonth, amount, []);

    /// <param name="others">O'quvchi chiqib ketgan guruhlardagi muddati kelgan qarz qatorlari
    /// (<see cref="StudentGroupLedger.OtherGroupsDueAsync"/>).</param>
    public static List<Part> Allocate(IReadOnlyList<(string Month, decimal Remaining)> rows, string selectedMonth, decimal amount,
                                      IReadOnlyList<OtherGroupDueDto> others)
    {
        var single = new List<Part> { new(selectedMonth, amount) };
        var start = -1;
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Month == selectedMonth) { start = i; break; }
        if (start < 0 || rows[start].Remaining <= 0m || amount <= rows[start].Remaining) return single;

        var due = others
            .Where(o => o.Remaining > 0m && string.CompareOrdinal(o.Month, selectedMonth) >= 0)
            .ToList();
        var months = rows.Skip(start).Select(r => r.Month).Concat(due.Select(o => o.Month))
            .Distinct().OrderBy(m => m, StringComparer.Ordinal).ToList();

        var parts = new List<Part>();
        var left = amount;
        foreach (var m in months)
        {
            if (left <= 0m) break;
            // Avval tanlangan guruhning shu oyi, keyin eski guruhlarning shu oydagi qarzi.
            for (var i = start; i < rows.Count; i++)
            {
                if (rows[i].Month != m) continue;
                var take = Math.Min(Math.Max(0m, rows[i].Remaining), left);
                if (take > 0m) { parts.Add(new Part(m, take)); left -= take; }
                break;
            }
            foreach (var o in due.Where(o => o.Month == m)
                         .OrderBy(o => o.GroupName, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.GroupId, StringComparer.Ordinal))
            {
                if (left <= 0m) break;
                var take = Math.Min(o.Remaining, left);
                parts.Add(new Part(m, take, o.GroupId, o.GroupName));
                left -= take;
            }
        }

        // Ortgani — tanlangan guruhning OXIRGI qatoriga (avans): pul hech qachon "taqsimlanmay" qolmaydi.
        if (left > 0m)
        {
            var last = rows[^1].Month;
            var idx = parts.FindIndex(p => p.GroupId is null && p.Month == last);
            if (idx >= 0) parts[idx] = parts[idx] with { Amount = parts[idx].Amount + left };
            else parts.Add(new Part(last, left));
        }
        return parts.Count == 0 ? single : parts;
    }

    /// <summary>Audit/izoh uchun qisqa matn: «2026-09: 20 000, 2026-10: 205 000» (eski guruh qismi — «2026-11 (A guruh): …»).</summary>
    public static string Describe(IEnumerable<Part> parts) =>
        string.Join(", ", parts.Select(p =>
            $"{p.Month}{(p.GroupId is null ? "" : $" ({p.GroupName ?? p.GroupId})")}: {AuditService.Money(p.Amount)}"));
}
