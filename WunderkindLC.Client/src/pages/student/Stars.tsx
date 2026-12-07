import { useEffect, useState } from 'react'
import { Check, Gift, Star } from 'lucide-react'
import { STAR_PARTS, fmtStars, getStudentStars, type StudentStarsGroup } from '@/api/services/stars'
import { apiErrorMessage } from '@/lib/utils'
import { EmptyState, ErrorState, PageHeader, SectionTitle, SkeletonList, StatusChip } from '@/pages/student/ui'

/* ============================================================
   Natijalar → «YULDUZLAR» (`.claude/rules/stars.md` §7) — o'quvchi va ota-ona kabineti.
   Guruhdagi o'rni, oylik ball tarkibi, keyingi mukofotgacha qancha qolgani va guruh TOP'i
   (boshqa o'quvchilarning faqat ismi va bali). Faqat «Yulduzlar» yoqilgan guruhlar keladi.
   ============================================================ */

export function StudentStarsScreen() {
  return (
    <div className="screen">
      <PageHeader title="Yulduzlar" back="/student/rating" />
      <div className="scroll">
        <StarsView />
      </div>
    </div>
  )
}

function StarsView() {
  const [data, setData] = useState<StudentStarsGroup[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [tick, setTick] = useState(0)

  useEffect(() => {
    let on = true
    getStudentStars()
      .then((d) => on && (setData(d.groups), setError(null)))
      .catch((e) => on && setError(apiErrorMessage(e, "Yulduzlarni yuklab bo'lmadi")))
    return () => {
      on = false
    }
  }, [tick])
  const load = () => {
    setError(null)
    setTick((t) => t + 1)
  }

  if (error) return <div className="st-page"><ErrorState message={error} onRetry={load} /></div>
  if (!data) return <div className="st-page"><SkeletonList rows={3} /></div>
  if (data.length === 0)
    return (
      <div className="st-page">
        <div className="card flush">
          <EmptyState icon={Star} title="Yulduzlar hali yo'q" sub="Ustozingiz bu o'yinni yoqqanda shu yerda ballaringiz ko'rinadi." />
        </div>
      </div>
    )

  return (
    <div className="st-page" style={{ display: 'flex', flexDirection: 'column', gap: 14, paddingTop: 8 }}>
      {data.map((g) => (
        <GroupStars key={g.groupId} g={g} />
      ))}
    </div>
  )
}

function GroupStars({ g }: { g: StudentStarsGroup }) {
  const next = g.nextReward
  const toNext = next ? Math.max(0, next.pts - g.allTimeTotal) : 0
  const prevPts = [...g.ladder].reverse().find((l) => l.reached)?.pts ?? 0
  const pct = next ? Math.min(100, Math.max(0, ((g.allTimeTotal - prevPts) / Math.max(1, next.pts - prevPts)) * 100)) : 100
  const p = g.points

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
      <div className="card" style={{ background: 'linear-gradient(135deg,#fff7e0,#fff)' }}>
        <div className="row sp gap10">
          <div style={{ minWidth: 0 }}>
            <div className="muted" style={{ fontSize: 12.5, fontWeight: 700 }}>{g.groupName} · {g.periodLabel}</div>
            <div className="st-num" style={{ fontSize: 34, color: '#b7791f', lineHeight: 1.1 }}>
              {fmtStars(g.total)} <span style={{ fontSize: 14, fontWeight: 700 }}>ball</span>
            </div>
          </div>
          <div style={{ textAlign: 'right' }}>
            <div className="st-num" style={{ fontSize: 26 }}>{g.rank ? `${g.rank}-o'rin` : '—'}</div>
            <div className="faint" style={{ fontSize: 12 }}>{g.ranked} o'quvchi ichida</div>
          </div>
        </div>
        <div style={{ display: 'flex', height: 8, borderRadius: 8, overflow: 'hidden', background: 'var(--surface3)', marginTop: 12 }}>
          {STAR_PARTS.map((s) => (
            <span key={s.key} style={{ width: `${g.total ? (g[s.key] / g.total) * 100 : 0}%`, background: s.color }} />
          ))}
        </div>
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: '4px 12px', marginTop: 8, fontSize: 12.5 }}>
          {STAR_PARTS.map((s) => (
            <span key={s.key} className="muted" style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}>
              <i style={{ width: 9, height: 9, borderRadius: 3, background: s.color, display: 'inline-block' }} />
              {s.label} <b style={{ color: 'var(--text)' }}>{fmtStars(g[s.key])}</b>
            </span>
          ))}
        </div>
      </div>

      <div className="card">
        <div className="row sp gap8" style={{ marginBottom: 8 }}>
          <b style={{ fontSize: 15 }}>Mukofotlar</b>
          <span className="muted" style={{ fontSize: 12.5 }}>jami {fmtStars(g.allTimeTotal)} ball</span>
        </div>
        {next ? (
          <>
            <div style={{ fontSize: 14 }}>
              «{next.name}»gacha <b>{fmtStars(toNext)}</b> ball qoldi
            </div>
            <div className="progress" style={{ marginTop: 8 }}>
              <div style={{ width: `${pct}%`, background: '#d99a0b' }} />
            </div>
          </>
        ) : (
          g.ladder.length > 0 && <div style={{ fontSize: 14 }}>Barcha mukofotlarga yetdingiz! 🎉</div>
        )}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 6, marginTop: 12 }}>
          {g.ladder.map((l) => (
            <div key={l.pts} className="row gap8" style={{ fontSize: 14, opacity: l.reached ? 1 : 0.6 }}>
              {l.reached ? <Check size={16} color="#12865a" strokeWidth={3} /> : <Gift size={16} />}
              <span style={{ flex: 1 }}>{l.name}</span>
              <span className="muted" style={{ fontSize: 12.5 }}>{l.pts} ball</span>
              {l.reached && <StatusChip tone={l.given ? 'ok' : 'warn'}>{l.given ? 'berildi' : 'kutilmoqda'}</StatusChip>}
            </div>
          ))}
        </div>
        {g.prizes.length > 0 && (
          <div className="muted" style={{ fontSize: 12.5, marginTop: 12 }}>
            Oy g'oliblariga: {g.prizes.map((x, i) => `${i + 1}-o'rin — ${x}`).join(' · ')}
          </div>
        )}
      </div>

      <div>
        <SectionTitle title="Guruh reytingi" sub={g.periodLabel} />
        <div className="card flush">
          {g.top.map((r, i) => (
            <div
              key={`${r.rank}_${i}`}
              className="st-li"
              style={{ minHeight: 50, background: r.isMe ? 'var(--accentSoft)' : undefined, borderTop: i ? '1px solid var(--border)' : undefined }}
            >
              <div className="st-num" style={{ width: 30, textAlign: 'center', color: r.rank <= 3 ? '#b7791f' : 'var(--muted)' }}>{r.rank}</div>
              <div className="st-li-main">
                <div className="st-li-title" style={{ fontSize: 14.5, fontWeight: r.isMe ? 800 : 600 }}>
                  {r.fullName} {r.isMe && <StatusChip tone="info">Siz</StatusChip>}
                </div>
              </div>
              <div className="st-num" style={{ fontSize: 16 }}>{fmtStars(r.total)}</div>
            </div>
          ))}
        </div>
      </div>

      <div className="muted" style={{ fontSize: 12.5, lineHeight: 1.5 }}>
        Qanday ball olinadi: darsga kelish +{p.present}, o'z vaqtida +{p.punctual}, uy vazifasi +{p.homeworkDone} (qisman +{p.homeworkPartial}),
        darsdagi faollik {p.participationMax} ★ gacha, test 100% uchun +{p.testMax}.
      </div>
    </div>
  )
}
