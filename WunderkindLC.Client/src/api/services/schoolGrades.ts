import { api, USE_MOCK } from '../client'

export interface SchoolGradeOption {
  id: string
  code: number
  name: string
  order: number
}

export async function getSchoolGradeOptions(): Promise<SchoolGradeOption[]> {
  if (USE_MOCK) return []
  const { data } = await api.get<SchoolGradeOption[]>('/admin/school-grades')
  return data
}

export async function createSchoolGradeOption(name: string): Promise<void> {
  await api.post('/admin/school-grades', { name })
}

export async function updateSchoolGradeOption(id: string, name: string): Promise<void> {
  await api.put(`/admin/school-grades/${id}`, { name })
}

export async function deleteSchoolGradeOption(id: string): Promise<void> {
  await api.delete(`/admin/school-grades/${id}`)
}
