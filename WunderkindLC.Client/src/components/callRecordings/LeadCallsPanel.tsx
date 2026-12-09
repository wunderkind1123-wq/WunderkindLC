import { useEffect, useRef, useState } from 'react'
import {
  callDirectionLabels,
  callResultLabels,
  formatCallDuration,
  getCallAudio,
  getLeadCalls,
  type CallRecordingItem,
} from '@/api/services/callRecordings'
import { apiErrorMessage, cn, formatDateTime } from '@/lib/utils'

/**
 * Lid kartasi → «Qo'ng'iroqlar» tabi (tasdiqlangan dizayn — «Klassik iOS», variant A).
 * Audio Telegram kanalda; ▶ bosilganda server orqali olinadi (bot tokeni brauzerga chiqmaydi).
 * Operator faqat O'Z qo'ng'iroqlarini tinglaydi; admin/boshliq — hammasini + «Telegram'da ochish».
 */
export function LeadCallsPanel({ leadId, onCount }: { leadId: string; onCount?: (n: number) => void }) {
  const [items, setItems] = useState<CallRecordingItem[] | null>(null)
  const [error, setError] = useState('')
  const [openId, setOpenId] = useState<string | null>(null)

  useEffect(() => {
    let alive = true
    getLeadCalls(leadId)
      .then((d) => {
        if (!alive) return
        setItems(d.items)
        onCount?.(d.total)
        const first = d.items.find((x) => x.canListen)
        setOpenId(first?.id ?? null)
      })
      .catch((e) => alive && setError(apiErrorMessage(e, "Qo'ng'iroqlarni yuklab bo'lmadi")))
    return () => {
      alive = false
    }
    // onCount — faqat sanoq uchun, qayta yuklashga sabab emas
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [leadId])

  if (error) return <p className="px-4 py-10 text-center text-[13px] text-red-600">{error}</p>
  if (!items) return <p className="px-4 py-10 text-center text-[13px] text-[#9e9e9e]">Yuklanmoqda…</p>
  if (items.length === 0)
    return (
      <p className="px-4 py-10 text-center text-[13px] text-[#9e9e9e]">
        Hozircha qo'ng'iroq yo'q. Call Center telefonidagi ilova qo'ng'iroqlarni shu yerga avtomatik qo'shadi.
      </p>
    )

  return (
    <div className="min-h-0 flex-1 overflow-y-auto bg-[#f2f2f7] px-3 py-3">
      <div className="overflow-hidden rounded-xl bg-white">
        {items.map((c, i) => (
          <CallRow
            key={c.id}
            call={c}
            open={openId === c.id}
            first={i === 0}
            onToggle={() => setOpenId(openId === c.id ? null : c.id)}
          />
        ))}
      </div>
    </div>
  )
}

function DirectionIcon({ dir }: { dir: CallRecordingItem['direction'] }) {
  const color = dir === 'missed' ? '#FF3B30' : dir === 'in' ? '#34C759' : '#007AFF'
  // Strelka: chiquvchi — yuqori-o'ngga, kiruvchi/javobsiz — pastki-chapga.
  const path = dir === 'out' ? 'M7 17L17 7M9 7h8v8' : 'M17 7L7 17M15 17H7V9'
  return (
    <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full" style={{ background: color + '1a' }}>
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke={color} strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round">
        <path d={path} />
      </svg>
    </span>
  )
}

function CallRow({ call, open, first, onToggle }: { call: CallRecordingItem; open: boolean; first: boolean; onToggle: () => void }) {
  const status =
    call.direction === 'missed' ? null
      : call.audio === 'stored' ? 'Saqlangan'
        : call.audio === 'pending' ? 'Yuklanmoqda'
          : call.audio === 'failed' ? 'Xato'
            : 'Yozuvsiz'
  return (
    <div className={cn(!first && 'border-t border-[#e5e5ea]')}>
      <button type="button" onClick={onToggle} className="flex w-full items-center gap-3 px-3 py-2.5 text-left hover:bg-black/[0.02]">
        <DirectionIcon dir={call.direction} />
        <div className="min-w-0 flex-1">
          <div className="flex items-baseline gap-2">
            <span className={cn('text-[14px] font-semibold', call.direction === 'missed' ? 'text-[#FF3B30]' : 'text-black')}>
              {callDirectionLabels[call.direction]}
            </span>
            {call.direction !== 'missed' && (
              <span className="text-[13px] tabular-nums text-[#8e8e93]">{formatCallDuration(call.durationSec)}</span>
            )}
            {call.result && (
              <span className="rounded-full bg-[#007AFF]/10 px-2 py-[1px] text-[11px] font-semibold text-[#007AFF]">
                {callResultLabels[call.result]}
              </span>
            )}
          </div>
          <div className="truncate text-[12px] text-[#8e8e93]">
            {formatDateTime(call.startedAt)} · {call.operatorName}
          </div>
        </div>
        {status && (
          <span className={cn('shrink-0 text-[11.5px]', call.audio === 'failed' ? 'text-[#FF3B30]' : 'text-[#8e8e93]')}>{status}</span>
        )}
        <svg width="8" height="13" viewBox="0 0 8 13" className={cn('shrink-0 transition-transform', open && 'rotate-90')}>
          <path d="M1.5 1.5l5 5-5 5" stroke="#c7c7cc" strokeWidth="2" fill="none" strokeLinecap="round" />
        </svg>
      </button>
      {open && <CallDetails call={call} />}
    </div>
  )
}

const SPEEDS = [1, 1.5, 2]

function CallDetails({ call }: { call: CallRecordingItem }) {
  const [url, setUrl] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [speed, setSpeed] = useState(1)
  const audioRef = useRef<HTMLAudioElement>(null)

  useEffect(() => () => {
    if (url) URL.revokeObjectURL(url)
  }, [url])

  useEffect(() => {
    if (audioRef.current) audioRef.current.playbackRate = speed
  }, [speed, url])

  const load = async () => {
    setLoading(true)
    setError('')
    try {
      const blob = await getCallAudio(call.id)
      setUrl(URL.createObjectURL(blob))
      setTimeout(() => audioRef.current?.play().catch(() => { /* brauzer avtoijroni to'xtatishi mumkin — foydalanuvchi ▶ bosadi */ }), 0)
    } catch (e) {
      setError(apiErrorMessage(e, "Yozuvni yuklab bo'lmadi"))
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="space-y-2.5 border-t border-[#f2f2f7] bg-[#fafafa] px-4 py-3">
      <div className="text-[12px] text-[#8e8e93]">{call.phone}</div>
      {call.canListen ? (
        url ? (
          <audio ref={audioRef} src={url} controls className="h-9 w-full" />
        ) : (
          <button
            type="button"
            onClick={load}
            disabled={loading}
            className="flex h-10 w-full items-center gap-3 rounded-xl bg-white px-3 text-[13px] font-semibold text-[#007AFF] shadow-[0_0_0_1px_#e5e5ea] disabled:opacity-60"
          >
            <span className="flex h-7 w-7 items-center justify-center rounded-full bg-[#007AFF] text-white">▶</span>
            {loading
              ? (call.ready ? 'Ochilmoqda…' : "Telegram'dan yuklanmoqda…")
              : call.ready ? 'Tinglash' : 'Yuklab olish va tinglash'}
          </button>
        )
      ) : call.direction !== 'missed' ? (
        <p className="text-[12.5px] text-[#8e8e93]">
          {call.audio === 'none' ? "Bu qo'ng'iroqning yozuvi yo'q."
            : call.audio === 'failed' ? `Yozuv saqlanmadi${call.error ? `: ${call.error}` : ''}.`
              : "Yozuvni faqat qo'ng'iroq qilgan operator va rahbariyat tinglaydi."}
        </p>
      ) : null}
      {call.canListen && !call.ready && !url && (
        <p className="text-[12px] text-[#8e8e93]">
          Yozuv arxivda (1 kundan eski) — bosilganda yuklab olinadi va yana 1 kun shu yerda tayyor turadi.
        </p>
      )}
      {error && <p className="text-[12.5px] text-red-600">{error}</p>}

      <div className="flex flex-wrap items-center gap-1.5">
        {url && (
          <>
            <div className="flex rounded-lg bg-[#e9e9eb] p-0.5">
              {SPEEDS.map((s) => (
                <button
                  key={s}
                  type="button"
                  onClick={() => setSpeed(s)}
                  className={cn('h-6 rounded-md px-2.5 text-[12px] font-semibold', speed === s ? 'bg-white text-black shadow-sm' : 'text-[#3c3c43]')}
                >
                  {s}×
                </button>
              ))}
            </div>
            <a
              href={url}
              download={`qongiroq-${call.startedAt.slice(0, 16).replace(/[:T]/g, '-')}.ogg`}
              className="h-7 rounded-lg px-2.5 text-[12px] font-semibold leading-7 text-[#007AFF] hover:bg-[#007AFF]/10"
            >
              Faylni saqlash
            </a>
          </>
        )}
        {call.telegramUrl && (
          <a
            href={call.telegramUrl}
            target="_blank"
            rel="noreferrer"
            className="h-7 rounded-lg px-2.5 text-[12px] font-semibold leading-7 text-[#007AFF] hover:bg-[#007AFF]/10"
          >
            Telegram'da ochish ↗
          </a>
        )}
        {call.canListen && (
          <span className="h-7 cursor-not-allowed rounded-lg px-2.5 text-[12px] leading-7 text-[#c7c7cc]" title="Keyingi bosqichda">
            Matnga aylantirish · keyin
          </span>
        )}
      </div>

      {call.note && (
        <div className="rounded-xl bg-white px-3 py-2 text-[13px] text-black shadow-[0_0_0_1px_#e5e5ea]">
          <div className="mb-0.5 text-[11px] font-semibold uppercase tracking-wide text-[#8e8e93]">Izoh</div>
          {call.note}
        </div>
      )}
    </div>
  )
}

/** Ro'yxat qatori ostidagi pleyer (Qo'ng'iroqlar sahifasi) — lid kartasidagi bilan bir xil. */
export const LeadCallsPanelRowAudio = CallDetails
