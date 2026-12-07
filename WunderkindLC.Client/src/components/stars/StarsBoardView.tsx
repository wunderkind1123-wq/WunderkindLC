import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { AlertCircle, Check, Gift, Loader2, Plus, Settings2, Star, Trophy, X } from 'lucide-react'
import {
  STAR_PARTS,
  fmtStars,
  starsMonthLabel,
  type StarConfig,
  type StarRow,
  type StarsBoard,
  type StarsBoardApi,
} from '@/api/services/stars'
import { NumberInput } from '@/components/ui/NumberInput'
import { apiErrorMessage, cn } from '@/lib/utils'
import { todayIso } from '@/lib/month'

/**
 * «YULDUZLAR» TAXTASI — ustoz portali va admin hisobotida BITTA komponent (`.claude/rules/stars.md` §7):
 * «Reyting» (podium + ro'yxat, ▲▼), «Mukofotlar» (zinapoya + «berildi» belgisi, oy g'oliblari), «Sozlamalar»
 * (ball miqdorlari, mukofotlar, oylik sovg'alar). Raqamlarni server hisoblaydi — bu yerda faqat chiziladi.
 */
type Tab = 'board' | 'rewards' | 'settings'

export function StarsBoardView({ groupId, api, header }: { groupId: string; api: StarsBoardApi; header?: ReactNode }) {
  const [tab, setTab] = useState<Tab>('board')
  const [period, setPeriod] = useState<string>(() => todayIso().slice(0, 7))
  const [res, setRes] = useState<{ key: string; data: StarsBoard | null; error: string | null } | null>(null)
  const key = `${groupId}|${period}`

  const reload = useCallback(() => {
    let on = true
    api
      .load(groupId, period)
      .then((data) => on && setRes({ key, data, error: null }))
      .catch((e) => on && setRes((prev) => ({ key, data: prev?.data ?? null, error: apiErrorMessage(e, "Ma'lumotni yuklab bo'lmadi") })))
    return () => {
      on = false
    }
  }, [api, groupId, period, key])

  useEffect(() => reload(), [reload])

  const data = res?.key === key ? res.data : null
  const error = res?.key === key ? res.error : null
  const loading = res?.key !== key

  return (
    <div className="space-y-3">
      {header}
      <div className="flex gap-1 overflow-x-auto border-b border-line">
        <TabBtn on={tab === 'board'} onClick={() => setTab('board')} icon={Trophy} label="Reyting" />
        <TabBtn on={tab === 'rewards'} onClick={() => setTab('rewards')} icon={Gift} label="Mukofotlar" />
        <TabBtn on={tab === 'settings'} onClick={() => setTab('settings')} icon={Settings2} label="Sozlamalar" />
      </div>

      {error && <ErrorLine text={error} />}
      {loading && !data ? (
        <div className="space-y-2">
          {[0, 1, 2].map((i) => (
            <div key={i} className="skeleton h-[64px] rounded-xl" />
          ))}
        </div>
      ) : !data ? null : tab === 'board' ? (
        <BoardTab data={data} period={period} onPeriod={setPeriod} />
      ) : tab === 'rewards' ? (
        <RewardsTab data={data} api={api} onChanged={reload} onPeriod={setPeriod} />
      ) : (
        <SettingsTab key={data.config.updatedAt ?? 'default'} data={data} api={api} onSaved={reload} />
      )}
    </div>
  )
}

/* ============================== Reyting ============================== */

const MEDAL = ['', 'bg-amber-400 text-amber-950', 'bg-slate-400 text-white', 'bg-orange-400 text-orange-950']
const POD_BG = ['', 'bg-amber-50 border-amber-200', 'bg-slate-50 border-slate-200', 'bg-orange-50 border-orange-200']

function BoardTab({ data, period, onPeriod }: { data: StarsBoard; period: string; onPeriod: (p: string) => void }) {
  const scored = data.rows.filter((r) => r.total > 0)
  const max = Math.max(1, ...data.rows.map((r) => r.total))
  const showDelta = data.lessons > 1 && data.period !== 'all'
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-end justify-between gap-2">
        <div>
          <h2 className="text-[16px] font-extrabold text-ink">
            {data.period === 'all' ? 'Umumiy reyting' : `${data.periodLabel} reytingi`}
          </h2>
          <p className="text-[12.5px] text-mute">
            {data.lessons} ta dars{data.lastLesson ? ` · oxirgi dars: ${dayLabel(data.lastLesson)}` : ''}
          </p>
        </div>
        <PeriodPicker months={data.months} value={period} onChange={onPeriod} />
      </div>

      {data.rows.length === 0 ? (
        <Empty title="Guruhda o'quvchi yo'q" text="Faol o'quvchilar shu yerda ko'rinadi." />
      ) : scored.length === 0 ? (
        <Empty
          title="Hali ball yo'q"
          text="Davomat sahifasida darsni belgilang va uy vazifasi ✓ hamda faollik ★ qo'ying — ballar shu yerda paydo bo'ladi."
        />
      ) : (
        <>
          {scored.length >= 3 && <Podium rows={scored.slice(0, 3)} />}
          <Legend />
          <ol className="space-y-1.5">
            {data.rows.map((r) => (
              <BoardRow key={r.studentId} r={r} max={max} showDelta={showDelta} />
            ))}
          </ol>
          {showDelta && (
            <p className="text-[12px] text-mute">
              ▲▼ — oxirgi dars ({dayLabel(data.lastLesson!)}) natijasida o'rin qanchaga o'zgargani.
            </p>
          )}
          <RulesNote cfg={data.config} />
        </>
      )}
    </div>
  )
}

function Podium({ rows }: { rows: StarRow[] }) {
  const order = [rows[1], rows[0], rows[2]]
  return (
    <div className="grid grid-cols-[1fr_1.15fr_1fr] items-end gap-2">
      {order.map((r, i) => {
        const place = [2, 1, 3][i]
        return (
          <div
            key={r.studentId}
            className={cn('flex min-w-0 flex-col items-center gap-1 rounded-xl border px-2 pb-3 text-center', POD_BG[place], place === 1 ? 'pt-5' : 'pt-3')}
          >
            <span className={cn('flex items-center justify-center rounded-full font-extrabold', MEDAL[place], place === 1 ? 'h-11 w-11 text-[18px]' : 'h-9 w-9 text-[15px]')}>
              {r.rank}
            </span>
            <span className="line-clamp-2 break-words text-[13.5px] font-extrabold leading-tight text-slate-800">{r.fullName}</span>
            <span className={cn('font-extrabold text-slate-900', place === 1 ? 'text-[24px]' : 'text-[19px]')}>
              {fmtStars(r.total)}
              <small className="ml-0.5 text-[11px] font-bold text-slate-500">ball</small>
            </span>
            {r.reward && <RewardChip name={r.reward} />}
          </div>
        )
      })}
    </div>
  )
}

function BoardRow({ r, max, showDelta }: { r: StarRow; max: number; showDelta: boolean }) {
  const tip = STAR_PARTS.map((p) => `${p.label} ${fmtStars(r[p.key])}`).join(' · ')
  let delta: ReactNode = null
  if (showDelta) {
    if (r.isNew || r.prevRank == null) delta = <span className="text-[11.5px] font-bold text-brand-600">yangi</span>
    else if (r.prevRank > r.rank) delta = <span className="text-[11.5px] font-bold text-emerald-600">▲ {r.prevRank - r.rank}</span>
    else if (r.prevRank < r.rank) delta = <span className="text-[11.5px] font-bold text-red-500">▼ {r.rank - r.prevRank}</span>
    else delta = <span className="text-[11.5px] font-bold text-mute">–</span>
  }
  return (
    <li className="grid grid-cols-[30px_1fr_auto] items-center gap-2.5 rounded-xl border border-line bg-white px-3 py-2.5 sm:grid-cols-[38px_1fr_auto]">
      <span className="text-center text-[15px] font-extrabold text-ink">{r.rank}</span>
      <div className="min-w-0 space-y-1">
        <div className="flex flex-wrap items-center gap-1.5">
          <span className="break-words text-[14px] font-bold text-ink">{r.fullName}</span>
          {r.status === 'trial' && <span className="rounded bg-sky-50 px-1.5 text-[11px] font-semibold text-sky-700">sinov</span>}
          {r.reward && <RewardChip name={r.reward} />}
        </div>
        <div className="flex h-[7px] overflow-hidden rounded-full bg-paper2" title={tip} aria-label={tip}>
          {STAR_PARTS.map((p) => (
            <span key={p.key} style={{ width: `${(r[p.key] / max) * 100}%`, background: p.color }} />
          ))}
        </div>
        <p className="text-[11.5px] text-mute">
          {r.attended}/{r.held} dars qatnashgan
          {r.nextReward && ` · «${r.nextReward.name}»gacha ${fmtStars(Math.max(0, r.nextReward.pts - r.allTimeTotal))} ball`}
        </p>
      </div>
      <div className="flex flex-col items-end">
        <b className="text-[17px] font-extrabold text-ink">{fmtStars(r.total)}</b>
        {delta}
      </div>
    </li>
  )
}

function Legend() {
  return (
    <div className="flex flex-wrap gap-x-3 gap-y-1 text-[12px] text-mute">
      {STAR_PARTS.map((p) => (
        <span key={p.key} className="inline-flex items-center gap-1.5">
          <i className="inline-block h-2.5 w-2.5 rounded-sm" style={{ background: p.color }} />
          {p.label}
        </span>
      ))}
    </div>
  )
}

function RulesNote({ cfg }: { cfg: StarConfig }) {
  const p = cfg.points
  return (
    <p className="rounded-lg bg-brand-50 px-3 py-2 text-[12.5px] text-ink">
      Ballar: kelgan +{p.present}, o'z vaqtida +{p.punctual}, uy vazifasi +{p.homeworkDone} (qisman +{p.homeworkPartial}),
      faollik 0–{p.participationMax} ★, har test 100% uchun +{p.testMax}.
    </p>
  )
}

function PeriodPicker({ months, value, onChange }: { months: string[]; value: string; onChange: (v: string) => void }) {
  const isAll = value === 'all'
  const monthValue = isAll ? months[0] ?? value : value
  return (
    <div className="flex items-center gap-1.5">
      <div className="inline-flex overflow-hidden rounded-lg border border-line bg-paper2">
        <button
          type="button"
          aria-pressed={!isAll}
          onClick={() => onChange(monthValue)}
          className={cn('h-8 px-3 text-[12.5px] font-bold', !isAll ? 'bg-brand-600 text-white' : 'text-mute')}
        >
          Oylik
        </button>
        <button
          type="button"
          aria-pressed={isAll}
          onClick={() => onChange('all')}
          className={cn('h-8 border-l border-line px-3 text-[12.5px] font-bold', isAll ? 'bg-brand-600 text-white' : 'text-mute')}
        >
          Umumiy
        </button>
      </div>
      {!isAll && months.length > 1 && (
        <select
          aria-label="Oy"
          value={value}
          onChange={(e) => onChange(e.target.value)}
          className="h-8 rounded-lg border border-line bg-white px-2 text-[12.5px] font-bold text-ink"
        >
          {months.map((m) => (
            <option key={m} value={m}>
              {starsMonthLabel(m)}
            </option>
          ))}
        </select>
      )}
    </div>
  )
}

/* ============================== Mukofotlar ============================== */

function RewardsTab({
  data,
  api,
  onChanged,
  onPeriod,
}: {
  data: StarsBoard
  api: StarsBoardApi
  onChanged: () => void
  onPeriod: (p: string) => void
}) {
  const [busy, setBusy] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const toggle = async (studentId: string, pts: number, given: boolean) => {
    const k = `${studentId}|${pts}`
    setBusy(k)
    setError(null)
    try {
      await api.setGiven(data.groupId, studentId, pts, given)
      onChanged()
    } catch (e) {
      setError(apiErrorMessage(e, "Saqlab bo'lmadi"))
    } finally {
      setBusy(null)
    }
  }

  const pending = data.ladder.reduce((n, l) => n + l.holders.filter((h) => !h.given).length, 0)

  return (
    <div className="space-y-3">
      {error && <ErrorLine text={error} />}
      <Card
        title="Ball yig'ib olinadigan mukofotlar"
        sub="O'quvchining guruhdagi UMUMIY bali pog'onaga yetganda. Mukofotni topshirgach belgilang."
        badge={pending > 0 ? `${pending} ta berilmagan` : undefined}
      >
        {data.ladder.length === 0 ? (
          <p className="text-[13px] text-mute">Mukofotlar sozlanmagan — «Sozlamalar» bo'limida qo'shing.</p>
        ) : (
          <div className="divide-y divide-line">
            {data.ladder.map((l) => (
              <div key={l.pts} className="space-y-2 py-3 first:pt-0 last:pb-0">
                <div className="flex items-center justify-between gap-2">
                  <b className="text-[14px] text-ink">{l.name}</b>
                  <RewardChip name={`${l.pts} ball`} />
                </div>
                {l.holders.length === 0 ? (
                  <p className="text-[12.5px] text-mute">Hali hech kim yetmagan.</p>
                ) : (
                  <div className="flex flex-wrap gap-1.5">
                    {l.holders.map((h) => {
                      const k = `${h.studentId}|${l.pts}`
                      return (
                        <button
                          key={h.studentId}
                          type="button"
                          disabled={busy === k}
                          onClick={() => toggle(h.studentId, l.pts, !h.given)}
                          title={h.given ? `Berilgan: ${h.givenAt ?? ''}${h.givenBy ? ` · ${h.givenBy}` : ''}. Bosing — belgini olib tashlash` : 'Bosing — «berildi» deb belgilash'}
                          className={cn(
                            'inline-flex items-center gap-1.5 rounded-full border px-3 py-1.5 text-[13px] font-semibold transition-colors disabled:opacity-60',
                            h.given ? 'border-emerald-300 bg-emerald-50 text-emerald-700' : 'border-amber-300 bg-amber-50 text-amber-800',
                          )}
                        >
                          {busy === k ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : h.given ? <Check className="h-3.5 w-3.5" /> : <Gift className="h-3.5 w-3.5" />}
                          {h.fullName}
                          <span className="text-[11.5px] font-medium opacity-80">{h.given ? 'berildi' : 'berilmagan'}</span>
                        </button>
                      )
                    })}
                  </div>
                )}
              </div>
            ))}
          </div>
        )}
      </Card>

      <Card
        title={data.period === 'all' ? 'Oy g\'oliblari' : `${data.periodLabel}: oy g'oliblari`}
        sub="Oy oxirida birinchi uchta o'rin egasi taqdirlanadi."
      >
        {data.period === 'all' ? (
          <button type="button" onClick={() => onPeriod(data.months[0])} className="text-[13px] font-semibold text-brand-600">
            Oyni tanlash →
          </button>
        ) : data.winners.length === 0 ? (
          <p className="text-[13px] text-mute">Bu oyda hali ball yo'q.</p>
        ) : (
          <ol className="space-y-1.5">
            {data.winners.map((w) => (
              <li key={w.studentId} className="flex items-center gap-2.5 rounded-lg bg-paper2 px-3 py-2">
                <span className={cn('flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-[14px] font-extrabold', MEDAL[w.rank] ?? 'bg-slate-200')}>
                  {w.rank}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-[14px] font-bold text-ink">{w.fullName}</span>
                  {w.prize && <span className="block truncate text-[12px] text-mute">{w.prize}</span>}
                </span>
                <b className="text-[15px] text-ink">{fmtStars(w.total)}</b>
              </li>
            ))}
          </ol>
        )}
      </Card>
    </div>
  )
}

/* ============================== Sozlamalar ============================== */

const POINT_FIELDS: { key: keyof StarConfig['points']; label: string; hint: string; max: number; min: number }[] = [
  { key: 'present', label: 'Darsga kelgani', hint: 'kech kelgan ham kelgan', max: 50, min: 0 },
  { key: 'punctual', label: "O'z vaqtida kelgani", hint: 'kechikmagan bo\'lsa', max: 50, min: 0 },
  { key: 'homeworkDone', label: 'Uy vazifasi bajarilgan', hint: '✓', max: 50, min: 0 },
  { key: 'homeworkPartial', label: 'Uy vazifasi qisman', hint: '½', max: 50, min: 0 },
  { key: 'participationMax', label: 'Faollik (eng ko\'p ★)', hint: 'har ★ = 1 ball, 1–5', max: 5, min: 1 },
  { key: 'testMax', label: 'Test 100% uchun', hint: 'natija foiziga qarab', max: 200, min: 0 },
]

type DraftReward = { pts: number | null; name: string }

function SettingsTab({ data, api, onSaved }: { data: StarsBoard; api: StarsBoardApi; onSaved: () => void }) {
  const c = data.config
  const [points, setPoints] = useState<Record<string, number | null>>({ ...c.points })
  const [rewards, setRewards] = useState<DraftReward[]>(c.rewards.map((r) => ({ ...r })))
  const [prizes, setPrizes] = useState<string[]>([0, 1, 2].map((i) => c.prizes[i] ?? ''))
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [saved, setSaved] = useState(false)

  const save = async () => {
    setSaving(true)
    setError(null)
    setSaved(false)
    try {
      await api.saveSettings(data.groupId, {
        points: Object.fromEntries(POINT_FIELDS.map((f) => [f.key, points[f.key] ?? 0])) as unknown as StarConfig['points'],
        rewards: rewards.filter((r) => r.name.trim() || r.pts).map((r) => ({ pts: r.pts ?? 0, name: r.name.trim() })),
        prizes,
      })
      setSaved(true)
      onSaved()
    } catch (e) {
      setError(apiErrorMessage(e, "Sozlamani saqlab bo'lmadi"))
    } finally {
      setSaving(false)
    }
  }

  const inputCls = 'h-9 w-20 rounded-lg border border-line bg-white px-2 text-right text-[14px] font-bold text-ink outline-none focus:border-brand-600'

  return (
    <div className="space-y-3">
      {c.isDefault && (
        <p className="rounded-lg bg-brand-50 px-3 py-2 text-[12.5px] text-ink">
          Hozir standart sozlama ishlayapti. O'zgartirib saqlasangiz — faqat shu guruhga qo'llanadi.
        </p>
      )}
      <Card title="Ball tizimi" sub="O'zgarish shu guruhning barcha darslariga qayta hisoblanadi.">
        <div className="grid gap-2 sm:grid-cols-2">
          {POINT_FIELDS.map((f) => (
            <label key={f.key} className="flex items-center justify-between gap-3 rounded-lg border border-line bg-paper2 px-3 py-2">
              <span className="min-w-0">
                <span className="block text-[13.5px] font-bold text-ink">{f.label}</span>
                <span className="block text-[11.5px] text-mute">{f.hint}</span>
              </span>
              <NumberInput
                as="input"
                className={inputCls}
                inputMode="numeric"
                value={points[f.key]}
                onChange={(v) => setPoints((p) => ({ ...p, [f.key]: v }))}
                aria-label={f.label}
              />
            </label>
          ))}
        </div>
      </Card>

      <Card title="Mukofotlar zinapoyasi" sub="Umumiy ball shu miqdorga yetganda o'quvchi mukofot oladi (ko'pi bilan 10 ta).">
        <div className="space-y-2">
          {rewards.map((r, i) => (
            <div key={i} className="grid grid-cols-[84px_1fr_auto] items-center gap-2">
              <NumberInput
                as="input"
                className={cn(inputCls, 'w-full')}
                inputMode="numeric"
                placeholder="Ball"
                value={r.pts}
                onChange={(v) => setRewards((rs) => rs.map((x, j) => (j === i ? { ...x, pts: v } : x)))}
                aria-label="Ball"
              />
              <input
                value={r.name}
                maxLength={100}
                placeholder="Masalan: Stiker"
                onChange={(e) => setRewards((rs) => rs.map((x, j) => (j === i ? { ...x, name: e.target.value } : x)))}
                className="h-9 min-w-0 rounded-lg border border-line bg-white px-2.5 text-[14px] text-ink outline-none focus:border-brand-600"
                aria-label="Mukofot nomi"
              />
              <button
                type="button"
                onClick={() => setRewards((rs) => rs.filter((_, j) => j !== i))}
                className="flex h-9 w-9 items-center justify-center rounded-lg border border-line text-mute hover:bg-red-50 hover:text-red-600"
                aria-label="O'chirish"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
          ))}
          {rewards.length < 10 && (
            <button
              type="button"
              onClick={() => setRewards((rs) => [...rs, { pts: (Math.max(0, ...rs.map((x) => x.pts ?? 0)) || 0) + 30, name: '' }])}
              className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-dashed border-line px-3 text-[13px] font-semibold text-brand-600 hover:bg-brand-50"
            >
              <Plus className="h-4 w-4" /> Mukofot qo'shish
            </button>
          )}
        </div>
      </Card>

      <Card title="Oy g'oliblari sovg'alari" sub="Oyning 1–3-o'rinlari uchun (bo'sh qoldirsa ham bo'ladi).">
        <div className="space-y-2">
          {prizes.map((p, i) => (
            <input
              key={i}
              value={p}
              maxLength={150}
              placeholder={`${i + 1}-o'rin sovg'asi`}
              onChange={(e) => setPrizes((ps) => ps.map((x, j) => (j === i ? e.target.value : x)))}
              className="h-9 w-full rounded-lg border border-line bg-white px-2.5 text-[14px] text-ink outline-none focus:border-brand-600"
              aria-label={`${i + 1}-o'rin sovg'asi`}
            />
          ))}
        </div>
      </Card>

      {error && <ErrorLine text={error} />}
      <div className="sticky bottom-0 z-10 -mx-1 flex flex-wrap items-center justify-end gap-x-3 gap-y-1 rounded-xl border border-line bg-white px-3 py-2 shadow-sm">
        {saved && <span className="text-[13px] font-semibold text-emerald-600">Saqlandi ✓</span>}
        {c.updatedAt && !saved && (
          <span className="min-w-0 flex-1 text-[11.5px] leading-tight text-mute">
            Oxirgi o'zgarish: {c.updatedAt}
            {c.updatedBy ? ` · ${c.updatedBy}` : ''}
          </span>
        )}
        <button
          type="button"
          disabled={saving}
          onClick={save}
          className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-brand-600 px-5 text-[14px] font-bold text-white hover:bg-brand-700 disabled:opacity-60"
        >
          {saving ? <Loader2 className="h-4 w-4 animate-spin" /> : <Check className="h-4 w-4" />}
          Saqlash
        </button>
      </div>
    </div>
  )
}

/* ============================== umumiy ============================== */

function TabBtn({ on, onClick, icon: Icon, label }: { on: boolean; onClick: () => void; icon: typeof Star; label: string }) {
  return (
    <button
      type="button"
      role="tab"
      aria-selected={on}
      onClick={onClick}
      className={cn(
        'inline-flex shrink-0 items-center gap-1 border-b-[3px] px-2 pb-2 pt-1 text-[13px] font-bold sm:gap-1.5 sm:px-3 sm:text-[13.5px]',
        on ? 'border-brand-600 text-ink' : 'border-transparent text-mute hover:text-ink',
      )}
    >
      <Icon className="h-4 w-4" /> {label}
    </button>
  )
}

function Card({ title, sub, badge, children }: { title: string; sub?: string; badge?: string; children: ReactNode }) {
  return (
    <section className="rounded-xl border border-line bg-white p-3.5 sm:p-4">
      <div className="mb-3 flex flex-wrap items-start justify-between gap-2">
        <div>
          <h3 className="text-[14.5px] font-extrabold text-ink">{title}</h3>
          {sub && <p className="text-[12.5px] text-mute">{sub}</p>}
        </div>
        {badge && <span className="rounded-full bg-amber-100 px-2.5 py-0.5 text-[12px] font-bold text-amber-800">{badge}</span>}
      </div>
      {children}
    </section>
  )
}

function RewardChip({ name }: { name: string }) {
  return (
    <span className="inline-flex max-w-full items-center gap-1 rounded-full bg-brand-50 px-2 py-0.5 text-[11.5px] font-bold leading-tight text-brand-600">
      <Star className="h-3 w-3 shrink-0 fill-current" /> <span className="truncate">{name}</span>
    </span>
  )
}

function Empty({ title, text }: { title: string; text: string }) {
  return (
    <div className="rounded-xl border border-line bg-white px-4 py-8 text-center">
      <Star className="mx-auto mb-2 h-8 w-8 text-amber-400" />
      <p className="text-[15px] font-bold text-ink">{title}</p>
      <p className="mx-auto mt-1 max-w-md text-[13px] text-mute">{text}</p>
    </div>
  )
}

function ErrorLine({ text }: { text: string }) {
  return (
    <p className="flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2 text-[13px] text-red-600">
      <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {text}
    </p>
  )
}

const MONTHS_GEN = ['yanvar', 'fevral', 'mart', 'aprel', 'may', 'iyun', 'iyul', 'avgust', 'sentabr', 'oktabr', 'noyabr', 'dekabr']
/** "2026-11-05" → "5-noyabr". */
function dayLabel(iso: string): string {
  const [, m, d] = iso.split('-')
  return `${+d}-${MONTHS_GEN[+m - 1] ?? ''}`
}
