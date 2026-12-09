import { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import {
  attachCall,
  callDirectionLabels,
  callResultLabels,
  formatCallDuration,
  getCallDevices,
  getCallRecApp,
  uploadCallRecApp,
  type CallRecorderApp,
  getCallReport,
  getCalls,
  revokeCallDevice,
  type CallOperatorReport,
  type CallRecorderDevice,
  type CallRecordingItem,
} from '@/api/services/callRecordings'
import { getLeads } from '@/api/services/leads'
import type { Lead } from '@/types'
import { PageHeader } from '@/components/ui/PageHeader'
import { Modal } from '@/components/ui/Modal'
import { Button } from '@/components/ui/Button'
import { Input } from '@/components/ui/Input'
import { localIsoDate } from '@/lib/localDate'
import { formatPhone } from '@/lib/numberFormat'
import { apiErrorMessage, cn, formatDateTime } from '@/lib/utils'
import { usePerm } from '@/lib/permissions'
import { LeadCallsPanelRowAudio } from '@/components/callRecordings/LeadCallsPanel'

/**
 * «Qo'ng'iroqlar» (`/admin/leads/qongiroqlar`, `leads.calls`) — Call Center telefonidan kelgan qo'ng'iroqlar:
 * biriktirilmagan raqamlar (lidga bog'lash), javobsizlar (qayta qo'ng'iroq), operator hisoboti va telefonlar.
 * Qoidalar: .claude/rules/call-recordings.md.
 */
type Tab = 'unmatched' | 'missed' | 'report' | 'devices'
const TABS: { key: Tab; label: string }[] = [
  { key: 'unmatched', label: 'Biriktirilmagan' },
  { key: 'missed', label: 'Javobsiz' },
  { key: 'report', label: 'Hisobot' },
  { key: 'devices', label: 'Telefonlar' },
]

export function CallsPage() {
  const [params, setParams] = useSearchParams()
  const tab = (TABS.find((t) => t.key === params.get('tab'))?.key ?? 'unmatched') as Tab
  return (
    <div>
      <PageHeader
        title="Qo'ng'iroqlar"
        sub="Call Center telefonidagi ilova qo'ng'iroqlarni avtomatik yuboradi; yozuvlar yopiq Telegram kanalda saqlanadi."
      />
      <div className="mb-3 flex gap-1 rounded-xl bg-[#e9e9eb] p-1 sm:inline-flex">
        {TABS.map((t) => (
          <button
            key={t.key}
            type="button"
            onClick={() => setParams({ tab: t.key }, { replace: true })}
            className={cn(
              'h-8 flex-1 rounded-lg px-4 text-[13px] font-semibold sm:flex-none',
              tab === t.key ? 'bg-white text-black shadow-sm' : 'text-[#3c3c43]',
            )}
          >
            {t.label}
          </button>
        ))}
      </div>
      {tab === 'unmatched' && <CallList kind="unmatched" />}
      {tab === 'missed' && <CallList kind="missed" />}
      {tab === 'report' && <ReportTab />}
      {tab === 'devices' && <DevicesTab />}
    </div>
  )
}

function useRange() {
  const [from, setFrom] = useState(() => localIsoDate(new Date(Date.now() - 6 * 86400000)))
  const [to, setTo] = useState(() => localIsoDate(new Date()))
  return { from, to, setFrom, setTo }
}

function RangeInputs({ r }: { r: ReturnType<typeof useRange> }) {
  return (
    <div className="mb-3 flex flex-wrap items-end gap-2">
      <Input label="Dan" type="date" value={r.from} onChange={(e) => r.setFrom(e.target.value)} className="w-40" />
      <Input label="Gacha" type="date" value={r.to} onChange={(e) => r.setTo(e.target.value)} className="w-40" />
    </div>
  )
}

// ------------------------------------------------------------------ ro'yxatlar

function CallList({ kind }: { kind: 'unmatched' | 'missed' }) {
  const r = useRange()
  const [rows, setRows] = useState<CallRecordingItem[] | null>(null)
  const [error, setError] = useState('')
  const [attach, setAttach] = useState<CallRecordingItem | null>(null)
  const [openId, setOpenId] = useState<string | null>(null)

  const load = useCallback(() => {
    getCalls({ kind, from: r.from, to: r.to })
      .then((d) => {
        setRows(d)
        setError('')
      })
      .catch((e) => setError(apiErrorMessage(e, "Qo'ng'iroqlarni yuklab bo'lmadi")))
  }, [kind, r.from, r.to])
  useEffect(load, [load])

  return (
    <div>
      <RangeInputs r={r} />
      <p className="mb-2 text-[12.5px] text-[#6b7280]">
        {kind === 'unmatched'
          ? "Raqami hech bir lidga mos kelmagan qo'ng'iroqlar. Lidga bog'lasangiz, shu raqamning qolgan qo'ng'iroqlari ham bog'lanadi."
          : "Javob berilmagan kiruvchi qo'ng'iroqlar — qayta qo'ng'iroq qiling."}
      </p>
      {error && <p className="mb-2 text-sm text-red-600">{error}</p>}
      {!rows ? (
        <p className="py-8 text-center text-sm text-[#9e9e9e]">Yuklanmoqda…</p>
      ) : rows.length === 0 ? (
        <p className="py-8 text-center text-sm text-[#9e9e9e]">Bu davrda hech narsa yo'q.</p>
      ) : (
        <div className="overflow-hidden rounded-xl border border-[#e5e5ea] bg-white">
          {rows.map((c, i) => (
            <div key={c.id} className={cn(i > 0 && 'border-t border-[#e5e5ea]')}>
              <div className="flex flex-wrap items-center gap-3 px-3 py-2.5">
                <div className="min-w-0 flex-1">
                  <div className="text-[14px] font-semibold text-black">
                    {formatPhone(c.phone)}
                    {c.leadName && c.leadId && (
                      <Link to={`/admin/leads/${c.leadId}`} className="ml-2 text-[13px] font-normal text-[#007AFF]">
                        {c.leadName}
                      </Link>
                    )}
                  </div>
                  <div className="text-[12px] text-[#8e8e93]">
                    {callDirectionLabels[c.direction]}
                    {c.direction !== 'missed' && ` · ${formatCallDuration(c.durationSec)}`}
                    {c.result && ` · ${callResultLabels[c.result]}`} · {formatDateTime(c.startedAt)} · {c.operatorName}
                  </div>
                </div>
                {c.canListen && (
                  <Button variant="ghost" onClick={() => setOpenId(openId === c.id ? null : c.id)}>
                    {openId === c.id ? 'Yopish' : '▶ Tinglash'}
                  </Button>
                )}
                {!c.leadId && <Button variant="secondary" onClick={() => setAttach(c)}>Lidga bog'lash</Button>}
              </div>
              {openId === c.id && <LeadCallsPanelRowAudio call={c} />}
            </div>
          ))}
        </div>
      )}
      {attach && <AttachModal call={attach} onClose={() => setAttach(null)} onDone={() => { setAttach(null); load() }} />}
    </div>
  )
}

function AttachModal({ call, onClose, onDone }: { call: CallRecordingItem; onClose: () => void; onDone: () => void }) {
  const [leads, setLeads] = useState<Lead[] | null>(null)
  const [q, setQ] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    getLeads()
      .then(setLeads)
      .catch((e) => setError(apiErrorMessage(e, "Lidlarni yuklab bo'lmadi")))
  }, [])

  const found = useMemo(() => {
    if (!leads) return []
    const s = q.trim().toLowerCase()
    const digits = s.replace(/\D/g, '')
    if (s.length < 2) return []
    return leads
      .filter((l) => l.fullName.toLowerCase().includes(s) || (digits.length >= 4 && (l.phone ?? '').replace(/\D/g, '').includes(digits)))
      .slice(0, 20)
  }, [leads, q])

  const pick = async (lead: Lead) => {
    setBusy(true)
    setError('')
    try {
      await attachCall(call.id, lead.id)
      onDone()
    } catch (e) {
      setError(apiErrorMessage(e, "Bog'lab bo'lmadi"))
      setBusy(false)
    }
  }

  return (
    <Modal open onClose={onClose} title={`${formatPhone(call.phone)} — lidga bog'lash`}>
      <Input label="Lid ismi yoki telefoni" value={q} onChange={(e) => setQ(e.target.value)} autoFocus />
      {error && <p className="mt-2 text-sm text-red-600">{error}</p>}
      <div className="mt-3 max-h-80 overflow-y-auto">
        {!leads && !error && <p className="text-sm text-[#9e9e9e]">Yuklanmoqda…</p>}
        {found.map((l) => (
          <button
            key={l.id}
            type="button"
            disabled={busy}
            onClick={() => pick(l)}
            className="flex w-full items-center justify-between rounded-lg px-2 py-2 text-left hover:bg-black/[0.04] disabled:opacity-50"
          >
            <span className="text-[14px] text-black">{l.fullName}</span>
            <span className="text-[12px] text-[#8e8e93]">{formatPhone(l.phone)}</span>
          </button>
        ))}
        {leads && q.trim().length >= 2 && found.length === 0 && (
          <p className="text-sm text-[#9e9e9e]">Topilmadi. Yangi lid kerak bo'lsa — Call Center'da «Lid qo'shish».</p>
        )}
      </div>
    </Modal>
  )
}

// ------------------------------------------------------------------ hisobot

function ReportTab() {
  const r = useRange()
  const [rows, setRows] = useState<CallOperatorReport[] | null>(null)
  const [error, setError] = useState('')
  useEffect(() => {
    getCallReport(r.from, r.to)
      .then((d) => {
        setRows(d.operators)
        setError('')
      })
      .catch((e) => setError(apiErrorMessage(e, "Hisobotni yuklab bo'lmadi")))
  }, [r.from, r.to])

  const mb = (b: number) => (b / 1048576).toFixed(1)
  return (
    <div>
      <RangeInputs r={r} />
      {error && <p className="mb-2 text-sm text-red-600">{error}</p>}
      {!rows ? (
        <p className="py-8 text-center text-sm text-[#9e9e9e]">Yuklanmoqda…</p>
      ) : rows.length === 0 ? (
        <p className="py-8 text-center text-sm text-[#9e9e9e]">Bu davrda qo'ng'iroq yo'q.</p>
      ) : (
        <div className="overflow-x-auto rounded-xl border border-[#e5e5ea] bg-white">
          <table className="w-full text-[13px]">
            <thead className="bg-[#f9f9fb] text-left text-[12px] text-[#6b7280]">
              <tr>
                <th className="px-3 py-2">Operator</th>
                <th className="px-3 py-2 text-right">Jami</th>
                <th className="px-3 py-2 text-right">Chiquvchi</th>
                <th className="px-3 py-2 text-right">Kiruvchi</th>
                <th className="px-3 py-2 text-right">Javobsiz</th>
                <th className="px-3 py-2 text-right">Gaplashgan vaqt</th>
                {Object.entries(callResultLabels).map(([k, v]) => (
                  <th key={k} className="px-3 py-2 text-right">{v}</th>
                ))}
                <th className="px-3 py-2 text-right">Biriktirilmagan</th>
                <th className="px-3 py-2 text-right">Hajm, MB</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((o) => (
                <tr key={o.operatorId} className="border-t border-[#eeeeee]">
                  <td className="px-3 py-2 font-medium text-black">{o.operatorName}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{o.total}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{o.outgoing}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{o.incoming}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{o.missed}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{formatCallDuration(o.talkSec)}</td>
                  {Object.keys(callResultLabels).map((k) => (
                    <td key={k} className="px-3 py-2 text-right tabular-nums">{o.results[k as keyof typeof o.results] ?? 0}</td>
                  ))}
                  <td className="px-3 py-2 text-right tabular-nums">{o.unmatched}</td>
                  <td className="px-3 py-2 text-right tabular-nums">{mb(o.storedBytes)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}

// ------------------------------------------------------------------ telefonlar

function DevicesTab() {
  const [rows, setRows] = useState<CallRecorderDevice[] | null>(null)
  const [error, setError] = useState('')
  const load = useCallback(() => {
    getCallDevices()
      .then(setRows)
      .catch((e) => setError(apiErrorMessage(e, "Telefonlarni yuklab bo'lmadi")))
  }, [])
  useEffect(load, [load])

  const revoke = async (d: CallRecorderDevice) => {
    if (!window.confirm(`«${d.name}» telefonini uzasizmi? Ilova qayta login so'raydi.`)) return
    try {
      await revokeCallDevice(d.id)
      load()
    } catch (e) {
      alert(apiErrorMessage(e, "Uzib bo'lmadi"))
    }
  }

  return (
    <div>
      <AppReleaseCard />
      <p className="mb-2 text-[12.5px] text-[#6b7280]">
        Ilova xodimning CRM login/paroli bilan bir marta kiradi. Telefon yo'qolsa yoki almashsa — shu yerdan uzing.
      </p>
      {error && <p className="mb-2 text-sm text-red-600">{error}</p>}
      {!rows ? (
        <p className="py-8 text-center text-sm text-[#9e9e9e]">Yuklanmoqda…</p>
      ) : rows.length === 0 ? (
        <p className="py-8 text-center text-sm text-[#9e9e9e]">Hali hech qaysi telefon ulanmagan.</p>
      ) : (
        <div className="overflow-hidden rounded-xl border border-[#e5e5ea] bg-white">
          {rows.map((d, i) => (
            <div key={d.id} className={cn('flex items-center gap-3 px-3 py-2.5', i > 0 && 'border-t border-[#e5e5ea]')}>
              <div className="min-w-0 flex-1">
                <div className={cn('text-[14px] font-semibold', d.revokedAt ? 'text-[#8e8e93] line-through' : 'text-black')}>
                  {d.name} · {d.userName}
                </div>
                <div className="text-[12px] text-[#8e8e93]">
                  Oxirgi aloqa: {d.lastSeenAt ? formatDateTime(d.lastSeenAt) : '—'} · Oxirgi yuklash:{' '}
                  {d.lastUploadAt ? formatDateTime(d.lastUploadAt) : '—'}
                  {d.pending > 0 && ` · navbatda ${d.pending} ta`}
                  {d.appVersion && ` · ilova ${d.appVersion}`}
                </div>
              </div>
              {d.revokedAt ? (
                <span className="text-[12px] text-[#8e8e93]">Uzilgan</span>
              ) : (
                <Button variant="danger" onClick={() => revoke(d)}>Uzish</Button>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  )
}

/**
 * Ilova YANGILANISHI: shu yerga yangi APK yuklanadi — telefonlar 6 soat ichida (yoki «Yangilanishni tekshirish»
 * bilan darhol) o'zi yuklab oladi va «O'rnatish»ni so'raydi. Yuklash — `settings.channels` ruxsati (server ham tekshiradi).
 */
function AppReleaseCard() {
  const { can } = usePerm()
  const canUpload = can('settings.channels', 'edit')
  const [info, setInfo] = useState<CallRecorderApp | null | undefined>(undefined)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [done, setDone] = useState('')
  useEffect(() => {
    getCallRecApp()
      .then(setInfo)
      .catch((e) => setError(apiErrorMessage(e, "Ilova ma'lumotini olib bo'lmadi")))
  }, [])

  const onFile = async (file: File | undefined) => {
    if (!file) return
    setError('')
    setDone('')
    let code: number | undefined
    let name: string | undefined
    if (!/\d+\.\d+(?:\.\d+)?-\d+\.apk$/i.test(file.name)) {
      const raw = window.prompt("Fayl nomida versiya yo'q. Versiya raqamini kiriting (versionCode, masalan 3):")
      if (!raw) return
      code = Number(raw.trim())
      name = window.prompt('Versiya nomi (masalan 1.2.0):') ?? undefined
      if (!Number.isInteger(code) || code <= 0 || !name) {
        setError("Versiya noto'g'ri kiritildi")
        return
      }
    }
    setBusy(true)
    try {
      const res = await uploadCallRecApp(file, code, name)
      setInfo(res)
      setDone(`Yuklandi: ${res.versionName} — telefonlar o'zi yangilanadi`)
    } catch (e) {
      setError(apiErrorMessage(e, "APK yuklab bo'lmadi"))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="mb-4 rounded-xl border border-[#e5e5ea] bg-white px-3 py-3">
      <div className="flex flex-wrap items-center gap-3">
        <div className="min-w-0 flex-1">
          <div className="text-[14px] font-semibold text-black">Ilova versiyasi</div>
          <div className="text-[12px] text-[#8e8e93]">
            {info === undefined
              ? 'Yuklanmoqda…'
              : info
                ? `Serverda: ${info.versionName} (${info.versionCode}) · ${(info.size / 1048576).toFixed(1)} MB · ${formatDateTime(info.uploadedAt)}, ${info.uploadedBy}`
                : "Serverda hali ilova yo'q — yangi versiya yuklansa, telefonlar o'zi yangilanadi"}
          </div>
        </div>
        {canUpload && (
          <label className={cn('cursor-pointer rounded-lg bg-[#007aff] px-3 py-1.5 text-[13px] font-semibold text-white', busy && 'opacity-60')}>
            {busy ? 'Yuklanmoqda…' : 'Yangi versiya yuklash (.apk)'}
            <input
              type="file"
              accept=".apk,application/vnd.android.package-archive"
              className="hidden"
              disabled={busy}
              onChange={(e) => {
                void onFile(e.target.files?.[0])
                e.target.value = ''
              }}
            />
          </label>
        )}
      </div>
      {error && <p className="mt-2 text-[12.5px] text-red-600">{error}</p>}
      {done && <p className="mt-2 text-[12.5px] text-emerald-700">{done}</p>}
    </div>
  )
}
