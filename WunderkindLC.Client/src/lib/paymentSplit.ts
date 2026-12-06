/**
 * TO'LOVNI OYLARGA TAQSIMLASH — serverdagi `PaymentMonthSplit.Allocate` ning AYNAN nusxasi (faqat KO'RSATISH:
 * to'lov oynasida "Taqsimlanadi: …" qatori). Haqiqiy taqsimotni SERVER qiladi (`PaymentIntake`), shuning uchun
 * qoida o'zgarsa ikkalasi BIRGA o'zgaradi — `lib/__tests__/paymentSplit.test.ts` serverdagi
 * `PaymentMonthSplitTests` holatlarini takrorlaydi.
 *
 * Qoida: tanlangan oydan boshlab har oy (per-guruh hisob qatori) o'z QOLDIG'ICHA oladi, oxirgi qatordan ortgani
 * o'sha oxirgi qatorda qoladi (avans). Summa tanlangan oy qoldig'iga sig'sa, tanlangan oy ro'yxatda bo'lmasa yoki
 * uning qoldig'i 0 bo'lsa (to'langan oy ATAYIN tanlangan) — bitta qism, tanlangan oyda.
 *
 * ESKI GURUHLAR QARZI (2026-12-07): `others` — o'quvchi chiqib ketgan guruhlardagi muddati kelgan qarz (server
 * `GroupLedger.otherDue`). Har oy ICHIDA tanlangan guruh qatoridan KEYIN to'lanadi, ya'ni keyingi oyga o'tishdan
 * OLDIN; bunday qism `groupId`/`groupName` bilan (o'sha eski guruhga yoziladi).
 */
export interface SplitRow {
  month: string
  remaining: number
}

export interface OtherDueRow {
  groupId: string
  groupName: string
  month: string
  remaining: number
}

export interface SplitPart {
  month: string
  amount: number
  /** Faqat eski guruh qarzini yopgan qismda. */
  groupId?: string
  groupName?: string
}

export function splitPayment(rows: SplitRow[], selected: string, amount: number, others: OtherDueRow[] = []): SplitPart[] {
  const single = [{ month: selected, amount }]
  const start = rows.findIndex((r) => r.month === selected)
  if (start < 0 || rows[start].remaining <= 0 || amount <= rows[start].remaining) return single

  const due = others.filter((o) => o.remaining > 0 && o.month >= selected)
  const months = [...new Set([...rows.slice(start).map((r) => r.month), ...due.map((o) => o.month)])].sort()

  const parts: SplitPart[] = []
  let left = amount
  for (const m of months) {
    if (left <= 0) break
    // Avval tanlangan guruhning shu oyi, keyin eski guruhlarning shu oydagi qarzi.
    const own = rows.slice(start).find((r) => r.month === m)
    if (own) {
      const take = Math.min(Math.max(0, own.remaining), left)
      if (take > 0) {
        parts.push({ month: m, amount: take })
        left -= take
      }
    }
    const inMonth = due
      .filter((o) => o.month === m)
      .sort(
        (a, b) =>
          a.groupName.localeCompare(b.groupName, undefined, { sensitivity: 'base' }) ||
          (a.groupId < b.groupId ? -1 : a.groupId > b.groupId ? 1 : 0),
      )
    for (const o of inMonth) {
      if (left <= 0) break
      const take = Math.min(o.remaining, left)
      parts.push({ month: m, amount: take, groupId: o.groupId, groupName: o.groupName })
      left -= take
    }
  }

  // Ortgani — tanlangan guruhning OXIRGI qatoriga (avans).
  if (left > 0) {
    const last = rows[rows.length - 1].month
    const idx = parts.findIndex((p) => !p.groupId && p.month === last)
    if (idx >= 0) parts[idx] = { ...parts[idx], amount: parts[idx].amount + left }
    else parts.push({ month: last, amount: left })
  }
  return parts.length === 0 ? single : parts
}

/** «Noy 2026 — 196 000 so'm · Noy 2026 (Bekzodbek …) — 125 000 so'm» uchun bitta qism yorlig'i. */
export function splitPartLabel(p: SplitPart, formatMonth: (m: string) => string, formatMoney: (n: number) => string): string {
  return `${formatMonth(p.month)}${p.groupName ? ` (${p.groupName})` : ''} — ${formatMoney(p.amount)}`
}
