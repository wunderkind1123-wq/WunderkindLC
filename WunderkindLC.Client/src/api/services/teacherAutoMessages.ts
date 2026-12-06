import { api } from '../client'

/** Sozlamalar → Avtoxabarlar → «Ustozlar» — bitta xabar turi (server katalogi `TeacherMessageCatalog`). */
export interface TeacherAutoMessage {
  key: string
  section: string
  title: string
  channel: string
  when: string
  who: string
  condition: string
  enabled: boolean
  times: string[]
  /** 0 — vaqt maydoni yo'q. */
  timesMax: number
  minutes: number[]
  /** 0 — daqiqa maydoni yo'q. */
  minutesMax: number
  minutesLabel: string
  minutesMin: number
  minutesMaxValue: number
  weekdays: number[]
  hasWeekdays: boolean
  /** null — matn tahrirlanmaydi; «Sarlavha» — ro'yxat ustidagi qator. */
  templateLabel: string | null
  /** Bo'sh — standart matn. */
  template: string
  defaultTemplate: string
  tokens: { token: string; label: string }[]
  updatedAt: string | null
  updatedByName: string | null
}

export interface TeacherAutoMessagesContext {
  disciplineEnabled: boolean
  fineEnabled: boolean
  fineMode: string
  dailyDeadline: string
  deadlineMinutes: number
}

export interface TeacherAutoMessageInput {
  enabled: boolean
  times: string[]
  minutes: number[]
  weekdays: number[]
  template: string
}

export async function getTeacherAutoMessages(): Promise<{ items: TeacherAutoMessage[]; context: TeacherAutoMessagesContext }> {
  const { data } = await api.get<{ items: TeacherAutoMessage[]; context: TeacherAutoMessagesContext }>(
    '/admin/auto-messages/teachers',
  )
  return data
}

export async function saveTeacherAutoMessage(key: string, body: TeacherAutoMessageInput): Promise<TeacherAutoMessage> {
  const { data } = await api.put<TeacherAutoMessage>(`/admin/auto-messages/teachers/${key}`, body)
  return data
}
