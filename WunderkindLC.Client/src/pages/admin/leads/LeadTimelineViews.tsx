import { useEffect, useMemo, useRef, type ReactNode } from 'react'
import type { LeadEvent } from '@/types'
import { cn, formatDate } from '@/lib/utils'
import { eventTypeColors, eventTypeLabels } from './leadLabels'

/**
 * Lid sahifasining o'ng paneli — IZOHLAR va TARIX alohida (egasining talabi, 2026-12-10: «izohlar qismi chalkash,
 * qo'ng'iroq va izohlar alohida bo'lsin, o'qish oson bo'lsin»). Ilgari bitta «Umumiy» lentada izoh, bosqich,
 * topshiriq va qo'ng'iroq qatorlari aralash turardi. Qo'ng'iroqlar — o'z tabida (`LeadCallsPanel`).
 */

type DayGroup = { day: string; items: LeadEvent[] }

/** Eskisi tepada, yangisi pastda (yozish maydoni pastda) — kunlarga bo'lingan. */
function groupByDay(events: LeadEvent[]): DayGroup[] {
  const asc = [...events].sort((a, b) => (a.createdAt || '').localeCompare(b.createdAt || ''))
  const days: DayGroup[] = []
  for (const ev of asc) {
    const day = formatDate(ev.createdAt)
    const last = days[days.length - 1]
    if (last && last.day === day) last.items.push(ev)
    else days.push({ day, items: [ev] })
  }
  return days
}

const time = (iso: string) => (iso || '').slice(11, 16)

function DaySeparator({ day }: { day: string }) {
  return (
    <div className="my-4 flex items-center gap-3">
      <span className="h-px flex-1 bg-[#ececf0]" />
      <span className="rounded-full bg-[#f2f2f7] px-3 py-0.5 text-[11.5px] font-medium text-[#8e8e93]">{day}</span>
      <span className="h-px flex-1 bg-[#ececf0]" />
    </div>
  )
}

/** Har doim pastga suriladigan lenta konteyneri. */
function Scroller({ deps, children }: { deps: unknown; children: ReactNode }) {
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const el = ref.current
    if (el) el.scrollTop = el.scrollHeight
  }, [deps])
  return (
    <div ref={ref} className="min-h-0 flex-1 overflow-y-auto px-4 pb-4">
      {children}
    </div>
  )
}

const AVATAR_COLORS = ['bg-sky-100 text-sky-700', 'bg-violet-100 text-violet-700', 'bg-emerald-100 text-emerald-700',
  'bg-amber-100 text-amber-800', 'bg-rose-100 text-rose-700', 'bg-teal-100 text-teal-700']

function avatarColor(name: string) {
  let h = 0
  for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) >>> 0
  return AVATAR_COLORS[h % AVATAR_COLORS.length]
}

/** «Izohlar» — faqat xodimlar yozgan izohlar, xabar kartalari ko'rinishida (kim · soat · matn). */
export function LeadNotesFeed({ events }: { events: LeadEvent[] }) {
  const days = useMemo(() => groupByDay(events.filter((e) => e.type === 'note')), [events])
  return (
    <Scroller deps={days}>
      {days.length === 0 ? (
        <div className="py-14 text-center">
          <div className="text-[28px]">💬</div>
          <p className="mt-1 text-[13px] text-[#8e8e93]">Hali izoh yo'q — pastdan birinchisini yozing.</p>
        </div>
      ) : (
        days.map((g) => (
          <div key={g.day}>
            <DaySeparator day={g.day} />
            <ol className="space-y-3">
              {g.items.map((ev) => {
                const name = ev.actorName || 'Tizim'
                return (
                  <li key={ev.id} className="flex gap-2.5">
                    <span
                      className={cn(
                        'mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-[13px] font-bold',
                        avatarColor(name),
                      )}
                    >
                      {name.trim().charAt(0).toUpperCase()}
                    </span>
                    <div className="min-w-0 max-w-[680px] flex-1 rounded-2xl rounded-tl-md bg-[#f4f5f7] px-3.5 py-2.5">
                      <div className="flex items-baseline gap-2">
                        <span className="truncate text-[13px] font-semibold text-[#1c1c1e]">{name}</span>
                        <span className="shrink-0 text-[11.5px] text-[#8e8e93]">{time(ev.createdAt)}</span>
                      </div>
                      <p className="mt-0.5 whitespace-pre-wrap break-words text-[14px] leading-relaxed text-[#1c1c1e]">
                        {ev.text}
                      </p>
                    </div>
                  </li>
                )
              })}
            </ol>
          </div>
        ))
      )}
    </Scroller>
  )
}

const DOT: Partial<Record<LeadEvent['type'], string>> = {
  stage: 'bg-blue-500', call: 'bg-amber-500', trial: 'bg-violet-500', convert: 'bg-emerald-500',
  created: 'bg-slate-400', lost: 'bg-rose-500', restore: 'bg-sky-500', task: 'bg-orange-500',
  task_done: 'bg-emerald-500', task_cancel: 'bg-slate-400',
}

/** «Tarix» — tizim hodisalari (bosqich, sinov, topshiriq, qo'ng'iroq qaydi…) vertikal chiziqda. Izohlar bu yerda YO'Q. */
export function LeadHistoryLog({ events }: { events: LeadEvent[] }) {
  const days = useMemo(() => groupByDay(events.filter((e) => e.type !== 'note')), [events])
  return (
    <Scroller deps={days}>
      {days.length === 0 ? (
        <p className="py-14 text-center text-[13px] text-[#8e8e93]">Hozircha tarix yo'q.</p>
      ) : (
        days.map((g) => (
          <div key={g.day}>
            <DaySeparator day={g.day} />
            <ol className="relative ml-2 border-l border-[#e5e5ea]">
              {g.items.map((ev) => (
                <li key={ev.id} className="relative pb-3 pl-5 last:pb-0">
                  <span
                    className={cn('absolute -left-[5px] top-1.5 h-2.5 w-2.5 rounded-full ring-2 ring-white', DOT[ev.type] ?? 'bg-slate-400')}
                  />
                  <div className="flex flex-wrap items-center gap-x-2 gap-y-0.5">
                    <span className={cn('rounded px-1.5 py-px text-[10.5px] font-semibold', eventTypeColors[ev.type])}>
                      {eventTypeLabels[ev.type] ?? ev.type}
                    </span>
                    <span className="text-[11.5px] text-[#8e8e93]">
                      {time(ev.createdAt)}
                      {ev.actorName ? ` · ${ev.actorName}` : ''}
                    </span>
                  </div>
                  <p className="mt-0.5 whitespace-pre-wrap break-words text-[13px] leading-snug text-[#3a3a3c]">{ev.text}</p>
                </li>
              ))}
            </ol>
          </div>
        ))
      )}
    </Scroller>
  )
}
