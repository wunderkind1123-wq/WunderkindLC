import { useEffect, useMemo, useState } from 'react'
import { AlertCircle, Check, Loader2, Search, Settings2, Star } from 'lucide-react'
import type { Teacher } from '@/types'
import { getTeachers } from '@/api/services/teachers'
import {
  adminStarsApi,
  fmtStars,
  getStarsAccess,
  getStarsOverview,
  setStarsAccess,
  starsMonthLabel,
  type StarsMode,
  type StarsOverview,
  type StarsOverviewRow,
} from '@/api/services/stars'
import { PageHeader } from '@/components/ui/PageHeader'
import { Button } from '@/components/ui/Button'
import { Modal } from '@/components/ui/Modal'
import { StarsBoardView } from '@/components/stars/StarsBoardView'
import { usePerm } from '@/lib/permissions'
import { todayIso } from '@/lib/month'
import { apiErrorMessage, cn } from '@/lib/utils'

/**
 * HISOBOTLAR → «YULDUZLAR» (`/admin/hisobotlar/yulduzlar`, ruxsat `classes.rating`; `.claude/rules/stars.md` §7).
 * Har guruh bo'yicha oy yetakchisi, o'rtacha ball va berilmagan mukofotlar; qator bosilsa — guruh taxtasi (ustoz
 * ko'radigan bilan BIR XIL komponent). «Kimlar uchun yoqilgan» — o'chiq / sinov (tanlangan ustozlar) / hamma.
 */
export function StarsReportPage() {
  const { can } = usePerm()
  const canEdit = can('classes.rating', 'edit')
  const [month, setMonth] = useState(() => todayIso().slice(0, 7))
  const [res, setRes] = useState<{ month: string; data: StarsOverview | null; error: string | null } | null>(null)
  const [tick, setTick] = useState(0)
  const [accessOpen, setAccessOpen] = useState(false)
  const [open, setOpen] = useState<StarsOverviewRow | null>(null)
  const [onlyEnabled, setOnlyEnabled] = useState(true)

  useEffect(() => {
    let on = true
    getStarsOverview(month)
      .then((data) => on && setRes({ month, data, error: null }))
      .catch((e) => on && setRes((p) => ({ month, data: p?.data ?? null, error: apiErrorMessage(e, "Hisobotni yuklab bo'lmadi") })))
    return () => {
      on = false
    }
  }, [month, tick])

  const data = res?.data ?? null
  const months = useMemo(() => lastMonths(12), [])
  const rows = (data?.groups ?? []).filter((g) => !onlyEnabled || g.enabled)

  return (
    <div>
      <PageHeader
        title="Yulduzlar"
        sub="O'quvchilar o'yin ballari: davomat, o'z vaqtida kelish, uy vazifasi, faollik va testlar. Rasmiy reytingga ta'sir qilmaydi."
        actions={
          canEdit ? (
            <Button variant="secondary" onClick={() => setAccessOpen(true)}>
              <Settings2 className="h-4 w-4" /> Kimlar uchun yoqilgan
            </Button>
          ) : undefined
        }
      />

      {data && <ModeBanner data={data} canEdit={canEdit} onOpen={() => setAccessOpen(true)} />}

      <div className="mb-3 flex flex-wrap items-center gap-2">
        <select
          value={month}
          onChange={(e) => setMonth(e.target.value)}
          className="h-9 rounded-lg border border-slate-200 bg-white px-2.5 text-[13.5px] font-semibold"
          aria-label="Oy"
        >
          {months.map((m) => (
            <option key={m} value={m}>
              {starsMonthLabel(m)}
            </option>
          ))}
        </select>
        <label className="inline-flex items-center gap-2 text-[13px] text-slate-600">
          <input type="checkbox" checked={onlyEnabled} onChange={(e) => setOnlyEnabled(e.target.checked)} />
          Faqat yoqilgan guruhlar
        </label>
      </div>

      {res?.error && (
        <p className="mb-3 flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2 text-[13px] text-red-600">
          <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {res.error}
        </p>
      )}

      {/* Telefonda — kartochkalar (jadval yonga siljib, yetakchi va mukofot ustunlari ko'rinmay qolardi). */}
      <div className="space-y-2 sm:hidden">
        {rows.map((g) => (
          <button
            key={g.groupId}
            type="button"
            onClick={() => setOpen(g)}
            className="block w-full rounded-xl border border-slate-200 bg-white px-3.5 py-3 text-left active:bg-slate-50"
          >
            <div className="flex items-start justify-between gap-2">
              <div className="min-w-0">
                <p className="text-[14.5px] font-bold text-slate-800">
                  {g.groupName}
                  {!g.enabled && <span className="ml-1.5 rounded bg-slate-100 px-1.5 text-[11px] font-medium text-slate-500">o'chiq</span>}
                </p>
                <p className="text-[12.5px] text-slate-500">
                  {g.teacherName || '—'} · {g.students} o'quvchi · {g.lessons} dars
                </p>
              </div>
              {g.rewardsPending > 0 && (
                <span className="shrink-0 rounded-full bg-amber-100 px-2 py-0.5 text-[11.5px] font-bold text-amber-800">
                  {g.rewardsPending} mukofot
                </span>
              )}
            </div>
            <div className="mt-2 flex items-center justify-between gap-2 text-[13px]">
              <span className="min-w-0 truncate">
                <Star className="mr-1 inline h-3.5 w-3.5 fill-amber-400 text-amber-400" />
                {g.leaderName ? (
                  <>
                    {g.leaderName} <b className="text-amber-600">{fmtStars(g.leaderTotal)}</b>
                  </>
                ) : (
                  <span className="text-slate-400">hali ball yo'q</span>
                )}
              </span>
              <span className="shrink-0 text-slate-500">o'rtacha {fmtStars(g.average)}</span>
            </div>
          </button>
        ))}
        {data && rows.length === 0 && (
          <p className="rounded-xl border border-slate-200 bg-white px-3 py-6 text-center text-[13px] text-slate-500">
            {onlyEnabled ? "Hali hech bir guruhda «Yulduzlar» yoqilmagan." : "Guruh yo'q."}
          </p>
        )}
      </div>

      <div className="hidden overflow-x-auto rounded-xl border border-slate-200 bg-white sm:block">
        <table className="w-full min-w-[760px] text-[13.5px]">
          <thead>
            <tr className="border-b border-slate-200 text-left text-[11.5px] uppercase tracking-wide text-slate-500">
              <th className="px-3 py-2.5">Guruh</th>
              <th className="px-3 py-2.5">Ustoz</th>
              <th className="px-3 py-2.5 text-right">O'quvchi</th>
              <th className="px-3 py-2.5 text-right">Dars</th>
              <th className="px-3 py-2.5">Oy yetakchisi</th>
              <th className="px-3 py-2.5 text-right">O'rtacha ball</th>
              <th className="px-3 py-2.5 text-right">Berilmagan mukofot</th>
            </tr>
          </thead>
          <tbody>
            {res?.month !== month && !data ? (
              <tr>
                <td colSpan={7} className="px-3 py-8 text-center text-slate-400">
                  <Loader2 className="mx-auto h-5 w-5 animate-spin" />
                </td>
              </tr>
            ) : rows.length === 0 ? (
              <tr>
                <td colSpan={7} className="px-3 py-8 text-center text-slate-500">
                  {onlyEnabled ? "Hali hech bir guruhda «Yulduzlar» yoqilmagan — «Kimlar uchun yoqilgan» tugmasini bosing." : "Guruh yo'q."}
                </td>
              </tr>
            ) : (
              rows.map((g) => (
                <tr
                  key={g.groupId}
                  onClick={() => setOpen(g)}
                  className="cursor-pointer border-b border-slate-100 last:border-0 hover:bg-slate-50"
                >
                  <td className="px-3 py-2.5 font-semibold text-slate-800">
                    {g.groupName}
                    {!g.enabled && <span className="ml-1.5 rounded bg-slate-100 px-1.5 text-[11px] font-medium text-slate-500">o'chiq</span>}
                  </td>
                  <td className="px-3 py-2.5 text-slate-600">{g.teacherName || '—'}</td>
                  <td className="px-3 py-2.5 text-right">{g.students}</td>
                  <td className="px-3 py-2.5 text-right">{g.lessons}</td>
                  <td className="px-3 py-2.5">
                    {g.leaderName ? (
                      <span>
                        {g.leaderName} <b className="text-amber-600">{fmtStars(g.leaderTotal)}</b>
                      </span>
                    ) : (
                      <span className="text-slate-400">—</span>
                    )}
                  </td>
                  <td className="px-3 py-2.5 text-right">{fmtStars(g.average)}</td>
                  <td className="px-3 py-2.5 text-right">
                    {g.rewardsPending > 0 ? (
                      <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[12px] font-bold text-amber-800">{g.rewardsPending}</span>
                    ) : (
                      <span className="text-slate-400">0</span>
                    )}
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <Modal open={!!open} onClose={() => { setOpen(null); setTick((t) => t + 1) }} title={open ? `${open.groupName} — Yulduzlar` : ''} size="lg">
        {open && <StarsBoardView groupId={open.groupId} api={adminStarsApi} />}
      </Modal>

      {accessOpen && (
        <AccessModal
          onClose={() => setAccessOpen(false)}
          onSaved={() => {
            setAccessOpen(false)
            setTick((t) => t + 1)
          }}
        />
      )}
    </div>
  )
}

function ModeBanner({ data, canEdit, onOpen }: { data: StarsOverview; canEdit: boolean; onOpen: () => void }) {
  const text =
    data.mode === 'all'
      ? 'Hamma ustozlar uchun yoqilgan.'
      : data.mode === 'off'
        ? "O'chiq — ustozlar ham, o'quvchilar ham ko'rmaydi."
        : data.pilotTeachers.length === 0
          ? 'Sinov rejimi — hali ustoz tanlanmagan, hech kimda ko\'rinmaydi.'
          : `Sinov rejimi: ${data.pilotTeachers.map((t) => t.fullName).join(', ')}.`
  return (
    <div className={cn('mb-3 flex flex-wrap items-center gap-2 rounded-lg px-3 py-2 text-[13px]', data.mode === 'off' ? 'bg-slate-100 text-slate-700' : 'bg-amber-50 text-amber-900')}>
      <Star className="h-4 w-4 shrink-0" />
      <span className="flex-1">{text}</span>
      {canEdit && (
        <button type="button" onClick={onOpen} className="font-semibold text-brand-600">
          O'zgartirish
        </button>
      )}
    </div>
  )
}

function AccessModal({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const [mode, setMode] = useState<StarsMode | null>(null)
  const [ids, setIds] = useState<Set<string>>(new Set())
  const [teachers, setTeachers] = useState<Teacher[] | null>(null)
  const [q, setQ] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    getStarsAccess()
      .then((a) => {
        setMode(a.mode)
        setIds(new Set(a.pilotTeacherIds))
      })
      .catch((e) => setError(apiErrorMessage(e, "Sozlamani yuklab bo'lmadi")))
    getTeachers()
      .then((ts) => setTeachers(ts.filter((t) => !t.isArchived)))
      .catch((e) => setError(apiErrorMessage(e, "Ustozlar ro'yxatini yuklab bo'lmadi")))
  }, [])

  const save = async () => {
    if (!mode) return
    setSaving(true)
    setError(null)
    try {
      await setStarsAccess(mode, [...ids])
      onSaved()
    } catch (e) {
      setError(apiErrorMessage(e, "Saqlab bo'lmadi"))
    } finally {
      setSaving(false)
    }
  }

  const list = (teachers ?? [])
    .filter((t) => !q || t.fullName.toLowerCase().includes(q.toLowerCase()))
    .sort((a, b) => Number(ids.has(b.id)) - Number(ids.has(a.id)) || a.fullName.localeCompare(b.fullName))

  const MODES: { v: StarsMode; label: string; sub: string }[] = [
    { v: 'off', label: "O'chiq", sub: 'Hech kimda ko\'rinmaydi' },
    { v: 'pilot', label: 'Sinov', sub: 'Faqat tanlangan ustozlar va ularning o\'quvchilari' },
    { v: 'all', label: 'Hamma', sub: 'Barcha ustozlar va o\'quvchilar' },
  ]

  return (
    <Modal
      open
      onClose={() => !saving && onClose()}
      title="«Yulduzlar» kimlar uchun yoqilgan"
      size="md"
      footer={
        <>
          <Button variant="secondary" disabled={saving} onClick={onClose}>
            Bekor qilish
          </Button>
          <Button disabled={saving || !mode} onClick={save}>
            {saving ? <Loader2 className="h-4 w-4 animate-spin" /> : <Check className="h-4 w-4" />} Saqlash
          </Button>
        </>
      }
    >
      {!mode ? (
        <div className="py-6 text-center text-slate-400">
          <Loader2 className="mx-auto h-5 w-5 animate-spin" />
        </div>
      ) : (
        <div className="space-y-3">
          <div className="grid gap-2 sm:grid-cols-3">
            {MODES.map((m) => (
              <button
                key={m.v}
                type="button"
                onClick={() => setMode(m.v)}
                aria-pressed={mode === m.v}
                className={cn(
                  'rounded-xl border px-3 py-2.5 text-left',
                  mode === m.v ? 'border-brand-600 bg-brand-50 ring-2 ring-brand-100' : 'border-slate-200 hover:border-brand-300',
                )}
              >
                <span className="block text-[14px] font-bold text-slate-800">{m.label}</span>
                <span className="block text-[12px] text-slate-500">{m.sub}</span>
              </button>
            ))}
          </div>

          {mode === 'pilot' && (
            <div className="space-y-2">
              <p className="text-[13px] font-semibold text-slate-700">
                Sinovdagi ustozlar ({ids.size} ta) — ularning guruhlarida davomat ekranida ✓ va ★ chiqadi
              </p>
              <div className="relative">
                <Search className="pointer-events-none absolute left-2.5 top-2.5 h-4 w-4 text-slate-400" />
                <input
                  value={q}
                  onChange={(e) => setQ(e.target.value)}
                  placeholder="Ustozni qidirish"
                  className="h-9 w-full rounded-lg border border-slate-200 pl-8 pr-2 text-[13.5px]"
                />
              </div>
              <div className="max-h-64 space-y-0.5 overflow-y-auto rounded-lg border border-slate-200 p-1">
                {teachers === null ? (
                  <p className="p-3 text-center text-slate-400">Yuklanmoqda…</p>
                ) : (
                  list.map((t) => (
                    <label key={t.id} className="flex cursor-pointer items-center gap-2 rounded-md px-2 py-1.5 text-[13.5px] hover:bg-slate-50">
                      <input
                        type="checkbox"
                        checked={ids.has(t.id)}
                        onChange={(e) =>
                          setIds((prev) => {
                            const n = new Set(prev)
                            if (e.target.checked) n.add(t.id)
                            else n.delete(t.id)
                            return n
                          })
                        }
                      />
                      {t.fullName}
                    </label>
                  ))
                )}
              </div>
            </div>
          )}
          {error && (
            <p className="flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2 text-[13px] text-red-600">
              <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {error}
            </p>
          )}
        </div>
      )}
    </Modal>
  )
}

function lastMonths(n: number): string[] {
  const [y, m] = todayIso().slice(0, 7).split('-').map(Number)
  return Array.from({ length: n }, (_, i) => {
    const d = new Date(y, m - 1 - i, 1)
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`
  })
}
