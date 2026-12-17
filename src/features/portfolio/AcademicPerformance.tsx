import { GraduationCap } from 'lucide-react';
import './academicPerformance.css';

type Props = { score?: number | null; scale?: number | null; semester?: number | null; updated?: string | null };

export function AcademicPerformance({ score, scale, semester, updated }: Props) {
  if (score == null || scale == null || !(score >= 0 && scale > 0 && score <= scale)) return null;
  const date = updated?.slice(0, 10);
  return <div className="academic-performance">
    <div>
      <p className="eyebrow">Cumulative GPA</p>
      <p className="academic-score"><span className="sr-only">CGPA: </span>{score.toFixed(2)} <small>/ {scale.toFixed(2)}</small></p>
      {semester != null && <p>Up to semester {semester}</p>}
      {date && <p>Updated <time dateTime={date}>{new Date(date).toLocaleDateString('en-GB', {
        day:'numeric', month:'short', year:'numeric', timeZone:'UTC',
      })}</time></p>}
    </div>
    <div className="academic-ring" aria-hidden="true">
      <svg viewBox="0 0 80 80" fill="none" strokeWidth="4">
        <circle cx="40" cy="40" r="37" stroke="#352f25"/>
        {score > 0 && <circle cx="40" cy="40" r="37" stroke="currentColor" strokeLinecap="round"
          transform="rotate(-90 40 40)" pathLength="1" strokeDasharray={`${score / scale} 1`}/>}
      </svg>
      <GraduationCap size={26} strokeWidth={1.4}/>
    </div>
  </div>;
}
