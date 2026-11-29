import { useCallback, useEffect, useState } from 'react'
import { GraduationCap, Plus, Trash2 } from 'lucide-react'
import {
  createSchoolGradeOption,
  deleteSchoolGradeOption,
  getSchoolGradeOptions,
  updateSchoolGradeOption,
  type SchoolGradeOption,
} from '@/api/services/schoolGrades'
import { Button } from '@/components/ui/Button'
import { Card } from '@/components/ui/Card'
import { setCustomSchoolGrades } from '@/lib/schoolGrades'
import { apiErrorMessage } from '@/lib/utils'

const input =
  'min-w-0 flex-1 rounded-lg border border-slate-200 px-3 py-2 text-sm outline-none focus:border-brand-500'

/** Sinf ro'yxatiga markaz toifalari. 1–11 va «Maktabni bitirgan» o'zgarmas — ular har yili o'zi oshadi. */
export function SchoolGradesCard() {
  const [items, setItems] = useState<SchoolGradeOption[]>([])
  const [adding, setAdding] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    const list = await getSchoolGradeOptions()
    setCustomSchoolGrades(list)
    setItems(list)
  }, [])

  useEffect(() => {
    getSchoolGradeOptions()
      .then((list) => {
        setCustomSchoolGrades(list)
        setItems(list)
      })
      .catch((err) => setError(apiErrorMessage(err, "Ro'yxatni yuklab bo'lmadi")))
  }, [])

  const run = async (action: () => Promise<void>, fallback: string) => {
    setBusy(true)
    setError('')
    try {
      await action()
      await load()
      return true
    } catch (err) {
      setError(apiErrorMessage(err, fallback))
      return false
    } finally {
      setBusy(false)
    }
  }

  const add = async () => {
    const name = adding.trim()
    if (!name || busy) return
    if (await run(() => createSchoolGradeOption(name), "Saqlab bo'lmadi")) setAdding('')
  }

  return (
    <Card
      title={
        <span className="flex items-center gap-2">
          <GraduationCap className="h-4 w-4 text-brand-500" />
          Sinflar
        </span>
      }
      sub="1–11-sinf va «Maktabni bitirgan» doim bor. Bu yerda qo'shimcha toifalar qo'shiladi (Maktabgacha, Talaba …)"
    >
      <div className="space-y-2">
        {items.map((o) => (
          <div key={o.id} className="flex items-center gap-2">
            <input
              key={o.name}
              defaultValue={o.name}
              onBlur={(e) => {
                const name = e.target.value.trim()
                if (name && name !== o.name) void run(() => updateSchoolGradeOption(o.id, name), "Saqlab bo'lmadi")
              }}
              className={input}
            />
            <button
              type="button"
              disabled={busy}
              onClick={() => {
                if (confirm(`"${o.name}" toifasini o'chirasizmi?`))
                  void run(() => deleteSchoolGradeOption(o.id), "O'chirib bo'lmadi")
              }}
              className="rounded-lg p-2 text-slate-400 transition-colors hover:bg-red-50 hover:text-red-600"
            >
              <Trash2 className="h-4 w-4" />
            </button>
          </div>
        ))}
        {items.length === 0 && <p className="text-xs text-slate-400">Qo'shimcha toifa yo'q.</p>}
        {error && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-600">{error}</p>}
        <div className="flex items-center gap-2 pt-1">
          <input
            value={adding}
            onChange={(e) => setAdding(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && add()}
            placeholder="Yangi toifa..."
            maxLength={40}
            className={input}
          />
          <Button variant="secondary" onClick={add} disabled={busy || !adding.trim()}>
            <Plus className="h-4 w-4" /> Qo'shish
          </Button>
        </div>
        <p className="text-xs text-slate-400">Toifa yildan yilga o'zgarmaydi va sinf narxiga ta'sir qilmaydi.</p>
      </div>
    </Card>
  )
}
