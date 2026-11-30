import { useState } from 'react'
import { Lock } from 'lucide-react'
import { getEmployees, getSettings, hrErrorMessage, hrErrorStatus, updateSettings } from '@/api/services/hrTasks'
import type { HrSettings, HrSettingsPayload } from '@/types/hrTasks'
import {
  HR_DEFAULT_REMINDER_OFFSETS,
  HR_MAX_PAGE_SIZE,
  HR_MAX_REMINDER_OFFSETS,
  HR_REMINDER_OFFSET_CHOICES,
  HR_REMINDER_OFFSET_MAX,
  HR_REMINDER_OFFSET_MIN,
} from '@/types/hrTasks'
import { Button } from '@/components/ui/Button'
import { Card } from '@/components/ui/Card'
import { Time24Input } from '@/components/ui/Input'
import { EmptyState, Field, Notice, PageHeader, Skeleton, Switch, ToggleChips, WeekdayToggles, inputCls } from '@/components/hr-tasks/ui'
import { useToast } from '@/components/hr-tasks/hooks'
import { useLoad } from '@/components/hr-tasks/useLoad'

const TIME_RE = /^([01]\d|2[0-3]):[0-5]\d$/

/** "30 daqiqa" · "1 soat" · "2 soat". */
function reminderOffsetLabel(minutes: number): string {
  if (minutes >= 60 && minutes % 60 === 0) return `${minutes / 60} soat`
  return `${minutes} daqiqa`
}

interface FormValues {
  digestTime: string
  digestWeekdays: number[]
  morningListEnabled: boolean
  morningTime: string
  afternoonListEnabled: boolean
  afternoonTime: string
  /** LC (2026-11-10): sinov darsi ro'yxatlari / «Service» kunlik topshirig'i kimga ('' — yo'q). */
  trialTaskEmployeeId: string
  serviceTaskEmployeeId: string
  reminderEnabled: boolean
  reminderOffsets: number[]
  remindEndOfDay: boolean
}

const toTime = (value: string | null | undefined): string => (value ? value.slice(0, 5) : '')

function toForm(s: HrSettings): FormValues {
  return {
    digestTime: toTime(s.digestTime),
    digestWeekdays: [...(s.digestWeekdays ?? [])],
    morningListEnabled: s.morningListEnabled,
    morningTime: toTime(s.morningTime),
    afternoonListEnabled: s.afternoonListEnabled ?? true,
    afternoonTime: toTime(s.afternoonTime) || '16:00',
    trialTaskEmployeeId: s.trialTaskEmployeeId ?? '',
    serviceTaskEmployeeId: s.serviceTaskEmployeeId ?? '',
    reminderEnabled: s.reminderEnabled ?? true,
    reminderOffsets: [...(s.reminderOffsets ?? HR_DEFAULT_REMINDER_OFFSETS)],
    remindEndOfDay: s.remindEndOfDay ?? false,
  }
}

function validate(v: FormValues): Partial<Record<keyof FormValues, string>> {
  const e: Partial<Record<keyof FormValues, string>> = {}
  if (!TIME_RE.test(v.digestTime)) e.digestTime = 'Vaqt HH:MM ko‘rinishida bo‘lsin'
  if (v.digestWeekdays.length === 0) e.digestWeekdays = 'Kamida bitta kunni tanlang'
  if (v.morningListEnabled && !TIME_RE.test(v.morningTime)) {
    e.morningTime = 'Ertalabki ro‘yxat yoqilgan — vaqtni HH:MM ko‘rinishida kiriting'
  }
  if (v.afternoonListEnabled && !TIME_RE.test(v.afternoonTime)) {
    e.afternoonTime = 'Kunduzgi ro‘yxat yoqilgan — vaqtni HH:MM ko‘rinishida kiriting'
  }
  if (v.reminderOffsets.length > HR_MAX_REMINDER_OFFSETS) e.reminderOffsets = `Ko‘pi bilan ${HR_MAX_REMINDER_OFFSETS} ta eslatma`
  else if (v.reminderEnabled && v.reminderOffsets.length === 0) e.reminderOffsets = 'Kamida bitta eslatma vaqtini belgilang'
  else if (v.reminderOffsets.some((m) => !Number.isInteger(m) || m < HR_REMINDER_OFFSET_MIN || m > HR_REMINDER_OFFSET_MAX)) {
    e.reminderOffsets = `Eslatma ${HR_REMINDER_OFFSET_MIN}–${HR_REMINDER_OFFSET_MAX} daqiqa oralig‘ida bo‘lsin`
  }
  return e
}

/** `PUT` sends the WHOLE object: non-editable fields are echoed from the server copy. */
function toPayload(v: FormValues, current: HrSettings): HrSettingsPayload {
  return {
    timezone: current.timezone,
    digestTime: v.digestTime,
    digestWeekdays: [...new Set(v.digestWeekdays)].sort((a, b) => a - b),
    morningListEnabled: v.morningListEnabled,
    morningTime: v.morningTime || current.morningTime,
    afternoonListEnabled: v.afternoonListEnabled,
    afternoonTime: v.afternoonTime || current.afternoonTime || '16:00',
    trialTaskEmployeeId: v.trialTaskEmployeeId,
    serviceTaskEmployeeId: v.serviceTaskEmployeeId,
    generationTime: current.generationTime,
    closeOverdueTime: current.closeOverdueTime,
    reminderEnabled: v.reminderEnabled,
    // LARGEST FIRST — the domain expects this order.
    reminderOffsets: [...new Set(v.reminderOffsets)].sort((a, b) => b - a),
    remindEndOfDay: v.remindEndOfDay,
  }
}

/**
 * HR settings — evening digest, morning list, pre-deadline reminders (the old
 * `HrSettingsCard`). DIRECTORS only (a backend 403 shows a clear message). No bot settings
 * here: we have one bot (Sozlamalar → Xabar kanallari).
 */
export function HrSettingsPage() {
  // Toast lives on the page: the form remounts (via `key`) after saving; keep the message.
  const toast = useToast()
  const settings = useLoad('hr-settings', getSettings)
  const forbidden = hrErrorStatus(settings.rawError) === 403

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader title="Sozlamalar" description="Yig‘ma xabar, ertalabki ro‘yxat va eslatma sozlamalari" />
      {settings.loading ? (
        <Skeleton className="h-80 w-full rounded-2xl" />
      ) : forbidden ? (
        <Card>
          <EmptyState
            icon={<Lock className="h-5 w-5" />}
            title="HR sozlamalari faqat direktor uchun"
            hint="Bu sozlamalar butun tizimga ta’sir qiladi — ularni HR direktori yoki administrator o‘zgartiradi."
          />
        </Card>
      ) : settings.error || !settings.data ? (
        <Card>
          <EmptyState
            title="Sozlamalarni yuklab bo‘lmadi"
            hint={settings.error ?? undefined}
            action={
              <Button variant="secondary" onClick={settings.reload}>
                Qayta urinish
              </Button>
            }
          />
        </Card>
      ) : (
        <SettingsForm
          key={settings.data.updatedAt ?? 'initial'}
          current={settings.data}
          toast={toast}
          onSaved={(next) => settings.setData(() => next)}
        />
      )}
      {toast.node}
    </div>
  )
}

function SettingsForm({
  current,
  toast,
  onSaved,
}: {
  current: HrSettings
  toast: ReturnType<typeof useToast>
  onSaved: (next: HrSettings) => void
}) {
  const [values, setValues] = useState<FormValues>(() => toForm(current))
  const [submitted, setSubmitted] = useState(false)
  const [busy, setBusy] = useState(false)
  const errors = submitted ? validate(values) : {}
  const set = (patch: Partial<FormValues>) => setValues((v) => ({ ...v, ...patch }))

  // Buttons smallest first; a non-standard stored value (e.g. 45) is added too.
  const offsetChoices = [...new Set([...HR_REMINDER_OFFSET_CHOICES, ...values.reminderOffsets])].sort((a, b) => a - b)

  // Avtomatik topshiriqlar oluvchisi — FAOL HR xodimlari (server ham faqat faolni qabul qiladi).
  const employees = useLoad('hr-settings-employees', () => getEmployees({ isActive: true, limit: HR_MAX_PAGE_SIZE }))
  const employeeOptions = (selected: string) => {
    const list = employees.data?.items ?? []
    return (
      <>
        {list.map((e) => (
          <option key={e.id} value={e.id}>
            {e.fullName}
          </option>
        ))}
        {/* Tanlangani ro'yxatda yo'q (nofaol bo'lib qolgan) — jimgina yo'qolmasin. */}
        {selected && employees.data && !list.some((e) => e.id === selected) && (
          <option value={selected}>(nofaol xodim)</option>
        )}
      </>
    )
  }

  async function save(): Promise<void> {
    setSubmitted(true)
    if (Object.keys(validate(values)).length > 0) return
    setBusy(true)
    try {
      const next = await updateSettings(toPayload(values, current))
      toast.success('Sozlamalar saqlandi')
      onSaved(next)
    } catch (err) {
      toast.error(hrErrorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Card className="p-4 sm:p-5">
      <div className="mb-4">
        <h2 className="font-semibold text-slate-800">HR sozlamalari</h2>
        <p className="text-sm text-slate-400">Kechki yig‘ma xabar, ertalabki ro‘yxat va eslatmalar</p>
        {/* 2026-11-30: ro'yxat va eslatma kalitlari endi faqat XODIMLARGA; ustozlarniki — Avtoxabarlar → Ustozlar. */}
        <p className="mt-2 rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-800">
          Ertalabki/kunduzgi ro‘yxat va eslatmalar bu yerda faqat <b>xodimlar</b> uchun. Ustozlarga ketadigan topshiriq
          xabarlari — <b>Sozlamalar → Avtoxabarlar → Ustozlar</b>.
        </p>
      </div>
      <form
        className="space-y-5"
        noValidate
        onSubmit={(e) => {
          e.preventDefault()
          void save()
        }}
      >
        <section className="grid gap-4 sm:grid-cols-2">
          <Field label="Yig‘ma xabar vaqti" required hint="Kunlik yakun rahbarlarga shu vaqtda bitta xabar bo‘lib boradi" error={errors.digestTime}>
            <Time24Input value={values.digestTime} onChange={(digestTime) => set({ digestTime })} />
          </Field>
          <Field label="Vaqt mintaqasi" hint="Barcha vaqtlar shu mintaqada hisoblanadi">
            <input className={inputCls} value={current.timezone} readOnly disabled />
          </Field>
        </section>

        <WeekdayToggles
          label="Yig‘ma xabar kunlari"
          value={values.digestWeekdays}
          onChange={(digestWeekdays) => set({ digestWeekdays })}
          error={errors.digestWeekdays}
          hint="Belgilanmagan kunlarda xabar yuborilmaydi"
        />

        <section className="space-y-3 rounded-xl border border-slate-200 p-3 sm:p-4">
          <Switch
            checked={values.morningListEnabled}
            onChange={(morningListEnabled) => set({ morningListEnabled })}
            label="Ertalabki ro‘yxat yuborilsin"
            hint="Har xodimga o‘sha kungi topshiriqlari ro‘yxati boradi"
          />
          {values.morningListEnabled && (
            <Field
              label="Ertalabki xabar vaqti"
              hint="Sukut — 07:30: xodim ish boshlashidan oldin ro‘yxatni ko‘rsin"
              error={errors.morningTime}
            >
              <Time24Input value={values.morningTime} onChange={(morningTime) => set({ morningTime })} />
            </Field>
          )}
        </section>

        <section className="space-y-3 rounded-xl border border-slate-200 p-3 sm:p-4">
          <Switch
            checked={values.afternoonListEnabled}
            onChange={(afternoonListEnabled) => set({ afternoonListEnabled })}
            label="Kunduzgi «bajarilmagan» ro‘yxat yuborilsin"
            hint="Har xodimga hali bajarilmagan topshiriqlari (bugungi va kechikkanlar) ro‘yxati boradi; hammasi bajarilgan bo‘lsa xabar bormaydi"
          />
          {values.afternoonListEnabled && (
            <Field label="Kunduzgi xabar vaqti" hint="Sukut — 16:00" error={errors.afternoonTime}>
              <Time24Input value={values.afternoonTime} onChange={(afternoonTime) => set({ afternoonTime })} />
            </Field>
          )}
        </section>

        {/* LC (egasi, 2026-11-10): «sinov darsiga kelmaganlar — faqat Dilfuzaga; servis — faqat Munojatga». */}
        <section className="space-y-3 rounded-xl border border-slate-200 p-3 sm:p-4">
          <p className="font-medium text-slate-700">Avtomatik topshiriqlar kimga</p>
          <Field
            label="Sinov darsi ro‘yxatlari"
            hint="«Ertaga sinovga keladiganlar» va «kecha sinovda bo‘lganlar» (09:00). Tanlanmasa — lid mas’uliga."
          >
            <select
              className={inputCls}
              value={values.trialTaskEmployeeId}
              onChange={(e) => set({ trialTaskEmployeeId: e.target.value })}
            >
              <option value="">Lid mas’uli (standart)</option>
              {employeeOptions(values.trialTaskEmployeeId)}
            </select>
          </Field>
          <Field
            label="Service (Bog‘lanish kerak) kunlik ro‘yxati"
            hint="Har kuni 09:00 da bugun bog‘lanish kerak bo‘lgan o‘quvchilar ro‘yxati shu xodimga topshiriq bo‘lib boradi. Tanlanmasa — yaratilmaydi."
          >
            <select
              className={inputCls}
              value={values.serviceTaskEmployeeId}
              onChange={(e) => set({ serviceTaskEmployeeId: e.target.value })}
            >
              <option value="">— yuborilmasin —</option>
              {employeeOptions(values.serviceTaskEmployeeId)}
            </select>
          </Field>
          {employees.error && <p className="text-xs text-red-600">Xodimlar ro‘yxatini yuklab bo‘lmadi: {employees.error}</p>}
        </section>

        <section className="space-y-3 rounded-xl border border-slate-200 p-3 sm:p-4">
          <Switch
            checked={values.reminderEnabled}
            onChange={(reminderEnabled) => set({ reminderEnabled })}
            label="Muddatdan oldin eslatma"
            hint="Muddat yaqinlashganda xodimga bitta xabar boradi — ichida shu oynadagi topshiriqlar ro‘yxati"
          />
          {values.reminderEnabled && (
            <>
              <Field
                label="Qancha vaqt oldin"
                hint="Bir nechtasini belgilash mumkin; eslatma ±5 daqiqa aniqlikda ketadi"
                error={errors.reminderOffsets}
              >
                <ToggleChips
                  ariaLabel="Eslatma vaqtlari"
                  options={offsetChoices.map((m) => ({
                    value: m,
                    label: reminderOffsetLabel(m),
                    ariaLabel: `Muddatdan ${reminderOffsetLabel(m)} oldin`,
                  }))}
                  value={values.reminderOffsets}
                  onChange={(next) => set({ reminderOffsets: [...next].sort((a, b) => b - a) })}
                />
              </Field>
              <Switch
                checked={values.remindEndOfDay}
                onChange={(remindEndOfDay) => set({ remindEndOfDay })}
                label="Vaqti ko‘rsatilmagan (kun oxiri) topshiriqlarga ham eslatma"
              />
              <Notice kind="warning">
                Yoqilsa vaqti ko‘rsatilmagan topshiriqlar uchun har kecha yarim tunga yaqin xabar ketadi — xodim bildirishnomalarni butunlay o‘chirib qo‘yishi
                mumkin.
              </Notice>
            </>
          )}
        </section>

        <div className="flex justify-end">
          <Button type="submit" className="w-full sm:w-auto" disabled={busy}>
            {busy ? 'Saqlanmoqda…' : 'Sozlamalarni saqlash'}
          </Button>
        </div>
      </form>
    </Card>
  )
}
