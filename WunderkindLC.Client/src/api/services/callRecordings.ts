import { api } from '../client'

/** «Qo'ng'iroq yozuvlari» (.claude/rules/call-recordings.md). Audio Telegram kanalda — server orqali tinglanadi. */
export type CallDirection = 'in' | 'out' | 'missed'
export type CallResult = 'talked' | 'no_answer' | 'call_back' | 'trial'

export interface CallRecordingItem {
  id: string
  phone: string
  direction: CallDirection
  startedAt: string
  durationSec: number
  leadId: string | null
  leadName: string | null
  result: CallResult | null
  note: string | null
  operatorName: string
  operatorUserId: string
  audio: 'none' | 'pending' | 'stored' | 'failed'
  canListen: boolean
  /** Serverda tayyor (1 kunlik nusxa) — darhol o'ynaydi; false — avval Telegram'dan yuklab olinadi. */
  ready: boolean
  telegramUrl: string | null
  error: string | null
}

export const callResultLabels: Record<CallResult, string> = {
  talked: 'Gaplashdik',
  no_answer: 'Javob bermadi',
  call_back: "Qayta qo'ng'iroq qilish",
  trial: 'Sinovga yozildi',
}

export const callDirectionLabels: Record<CallDirection, string> = {
  in: 'Kiruvchi',
  out: 'Chiquvchi',
  missed: 'Javobsiz',
}

export function formatCallDuration(sec: number): string {
  const h = Math.floor(sec / 3600)
  const m = Math.floor((sec % 3600) / 60)
  const s = sec % 60
  const pad = (n: number) => String(n).padStart(2, '0')
  return h > 0 ? `${h}:${pad(m)}:${pad(s)}` : `${m}:${pad(s)}`
}

export async function getLeadCalls(leadId: string) {
  const { data } = await api.get<{ seesAll: boolean; total: number; items: CallRecordingItem[] }>(
    `/admin/call-recordings/lead/${leadId}`,
  )
  return data
}

export async function getCalls(params: { kind?: 'all' | 'unmatched' | 'missed'; from?: string; to?: string; operatorId?: string }) {
  const { data } = await api.get<CallRecordingItem[]>('/admin/call-recordings', { params })
  return data
}

/** Audio blob (Bearer/cookie bilan) — `<audio src>` ga object URL qilib beriladi. */
export async function getCallAudio(id: string): Promise<Blob> {
  const { data } = await api.get<Blob>(`/admin/call-recordings/${id}/audio`, { responseType: 'blob' })
  return data
}

export async function attachCall(id: string, leadId: string) {
  const { data } = await api.post<{ attached: number }>(`/admin/call-recordings/${id}/attach`, { leadId })
  return data
}

export async function retryCall(id: string) {
  await api.post(`/admin/call-recordings/${id}/retry`)
}

export interface CallOperatorReport {
  operatorId: string
  operatorName: string
  total: number
  outgoing: number
  incoming: number
  missed: number
  talkSec: number
  unmatched: number
  storedBytes: number
  results: Record<CallResult, number>
}

export async function getCallReport(from: string, to: string) {
  const { data } = await api.get<{ from: string; to: string; operators: CallOperatorReport[] }>(
    '/admin/call-recordings/report', { params: { from, to } },
  )
  return data
}

export interface CallRecorderDevice {
  id: string
  name: string
  userId: string
  userName: string
  createdAt: string
  lastSeenAt: string | null
  lastUploadAt: string | null
  revokedAt: string | null
  /** Telefondagi ilova versiyasi, masalan «1.1.0 (2)». */
  appVersion: string | null
  pending: number
}

/** Serverdagi ilova (telefonlar shunga o'zi yangilanadi). */
export interface CallRecorderApp {
  versionCode: number
  versionName: string
  size: number
  sha256: string
  uploadedAt: string
  uploadedBy: string
}

export async function getCallRecApp() {
  const { data } = await api.get<CallRecorderApp | null>('/admin/call-recordings/app')
  return data || null
}

/** Yangi APK. Versiya fayl nomidan olinadi (`WK-Qongiroqlar-1.1.0-2.apk`), bo'lmasa qo'lda beriladi. */
export async function uploadCallRecApp(file: File, versionCode?: number, versionName?: string) {
  const form = new FormData()
  form.append('apk', file)
  if (versionCode) form.append('versionCode', String(versionCode))
  if (versionName) form.append('versionName', versionName)
  const { data } = await api.post<CallRecorderApp>('/admin/call-recordings/app', form, { timeout: 600_000 })
  return data
}

export async function getCallDevices() {
  const { data } = await api.get<CallRecorderDevice[]>('/admin/call-recordings/devices')
  return data
}

export async function revokeCallDevice(id: string) {
  await api.delete(`/admin/call-recordings/devices/${id}`)
}

export async function getCallRecSettings() {
  const { data } = await api.get<{ channelId: string; botConfigured: boolean; pending: number; failed: number }>(
    '/admin/call-recordings/settings',
  )
  return data
}

export async function saveCallRecSettings(channelId: string) {
  await api.put('/admin/call-recordings/settings', { channelId })
}

export async function checkCallRecChannel(channelId: string) {
  const { data } = await api.post<{ status: string; message: string }>('/admin/call-recordings/settings/check', { channelId })
  return data
}
