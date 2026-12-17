import { useMemo, useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Github, ArrowUpRight } from 'lucide-react';
import { activity, calendar, type Activity } from './activityService';
import './activity.css';

function Calendar({ data }: { data: Activity }) {
  const cells = useMemo(()=>calendar(data),[data]);
  const [index, setIndex] = useState(cells.length - 1);
  const grid = useRef<HTMLDivElement>(null);
  const current = cells[Math.min(index, cells.length - 1)];
  const total = data.days.reduce((sum, day) => sum + day.count, 0);
  const partial = cells.some(cell => cell.date >= data.joined && cell.level === undefined);
  return <>
    <p>{data.days.length === 0 ? 'This period is unavailable.' :
      (total ? total.toLocaleString() + ' contributions' : 'No contributions') + (partial ? ' · partial data' : ' in this period')}</p>
    <div className="activity-scroll" ref={grid} role="group" aria-label="Daily contributions. Use arrow keys to move between days.">
      <div className="activity-grid">
        {['Sun','Mon','Tue','Wed','Thu','Fri','Sat'].map((d,i) =>
          <small key={d} style={{ gridRow: i+2, gridColumn: 1 }}>{i%2 ? d : ''}</small>)}
        {cells.filter(c => c.month).map(c => <small key={c.date} style={{gridColumn:c.column,gridRow:1}}>{c.month}</small>)}
        {cells.map((c,i) => <button key={c.date} type="button" data-level={c.level} tabIndex={c===current?0:-1}
          style={{gridColumn:c.column,gridRow:c.row}} title={c.label} aria-label={c.label}
          onFocus={()=>setIndex(i)} onClick={()=>setIndex(i)} onMouseEnter={()=>setIndex(i)}
          onKeyDown={event=>{
            const target = ({ArrowLeft:i-7,ArrowRight:i+7,ArrowDown:i+1,ArrowUp:i-1,Home:0,End:cells.length-1} as Record<string,number>)[event.key];
            if (target === undefined) return;
            event.preventDefault();
            grid.current?.querySelectorAll('button')[Math.max(0, Math.min(cells.length-1,target))].focus();
          }} />)}
      </div>
    </div>
    <div className="activity-line"><output>{current.label}</output>
      <span className="activity-key">Less {[0,1,2,3,4].map(level=><i key={level} data-level={level}/>)} More · <i/> Missing</span>
    </div>
  </>;
}

export default function GitHubActivity({title,description}:{title:string|null;description:string|null}) {
  const [period,setPeriod]=useState('');
  const query=useQuery({queryKey:['github',period],queryFn:({signal})=>activity(period,signal),staleTime:120000,retry:1});
  const data=query.data;
  const snapshot=data && !data.waiting ? data : null;
  const year=Number(snapshot?.today.slice(0,4));
  const stats=snapshot?.stats;
  const incomplete=Boolean(stats?.missing);
  return <section className="container section activity" id="github">
    <header className="public-heading">
      {data && <a className="eyebrow" href={'https://github.com/'+data.username} target="_blank" rel="noopener noreferrer">
        <Github size={18}/> @{data.username} <ArrowUpRight size={14}/></a>}
      <h2 className="display">{title || 'GitHub Activity'}</h2>
      {description && <p className="muted">{description}</p>}
    </header>
    {query.isPending && <div role="status" className="activity-loading">Loading activity…<div aria-hidden="true"/></div>}
    {query.isError && <p role="status">Unable to refresh activity. <button className="text-link" onClick={()=>void query.refetch()}>Retry</button></p>}
    {data?.waiting && <p role="status">Waiting for the first GitHub import.</p>}
    {snapshot && stats && <>
      {(incomplete || snapshot.stale || query.isError) && <p role="status">{incomplete ? 'History incomplete · '+stats.missing+' days missing. Statistics cover imported days only. ' : ''}{snapshot.stale || query.isError ? 'Showing the last saved snapshot.' : ''}</p>}
      <dl className="activity-stats">
        {[[incomplete?'Imported contributions':'Lifetime contributions',stats.total],['This year',stats.thisYear],
          ['Current streak',stats.current],['Longest streak',stats.longest]].map(([label,value],i)=>
          <div key={label}><dt>{label}</dt><dd>{value.toLocaleString()}{i>=2 && <small> {value===1?'day':'days'}</small>}</dd></div>)}
      </dl>
      <div className="activity-panel">
        <div className="activity-line">
          <label>Period <select value={period} onChange={e=>setPeriod(e.target.value)}>
            <option value="">{year}</option><option value="rolling">Last 365 days</option>
            {Array.from({length:year-Number(snapshot.joined.slice(0,4))},(_,i)=><option key={i}>{year-1-i}</option>)}
          </select></label>
          <span>Last 365 days · {stats.rolling.toLocaleString()} contributions</span>
        </div>
        <Calendar data={snapshot} key={period}/>
      </div>
      <div className="activity-line">
        <span>{stats.active.toLocaleString()} active days {stats.best && ' · Best day '+stats.best.date+' ('+stats.best.count+')'}</span>
        <span>Updated <time>{new Date(snapshot.synced*1000).toLocaleString()}</time> · Calendar in UTC</span>
      </div>
    </>}
    {period && !snapshot && <button type="button" className="text-link" onClick={()=>setPeriod('')}>Back to current year</button>}
  </section>;
}
