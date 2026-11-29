import { usePerm } from '@/lib/permissions'
import { AutoMessagesTab } from '@/pages/admin/messages/AutoMessagesTab'

/**
 * Sozlamalar → «Avtoxabarlar» (2026-11-30, egasi: "avtoxabarlarni sozlamalarga alohida page qilib").
 *
 * Hozircha FAQAT «O'quvchi va ota-onalar» xabarlari — ilgari «Telegram xabarlar» sahifasidagi
 * «Avto xabarlar» tabi edi (o'sha komponent, o'zgarishsiz ko'chirildi; eski `?tab=avto` shu yerga
 * yo'naltiriladi). Ustozlar va xodimlar uchun avtoxabarlar — egasi keyin aytadi (bo'sh tab ATAYIN yo'q,
 * `settings.md` §1: soxta bo'sh sahifa qilinmaydi).
 */
export function AutoMessagesSettings() {
  const { can } = usePerm()
  return (
    <div className="space-y-3 rounded-xl bg-white p-4 lg:min-h-[calc(100dvh-96px)]">
      <div>
        <h2 className="text-[17px] font-semibold text-[#333]">O'quvchi va ota-onalar uchun avtoxabarlar</h2>
        <p className="mt-0.5 text-sm text-slate-500">
          Hodisa yuz berganda yoki belgilangan vaqtda o'zi ketadigan Telegram xabarlar: kimga, qachon, qanday matn
          va necha marta borishini shu yerda sozlaysiz.
        </p>
      </div>
      <AutoMessagesTab
        canCreate={can('messages.broadcast', 'create')}
        canEdit={can('messages.broadcast', 'edit')}
        canDelete={can('messages.broadcast', 'delete')}
      />
    </div>
  )
}
