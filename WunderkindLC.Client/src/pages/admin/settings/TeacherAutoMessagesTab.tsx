import { useEffect, useMemo, useState } from 'react'
import { Plus, RotateCcw, X } from 'lucide-react'
import {
  getTeacherAutoMessages,
  saveTeacherAutoMessage,
  type TeacherAutoMessage,
  type TeacherAutoMessagesContext,
} from '@/api/services/teacherAutoMessages'
import { Button } from '@/components/ui/Button'
import { Loader } from '@/components/ui/Loader'
import { Time24Input } from '@/components/ui/Input'
import { apiErrorMessage, cn } from '@/lib/utils'

const WEEKDAYS: { n: number; label: string }[] = [
  { n: 1, label: 'Du' },
  { n: 2, label: 'Se' },
  { n: 3, label: 'Ch' },
  { n: 4, label: 'Pa' },
  { n: 5, label: 'Ju' },
  { n: 6, label: 'Sh' },
  { n: 7, label: 'Ya' },
]

/**
 * Sozlamalar → Avtoxabarlar → «Ustozlar» (2026-11-30, egasi): ustozlarga ketadigan HAR xabar — qachon, kimga, qaysi
 * shart bilan; yoqish/o'chirish, vaqt/daqiqa/hafta kunlari va matn. Har karta o'zi saqlanadi (xato — kartaning o'zida,
 * kiritilgan qiymat qoladi: error-visibility.md). Server katalogi — `TeacherMessageCatalog`.
 */
export function TeacherAutoMessagesTab({ canEdit }: { canEdit: boolean }) {
  const [items, setItems] = useState<TeacherAutoMessage[] | null>(null)
  const [context, setContext] = useState<TeacherAutoMessagesContext | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let alive = true
    getTeacherAutoMessages()
      .then((r) => {
        if (!alive) return
        setItems(r.items)
        setContext(r.context)
      })
      .catch((e) => alive && setError(apiErrorMessage(e, "Ustozlar avtoxabarlarini yuklab bo'lmadi")))
    return () => {
      alive = false
    }
  }, [])

  const sections = useMemo(() => {
    const m = new Map<string, TeacherAutoMessage[]>()
    for (const it of items ?? []) m.set(it.section, [...(m.get(it.section) ?? []), it])
    return [...m.entries()]
  }, [items])

  if (error) return <p className="text-sm text-red-600">{error}</p>
  if (!items || !context) return <Loader label="Yuklanmoqda..." />

  const replace = (saved: TeacherAutoMessage) =>
    setItems((prev) => (prev ?? []).map((x) => (x.key === saved.key ? saved : x)))

  return (
    <div className="space-y-6">
      {sections.map(([section, list]) => (
        <section key={section} className="space-y-3">
          <h3 className="text-[15px] font-semibold text-[#333]">{section}</h3>
          {section === 'Davomat' && (
            <p className="rounded-lg bg-slate-50 px-3 py-2 text-xs leading-relaxed text-slate-500">
              Davomat intizomi: <b>{context.disciplineEnabled ? 'yoqilgan' : "o'chiq"}</b>
              {context.disciplineEnabled && (
                <>
                  {' '}
                  · jarima:{' '}
                  <b>
                    {context.fineEnabled
                      ? context.fineMode === 'daily'
                        ? `kunlik (${context.dailyDeadline} gacha)`
                        : `har dars uchun (dars boshidan ${context.deadlineMinutes} daqiqa)`
                      : "o'chiq"}
                  </b>
                </>
              )}
              . Jarima summasi va muddati — Sozlamalar → O'quv → Jurnal va davomat → «Davomat intizomi».
            </p>
          )}
          {list.map((it) => (
            <MessageCard key={it.key} item={it} canEdit={canEdit} onSaved={replace} />
          ))}
        </section>
      ))}
    </div>
  )
}

interface Draft {
  enabled: boolean
  times: string[]
  minutes: string
  weekdays: number[]
  template: string
}

const toDraft = (it: TeacherAutoMessage): Draft => ({
  enabled: it.enabled,
  times: it.times.length > 0 || it.timesMax === 0 ? it.times : [''],
  minutes: it.minutes.join(', '),
  weekdays: it.weekdays,
  template: it.template || it.defaultTemplate,
})

function MessageCard({
  item,
  canEdit,
  onSaved,
}: {
  item: TeacherAutoMessage
  canEdit: boolean
  onSaved: (saved: TeacherAutoMessage) => void
}) {
  const [draft, setDraft] = useState<Draft>(() => toDraft(item))
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [savedMsg, setSavedMsg] = useState(false)
  const initial = useMemo(() => JSON.stringify(toDraft(item)), [item])
  const dirty = JSON.stringify(draft) !== initial
  const set = (p: Partial<Draft>) => {
    setDraft((d) => ({ ...d, ...p }))
    setSavedMsg(false)
  }

  const save = async () => {
    const parts = draft.minutes.split(',').map((x) => x.trim()).filter(Boolean)
    if (parts.some((x) => !/^\d+$/.test(x))) {
      setError('Daqiqalar raqam bilan, vergul orqali yoziladi (masalan: 15, 30)')
      return
    }
    setSaving(true)
    setError(null)
    try {
      const saved = await saveTeacherAutoMessage(item.key, {
        enabled: draft.enabled,
        times: draft.times.filter(Boolean),
        minutes: parts.map(Number),
        weekdays: draft.weekdays,
        template: draft.template,
      })
      onSaved(saved)
      setDraft(toDraft(saved))
      setSavedMsg(true)
    } catch (e) {
      setError(apiErrorMessage(e, "Saqlab bo'lmadi"))
    } finally {
      setSaving(false)
    }
  }

  return (
    <div
      className={cn(
        'rounded-xl border p-4 transition-colors',
        draft.enabled ? 'border-brand-300 bg-white' : 'border-slate-200 bg-slate-50/60',
      )}
    >
      <div className="flex items-start gap-3">
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-semibold text-slate-800">{item.title}</span>
            <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[11px] text-slate-500">{item.channel}</span>
          </div>
          <dl className="mt-2 grid gap-1 text-xs text-slate-600 sm:grid-cols-[80px_1fr]">
            <dt className="text-slate-400">Qachon</dt>
            <dd>{item.when}</dd>
            <dt className="text-slate-400">Kimga</dt>
            <dd>{item.who}</dd>
            {item.condition !== '—' && (
              <>
                <dt className="text-slate-400">Shart</dt>
                <dd>{item.condition}</dd>
              </>
            )}
          </dl>
        </div>
        <button
          type="button"
          role="switch"
          aria-checked={draft.enabled}
          aria-label={draft.enabled ? "O'chirish" : 'Yoqish'}
          disabled={!canEdit}
          onClick={() => set({ enabled: !draft.enabled })}
          className={cn(
            'relative mt-0.5 inline-flex h-6 w-11 shrink-0 items-center rounded-full transition-colors disabled:opacity-50',
            draft.enabled ? 'bg-brand-500' : 'bg-slate-300',
          )}
        >
          <span
            className={cn(
              'inline-block h-5 w-5 rounded-full bg-white shadow transition-transform',
              draft.enabled ? 'translate-x-5' : 'translate-x-0.5',
            )}
          />
        </button>
      </div>

      <fieldset disabled={!canEdit} className="mt-3 space-y-3">
        {item.timesMax > 0 && (
          <div className="flex flex-wrap items-center gap-2">
            <span className="w-28 text-sm text-slate-600">{item.timesMax > 1 ? 'Vaqtlar' : 'Vaqt'}</span>
            {draft.times.map((t, i) => (
              <span key={i} className="inline-flex items-center gap-1 rounded-lg bg-slate-100 px-2 py-1">
                <Time24Input
                  value={t}
                  onChange={(v) => set({ times: draft.times.map((x, j) => (j === i ? v : x)) })}
                />
                {draft.times.length > 1 && (
                  <button
                    type="button"
                    aria-label="Vaqtni olib tashlash"
                    onClick={() => set({ times: draft.times.filter((_, j) => j !== i) })}
                    className="text-slate-400 hover:text-red-500"
                  >
                    <X className="h-3.5 w-3.5" />
                  </button>
                )}
              </span>
            ))}
            {draft.times.length < item.timesMax && (
              <button
                type="button"
                onClick={() => set({ times: [...draft.times, ''] })}
                className="inline-flex items-center gap-1 rounded-lg border border-dashed border-slate-300 px-2 py-1 text-xs text-slate-500 hover:border-brand-400 hover:text-brand-600"
              >
                <Plus className="h-3.5 w-3.5" /> vaqt
              </button>
            )}
          </div>
        )}

        {item.minutesMax > 0 && (
          <label className="flex flex-wrap items-center gap-2">
            <span className="text-sm text-slate-600">{item.minutesLabel}</span>
            <input
              value={draft.minutes}
              onChange={(e) => set({ minutes: e.target.value })}
              inputMode="numeric"
              placeholder="15, 30"
              className="w-40 rounded-lg border border-slate-200 px-2.5 py-1.5 text-sm outline-none focus:border-brand-400 focus:ring-2 focus:ring-brand-100"
            />
            <span className="text-xs text-slate-400">
              vergul bilan, {item.minutesMin}–{item.minutesMaxValue}, ko'pi bilan {item.minutesMax} ta
            </span>
          </label>
        )}

        {item.hasWeekdays && (
          <div className="flex flex-wrap items-center gap-2">
            <span className="w-28 text-sm text-slate-600">Hafta kunlari</span>
            {WEEKDAYS.map((d) => {
              const on = draft.weekdays.includes(d.n)
              return (
                <button
                  key={d.n}
                  type="button"
                  aria-pressed={on}
                  onClick={() =>
                    set({
                      weekdays: on
                        ? draft.weekdays.filter((x) => x !== d.n)
                        : [...draft.weekdays, d.n].sort((a, b) => a - b),
                    })
                  }
                  className={cn(
                    'h-8 w-9 rounded-lg border text-xs font-medium',
                    on ? 'border-brand-400 bg-brand-50 text-brand-700' : 'border-slate-200 bg-white text-slate-500',
                  )}
                >
                  {d.label}
                </button>
              )
            })}
          </div>
        )}

        {item.templateLabel && (
          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2">
              <span className="text-sm text-slate-600">
                {item.templateLabel}
                {item.templateLabel === 'Sarlavha' && (
                  <span className="text-xs text-slate-400"> — ro'yxat/tafsilot ostidan o'zi qo'shiladi</span>
                )}
              </span>
              {draft.template !== item.defaultTemplate && (
                <button
                  type="button"
                  onClick={() => set({ template: item.defaultTemplate })}
                  className="inline-flex items-center gap-1 text-xs text-slate-500 hover:text-brand-600"
                >
                  <RotateCcw className="h-3 w-3" /> Standart matn
                </button>
              )}
            </div>
            <textarea
              value={draft.template}
              onChange={(e) => set({ template: e.target.value })}
              rows={item.templateLabel === 'Sarlavha' ? 1 : 2}
              maxLength={1000}
              className="w-full resize-y rounded-lg border border-slate-200 px-3 py-2 text-sm outline-none focus:border-brand-400 focus:ring-2 focus:ring-brand-100"
            />
            {item.tokens.length > 0 && (
              <div className="flex flex-wrap gap-1.5">
                {item.tokens.map((t) => (
                  <button
                    key={t.token}
                    type="button"
                    title={t.label}
                    onClick={() => set({ template: `${draft.template}${draft.template.endsWith(' ') ? '' : ' '}${t.token}` })}
                    className="rounded-md bg-slate-100 px-2 py-0.5 font-mono text-[11px] text-slate-600 hover:bg-brand-50 hover:text-brand-700"
                  >
                    {t.token} <span className="font-sans text-slate-400">{t.label}</span>
                  </button>
                ))}
              </div>
            )}
          </div>
        )}
      </fieldset>

      {(canEdit && (dirty || error || savedMsg)) || item.updatedByName ? (
        <div className="mt-3 flex flex-wrap items-center justify-end gap-3">
          {item.updatedByName && item.updatedAt && !dirty && (
            <span className="mr-auto text-[11px] text-slate-400">
              Oxirgi o'zgarish: {item.updatedByName}, {new Date(item.updatedAt).toLocaleDateString('ru-RU')}
            </span>
          )}
          {error && <span className="text-sm text-red-600">{error}</span>}
          {savedMsg && !dirty && <span className="text-sm text-emerald-600">Saqlandi</span>}
          {canEdit && dirty && (
            <>
              <Button variant="secondary" onClick={() => { setDraft(toDraft(item)); setError(null) }} disabled={saving}>
                Bekor qilish
              </Button>
              <Button onClick={save} disabled={saving}>
                {saving ? 'Saqlanmoqda...' : 'Saqlash'}
              </Button>
            </>
          )}
        </div>
      ) : null}
    </div>
  )
}
