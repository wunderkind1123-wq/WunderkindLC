import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { AlertCircle, ClipboardCheck, Star } from 'lucide-react'
import { getTeacherStarsHome, teacherStarsApi, type TeacherStarsHome } from '@/api/services/stars'
import { StarsBoardView } from '@/components/stars/StarsBoardView'
import { EmptyState, SkeletonRows, TCard, TPage } from '@/components/teacher/TeacherUi'
import { apiErrorMessage, cn } from '@/lib/utils'

/**
 * USTOZ → «YULDUZLAR» (`/teacher/stars?group=`, `.claude/rules/stars.md` §7). Guruh tanlanadi → sinf reytingi,
 * mukofotlar, ball sozlamasi. Ballar KIRITILMAYDI — ular «Davomat» ekranida (uy vazifasi ✓ va faollik ★) qo'yiladi.
 */
export function TeacherStarsPage() {
  const [params, setParams] = useSearchParams()
  const [home, setHome] = useState<TeacherStarsHome | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    getTeacherStarsHome()
      .then(setHome)
      .catch((e) => setError(apiErrorMessage(e, "Guruhlarni yuklab bo'lmadi")))
  }, [])

  const groups = home?.groups ?? []
  const groupId = groups.some((g) => g.id === params.get('group')) ? params.get('group')! : groups[0]?.id ?? ''

  return (
    <TPage
      title="Yulduzlar"
      sub="Sinf reytingi va mukofotlar"
      actions={
        <Link
          to={groupId ? `/teacher/attendance?group=${groupId}` : '/teacher/attendance'}
          className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-line bg-white px-3 text-[13px] font-semibold text-brand-600 hover:bg-brand-50"
        >
          <ClipboardCheck className="h-4 w-4" /> Ball qo'yish (davomat)
        </Link>
      }
    >
      {error && (
        <p className="mb-3 flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-[13px] text-red-700">
          <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {error}
        </p>
      )}
      {!home && !error ? (
        <SkeletonRows rows={3} />
      ) : groups.length === 0 ? (
        <TCard>
          <EmptyState
            icon={Star}
            title="«Yulduzlar» hali yoqilmagan"
            text="Bu bo'lim administrator sizga yoqqanda ishlaydi."
          />
        </TCard>
      ) : (
        <>
          {groups.length > 1 && (
            <div className="-mx-3 mb-3 flex gap-1.5 overflow-x-auto px-3 pb-1 sm:mx-0 sm:flex-wrap sm:px-0">
              {groups.map((g) => (
                <button
                  key={g.id}
                  type="button"
                  onClick={() => setParams({ group: g.id }, { replace: true })}
                  className={cn(
                    'shrink-0 rounded-lg border px-3 py-1.5 text-[13px] font-bold transition-colors',
                    g.id === groupId ? 'border-brand-600 bg-brand-600 text-white' : 'border-line bg-white text-mute hover:text-ink',
                  )}
                >
                  {g.name}
                </button>
              ))}
            </div>
          )}
          {groupId && <StarsBoardView key={groupId} groupId={groupId} api={teacherStarsApi} />}
        </>
      )}
    </TPage>
  )
}
