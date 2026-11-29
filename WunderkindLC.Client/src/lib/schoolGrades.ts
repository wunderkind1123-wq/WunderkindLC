/**
 * O'QUVCHINING MAKTAB SINFI — klient yordamchilari.
 *
 * Qoidaning O'ZI serverda (`WunderkindLC.Domain/SchoolGrades.cs`): sinf har yili 1-sentabrda
 * o'zi oshadi va server JORIY qiymatni `Student.schoolGradeNow` da tayyor beradi. Klient uni
 * QAYTA HISOBLAMAYDI — faqat ko'rsatadi, filtrlaydi va sanaydi (ikki joyda hisoblansa, biri
 * o'zgarganda ikkinchisi jimgina eskirib qolardi).
 */

export const SCHOOL_GRADE_MIN = 1
export const SCHOOL_GRADE_MAX = 11
/** Maktabni bitirgan — serverdagi `SchoolGrades.Graduated` bilan bir xil. */
export const SCHOOL_GRADE_GRADUATED = 12

/** Tanlash ro'yxati: 1..11 va «Maktabni bitirgan». */
export const SCHOOL_GRADE_OPTIONS: { value: number; label: string }[] = [
  ...Array.from({ length: SCHOOL_GRADE_MAX }, (_, i) => ({ value: i + 1, label: `${i + 1}-sinf` })),
  { value: SCHOOL_GRADE_GRADUATED, label: 'Maktabni bitirgan' },
]

/** Markaz qo'shgan toifalar kodi shu sondan boshlanadi (serverdagi `SchoolGrades.CustomMin`). */
export const SCHOOL_GRADE_CUSTOM_MIN = 101

// Markaz qo'shgan toifalar («Sabablar» → «Sinflar»). `useSchoolGradeOptions` yuklab qo'yadi; hook'siz joylar
// (audit tarixi) ham shu yerdan o'qiydi.
let customOptions: { value: number; label: string }[] = []

export function setCustomSchoolGrades(list: { code: number; name: string }[]): void {
  customOptions = list.map((o) => ({ value: o.code, label: o.name }))
}

/** Barcha variantlar: 1..11, bitirgan, keyin markaz toifalari. */
export function schoolGradeOptions(): { value: number; label: string }[] {
  return customOptions.length ? [...SCHOOL_GRADE_OPTIONS, ...customOptions] : SCHOOL_GRADE_OPTIONS
}

/** "7-sinf" / "Maktabni bitirgan" / toifa nomi; kiritilmagan yoki noma'lum qiymat — bo'sh satr. */
export function schoolGradeLabel(grade: number | null | undefined): string {
  const found = schoolGradeOptions().find((o) => o.value === grade)
  if (found) return found.label
  return grade != null && grade >= SCHOOL_GRADE_CUSTOM_MIN ? 'Boshqa toifa' : ''
}

/** Ro'yxat filtri kaliti: 'all' | 'none' (kiritilmagan) | sinf/toifa kodi. */
export type SchoolGradeFilter = string

export function matchesSchoolGrade(grade: number | null | undefined, filter: SchoolGradeFilter): boolean {
  if (filter === 'all') return true
  if (filter === 'none') return grade == null
  return grade === Number(filter)
}

export interface SchoolGradeRow {
  /** Sinf (1..12) yoki `null` — kiritilmagan. */
  grade: number | null
  label: string
  count: number
}

/**
 * Sinflar kesimi: har sinf (1..11, bitirgan) va «kiritilmagan» qatori — HAR DOIM hammasi,
 * bo'sh sinf ham 0 bilan (jadvalda "7-sinf yo'q" ham ma'lumot). Tartib: 1 → 11 → bitirgan → kiritilmagan.
 */
export function schoolGradeDistribution(grades: (number | null | undefined)[]): SchoolGradeRow[] {
  const options = schoolGradeOptions()
  const counts = new Map<number | null, number>()
  for (const g of grades) {
    const key = options.some((o) => o.value === g) ? (g as number) : null
    counts.set(key, (counts.get(key) ?? 0) + 1)
  }
  return [
    ...options.map((o) => ({ grade: o.value, label: o.label, count: counts.get(o.value) ?? 0 })),
    { grade: null, label: 'Sinfi kiritilmagan', count: counts.get(null) ?? 0 },
  ]
}
