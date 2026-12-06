import { useSearchParams } from 'react-router-dom'
import { usePerm } from '@/lib/permissions'
import { cn } from '@/lib/utils'
import { AutoMessagesTab } from '@/pages/admin/messages/AutoMessagesTab'
import { TeacherAutoMessagesTab } from './TeacherAutoMessagesTab'

type AudienceTab = 'oquvchilar' | 'ustozlar'

const TABS: { key: AudienceTab; label: string }[] = [
  { key: 'oquvchilar', label: "O'quvchi va ota-onalar" },
  { key: 'ustozlar', label: 'Ustozlar' },
]

/**
 * Sozlamalar → «Avtoxabarlar» (2026-11-30, egasi: "avtoxabarlarni sozlamalarga alohida page qilib").
 *
 * Tablar (`?kimga=`; `?tab=` EMAS — settings.md §2):
 * - «O'quvchi va ota-onalar» — ilgari «Telegram xabarlar» sahifasidagi «Avto xabarlar» tabi (o'sha komponent,
 *   o'zgarishsiz ko'chirildi; eski `?tab=avto` shu yerga yo'naltiriladi).
 * - «Ustozlar» (2026-11-30) — ustozlarga ketadigan HAR xabar: qachon, kimga, shart, matn (`TeacherAutoMessagesTab`).
 * Xodimlar uchun tab — egasi keyin aytadi (bo'sh tab ATAYIN yo'q, `settings.md` §1).
 */
export function AutoMessagesSettings() {
  const { can } = usePerm()
  const [params, setParams] = useSearchParams()
  const tab: AudienceTab = params.get('kimga') === 'ustozlar' ? 'ustozlar' : 'oquvchilar'
  const pick = (t: AudienceTab) => {
    const next = new URLSearchParams(params)
    if (t === 'oquvchilar') next.delete('kimga')
    else next.set('kimga', t)
    setParams(next, { replace: true })
  }

  return (
    <div className="space-y-3 rounded-xl bg-white p-4 lg:min-h-[calc(100dvh-96px)]">
      <div>
        <h2 className="text-[17px] font-semibold text-[#333]">Avtoxabarlar</h2>
        <p className="mt-0.5 text-sm text-slate-500">
          Hodisa yuz berganda yoki belgilangan vaqtda o'zi ketadigan xabarlar: kimga, qachon, qanday shart bilan va
          qanday matn borishini shu yerda sozlaysiz.
        </p>
      </div>
      <div role="tablist" className="flex gap-1 border-b border-slate-200">
        {TABS.map((t) => (
          <button
            key={t.key}
            type="button"
            role="tab"
            aria-selected={tab === t.key}
            onClick={() => pick(t.key)}
            className={cn(
              '-mb-px border-b-2 px-3 py-2 text-sm font-medium transition-colors',
              tab === t.key ? 'border-brand-500 text-brand-700' : 'border-transparent text-slate-500 hover:text-slate-700',
            )}
          >
            {t.label}
          </button>
        ))}
      </div>
      {tab === 'oquvchilar' ? (
        <AutoMessagesTab
          canCreate={can('messages.broadcast', 'create')}
          canEdit={can('messages.broadcast', 'edit')}
          canDelete={can('messages.broadcast', 'delete')}
        />
      ) : (
        <TeacherAutoMessagesTab canEdit={can('messages.broadcast', 'edit')} />
      )}
    </div>
  )
}
