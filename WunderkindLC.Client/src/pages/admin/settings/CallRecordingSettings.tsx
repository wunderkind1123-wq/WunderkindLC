import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Card } from '@/components/ui/Card'
import { Button } from '@/components/ui/Button'
import { Input } from '@/components/ui/Input'
import { checkCallRecChannel, getCallRecSettings, saveCallRecSettings } from '@/api/services/callRecordings'
import { apiErrorMessage } from '@/lib/utils'

/**
 * «Qo'ng'iroq yozuvlari» kanali (.claude/rules/call-recordings.md): Call Center telefonidan kelgan yozuvlar shu YOPIQ
 * Telegram kanalga saqlanadi, serverdagi nusxa o'chiriladi. BAZA boti (backup yuboradigan) kanalda ADMIN bo'lishi shart.
 */
export function CallRecordingSettings() {
  const [channelId, setChannelId] = useState('')
  const [info, setInfo] = useState<{ botConfigured: boolean; pending: number; failed: number } | null>(null)
  const [status, setStatus] = useState<'idle' | 'saving' | 'saved'>('idle')
  const [error, setError] = useState('')
  const [check, setCheck] = useState<{ status: string; message: string } | null>(null)
  const [checking, setChecking] = useState(false)

  useEffect(() => {
    getCallRecSettings()
      .then((d) => {
        setChannelId(d.channelId)
        setInfo(d)
      })
      .catch((e) => setError(apiErrorMessage(e, "Sozlamani yuklab bo'lmadi")))
  }, [])

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault()
    setStatus('saving')
    setError('')
    try {
      await saveCallRecSettings(channelId.trim())
      setStatus('saved')
    } catch (err) {
      setError(apiErrorMessage(err, "Saqlab bo'lmadi"))
      setStatus('idle')
    }
  }

  const runCheck = async () => {
    setChecking(true)
    setCheck(null)
    try {
      setCheck(await checkCallRecChannel(channelId.trim()))
    } catch (err) {
      setCheck({ status: 'error', message: apiErrorMessage(err, "Tekshirib bo'lmadi") })
    } finally {
      setChecking(false)
    }
  }

  return (
    <Card title="Qo'ng'iroq yozuvlari kanali">
      <p className="mb-4 text-sm text-slate-400">
        Call Center telefonidagi ilova yozuvlarni serverga yuboradi, server ularni darhol shu yopiq Telegram
        kanalga joylaydi. Tinglash nusxasi serverda 1 kun turadi, eskisi CRM'da «Yuklab olish» bilan kanaldan olib kelinadi — kanalga kirish shart emas. Kanal yarating, BAZA botini (backup yuboradigan) unga
        <b> admin</b> qilib qo'shing va kanal id'sini kiriting (u <code className="rounded bg-slate-100 px-1">-100</code> bilan
        boshlanadi — kanaldagi istalgan postni @userinfobot ga forward qilib bilish mumkin).
      </p>
      <form onSubmit={onSubmit} className="max-w-2xl space-y-3">
        <Input
          label="Kanal id'si"
          placeholder="-1001234567890"
          value={channelId}
          onChange={(e) => {
            setChannelId(e.target.value)
            setStatus('idle')
            setCheck(null)
          }}
          autoComplete="off"
        />
        {check && (
          <p className={check.status === 'ok' ? 'text-sm text-emerald-700' : 'text-sm text-amber-700'}>{check.message}</p>
        )}
        {info && (
          <p className="text-xs text-slate-500">
            {!info.botConfigured && 'Baza boti tokeni (BACKUP_BOT_TOKEN) sozlanmagan — yozuvlar yuborilmaydi. '}
            Navbatda: {info.pending} ta{info.failed > 0 ? ` · saqlanmagan: ${info.failed} ta` : ''}
          </p>
        )}
        <div className="flex items-center gap-2">
          <Button type="submit" disabled={status === 'saving'}>
            {status === 'saving' ? 'Saqlanmoqda…' : 'Saqlash'}
          </Button>
          <Button type="button" variant="secondary" onClick={runCheck} disabled={checking || !channelId.trim()}>
            {checking ? 'Tekshirilmoqda…' : 'Tekshirish'}
          </Button>
          {status === 'saved' && <span className="text-[12px] text-emerald-700">Saqlandi ✓</span>}
        </div>
        {error && <p className="text-sm text-red-600">{error}</p>}
      </form>
    </Card>
  )
}
