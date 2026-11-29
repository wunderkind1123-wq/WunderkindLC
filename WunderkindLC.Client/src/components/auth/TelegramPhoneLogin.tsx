import { useCallback, useEffect, useRef, useState } from 'react'
import type { TelegramAccount } from '@/api/services/auth'
import { Button } from '@/components/ui/Button'
import { useAuth } from '@/context/auth-context'
import { telegramAutoLoginEnabled } from '@/lib/telegramAutoLogin'
import { telegramInitData } from '@/lib/telegramLink'
import { apiErrorMessage } from '@/lib/utils'
import type { User } from '@/types'

const KIND_LABEL: Record<TelegramAccount['kind'], string> = {
  student: "O'quvchi",
  teacher: "O'qituvchi",
  staff: 'Xodim',
}

/**
 * Login sahifasidagi parolsiz kirish — FAQAT bot ichidan ochilgan Mini App'da (initData bor). Chat botda o'z raqamini
 * yuborgan bo'lsa sessiya o'zi ochiladi; bir nechta profil bo'lsa (masalan ikki farzand) tanlanadi. Bo'lmasa hech narsa
 * ko'rinmaydi va pastdagi oddiy forma qoladi (superadmin, oddiy brauzer).
 */
export function TelegramPhoneLogin({ onLogin }: { onLogin: (user: User) => void }) {
  const { loginWithTelegram } = useAuth()
  const [initData] = useState(telegramInitData)
  const [accounts, setAccounts] = useState<TelegramAccount[]>([])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const started = useRef(false)

  const run = useCallback(
    async (accountKey?: string) => {
      setBusy(true)
      setError('')
      try {
        const result = await loginWithTelegram(initData, accountKey)
        if (result.user) onLogin(result.user)
        else {
          setAccounts(result.accounts)
          if (result.accounts.length === 0)
            setError("Botda «📱 Raqamimni yuborish» tugmasini bosing, so'ng Panelni qayta oching.")
        }
      } catch (err) {
        setError(apiErrorMessage(err, "Telegram orqali kirib bo'lmadi"))
      } finally {
        setBusy(false)
      }
    },
    [initData, loginWithTelegram, onLogin],
  )

  useEffect(() => {
    if (!initData || started.current || !telegramAutoLoginEnabled()) return
    started.current = true
    void run()
  }, [initData, run])

  if (!initData) return null

  return (
    <div className="mb-5 space-y-2">
      {accounts.length > 1 ? (
        <>
          <p className="text-sm font-medium text-slate-600">Profilni tanlang</p>
          {accounts.map((a) => (
            <button
              key={a.key}
              type="button"
              disabled={busy}
              onClick={() => void run(a.key)}
              className="flex w-full items-center justify-between gap-3 rounded-xl border border-slate-200 px-3 py-2.5 text-left text-sm hover:border-brand-500 disabled:opacity-50"
            >
              <span className="min-w-0 truncate font-medium text-slate-800">{a.name}</span>
              <span className="shrink-0 text-xs text-slate-400">{KIND_LABEL[a.kind]}</span>
            </button>
          ))}
        </>
      ) : (
        <Button type="button" disabled={busy} className="w-full" onClick={() => void run()}>
          {busy ? 'Kirilmoqda…' : 'Telegram orqali kirish'}
        </Button>
      )}
      {error && <p className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-700">{error}</p>}
    </div>
  )
}
