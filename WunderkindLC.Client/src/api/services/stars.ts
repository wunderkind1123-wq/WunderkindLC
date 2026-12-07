import { api } from '../client'

/**
 * «YULDUZLAR» — o'quvchilar o'yin ballari (`.claude/rules/stars.md`). Manba — CRM'ning o'z davomati, uy vazifasi,
 * faolligi va testlari; hamma raqam SERVERDA hisoblanadi, klient faqat chizadi. Rasmiy «Reyting» bilan aralashmaydi.
 */

export interface StarPoints {
  present: number
  punctual: number
  homeworkDone: number
  homeworkPartial: number
  participationMax: number
  testMax: number
}

export interface StarReward {
  pts: number
  name: string
}

export interface StarConfig {
  points: StarPoints
  rewards: StarReward[]
  prizes: string[]
  isDefault?: boolean
  updatedAt?: string | null
  updatedBy?: string | null
}

export interface StarRow {
  rank: number
  studentId: string
  fullName: string
  status: string
  total: number
  attendance: number
  punctual: number
  homework: number
  participation: number
  test: number
  attended: number
  held: number
  /** Oxirgi darsdan OLDINGI o'rin (▲▼); null — yangi yoki taqqoslab bo'lmaydi. */
  prevRank: number | null
  isNew: boolean
  /** Guruhdagi UMUMIY ball — mukofotlar shu bo'yicha. */
  allTimeTotal: number
  reward: string | null
  nextReward: StarReward | null
}

export interface StarRewardHolder {
  studentId: string
  fullName: string
  total: number
  given: boolean
  givenAt: string | null
  givenBy: string | null
}

export interface StarRewardLadder {
  pts: number
  name: string
  holders: StarRewardHolder[]
}

export interface StarWinner {
  rank: number
  studentId: string
  fullName: string
  total: number
  prize: string
}

export interface StarsBoard {
  groupId: string
  groupName: string
  teacherName: string
  enabled: boolean
  /** "yyyy-MM" yoki "all". */
  period: string
  periodLabel: string
  months: string[]
  lessons: number
  lastLesson: string | null
  config: StarConfig
  rows: StarRow[]
  ladder: StarRewardLadder[]
  winners: StarWinner[]
}

/** Taxtani qaysi API'dan olish/yozish: ustoz yoki admin (komponent bitta). */
export interface StarsBoardApi {
  load: (groupId: string, period: string) => Promise<StarsBoard>
  saveSettings: (groupId: string, cfg: StarConfig) => Promise<void>
  setGiven: (groupId: string, studentId: string, threshold: number, given: boolean) => Promise<void>
}

export const teacherStarsApi: StarsBoardApi = {
  load: async (groupId, period) =>
    (await api.get<StarsBoard>(`/teacher/groups/${groupId}/stars`, { params: { period } })).data,
  saveSettings: async (groupId, cfg) => {
    await api.put(`/teacher/groups/${groupId}/stars/settings`, cfg)
  },
  setGiven: async (groupId, studentId, threshold, given) => {
    await api.put(`/teacher/groups/${groupId}/stars/rewards`, { studentId, threshold, given })
  },
}

export const adminStarsApi: StarsBoardApi = {
  load: async (groupId, period) =>
    (await api.get<StarsBoard>(`/admin/stars/groups/${groupId}`, { params: { period } })).data,
  saveSettings: async (groupId, cfg) => {
    await api.put(`/admin/stars/groups/${groupId}/settings`, cfg)
  },
  setGiven: async (groupId, studentId, threshold, given) => {
    await api.put(`/admin/stars/groups/${groupId}/rewards`, { studentId, threshold, given })
  },
}

/* ---------- O'qituvchi ---------- */

export interface TeacherStarsHome {
  groups: { id: string; name: string }[]
}

export async function getTeacherStarsHome(): Promise<TeacherStarsHome> {
  return (await api.get<TeacherStarsHome>('/teacher/stars')).data
}

/** Dars yulduzlari: uy vazifasi (0 belgilanmagan · 1 bajardi · 3 qisman · 2 bajarmadi) va faollik 0..5. */
export interface LessonStarItem {
  studentId: string
  homework: number
  participation: number
}

export async function saveLessonStars(
  classId: string,
  subjectId: string,
  date: string,
  items: LessonStarItem[],
): Promise<{ saved: number; skippedIds: string[] }> {
  return (await api.post('/teacher/journal/lesson-stars', { classId, subjectId, date, items })).data
}

/* ---------- Admin ---------- */

export interface StarsOverviewRow {
  groupId: string
  groupName: string
  teacherId: string
  teacherName: string
  enabled: boolean
  students: number
  lessons: number
  leaderName: string | null
  leaderTotal: number
  average: number
  rewardsPending: number
}

export interface StarsOverview {
  month: string
  monthLabel: string
  mode: StarsMode
  pilotTeachers: { id: string; fullName: string; groups: number }[]
  groups: StarsOverviewRow[]
}

export type StarsMode = 'off' | 'pilot' | 'all'

export async function getStarsOverview(month?: string): Promise<StarsOverview> {
  return (await api.get<StarsOverview>('/admin/stars/overview', { params: { month } })).data
}

export async function getStarsAccess(): Promise<{ mode: StarsMode; pilotTeacherIds: string[] }> {
  return (await api.get('/admin/stars/access')).data
}

export async function setStarsAccess(mode: StarsMode, pilotTeacherIds: string[]): Promise<void> {
  await api.put('/admin/stars/access', { mode, pilotTeacherIds })
}

/* ---------- Kabinet ---------- */

export interface StarTopRow {
  rank: number
  fullName: string
  total: number
  isMe: boolean
}

export interface StudentStarsGroup {
  groupId: string
  groupName: string
  period: string
  periodLabel: string
  rank: number | null
  ranked: number
  total: number
  attendance: number
  punctual: number
  homework: number
  participation: number
  test: number
  allTimeTotal: number
  reward: string | null
  nextReward: StarReward | null
  ladder: { pts: number; name: string; reached: boolean; given: boolean }[]
  prizes: string[]
  points: StarPoints
  top: StarTopRow[]
}

export async function getStudentStars(): Promise<{ groups: StudentStarsGroup[] }> {
  return (await api.get('/student/stars')).data
}

/** "2026-11" → "Noyabr 2026". */
const MONTHS = ['Yanvar', 'Fevral', 'Mart', 'Aprel', 'May', 'Iyun', 'Iyul', 'Avgust', 'Sentabr', 'Oktabr', 'Noyabr', 'Dekabr']
export function starsMonthLabel(ym: string): string {
  if (ym === 'all') return 'Umumiy'
  const [y, m] = ym.split('-')
  return `${MONTHS[+m - 1] ?? ''} ${y}`
}

/** Ballni chiroyli: 12 → "12", 12.5 → "12,5". */
export function fmtStars(n: number): string {
  const r = Math.round(n * 10) / 10
  return Number.isInteger(r) ? String(r) : r.toFixed(1).replace('.', ',')
}

/** Ball tarkibi ranglari (HTML'dagi kabi, admin va ustozda bir xil). */
export const STAR_PARTS = [
  { key: 'attendance', label: 'Davomat', color: '#3d68ff' },
  { key: 'punctual', label: "O'z vaqtida", color: '#12a1b8' },
  { key: 'homework', label: 'Uy vazifasi', color: '#12865a' },
  { key: 'participation', label: 'Faollik', color: '#d99a0b' },
  { key: 'test', label: 'Test', color: '#c0478f' },
] as const

/** Tezkor davomat: shu darsda ✓ va ★ ko'rsatilsinmi (egasi yoki shu kuni o'rinbosar) va faollik chegarasi. */
export async function getLessonStarsConfig(classId: string, date: string): Promise<{ enabled: boolean; participationMax: number }> {
  return (await api.get(`/teacher/groups/${classId}/stars/lesson-config`, { params: { date } })).data
}
