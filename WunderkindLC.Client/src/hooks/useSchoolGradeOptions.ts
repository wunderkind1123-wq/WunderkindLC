import { useEffect, useState } from 'react'
import { getSchoolGradeOptions } from '@/api/services/schoolGrades'
import { schoolGradeOptions, setCustomSchoolGrades } from '@/lib/schoolGrades'

/**
 * Sinf tanlagichi variantlari: 1..11, bitirgan + markaz toifalari. Fon o'qishi — yuklanmasa standart ro'yxat
 * qoladi (error-visibility.md §4), forma ishlayveradi.
 */
export function useSchoolGradeOptions(): { value: number; label: string }[] {
  const [options, setOptions] = useState(schoolGradeOptions)
  useEffect(() => {
    let alive = true
    getSchoolGradeOptions()
      .then((list) => {
        setCustomSchoolGrades(list)
        if (alive) setOptions(schoolGradeOptions())
      })
      .catch(() => {})
    return () => {
      alive = false
    }
  }, [])
  return options
}
