import { Atom, Braces, CodeXml, Database, GitBranch, Layers, Monitor, Server, Terminal, Wrench } from 'lucide-react';
import { useState } from 'react';
import { apiUrl } from '../../lib/apiUrl';
import { resolvePlatformIcon } from './platformIconRegistry';
import type { PublicItem } from './publicService';
import './skillCards.css';

function SkillIcon({ item }: { item: PublicItem }) {
  const [failed, setFailed] = useState<string>();
  const name = item.name ?? '';
  const source = item.media_id ? apiUrl('/api/media/' + encodeURIComponent(item.media_id)) : undefined;
  const local = resolvePlatformIcon(name, '').assetUrl;
  if (source && source !== failed) {
    return <img src={source} alt="" loading="lazy" decoding="async" onError={() => setFailed(source)} />;
  }
  if (local) return <img src={local} alt="" loading="lazy" />;
  const subject = name + ' ' + (item.category ?? '');
  const Icon = /react/i.test(name) ? Atom : /git|version control/i.test(subject) ? GitBranch
    : /database|sql|mongo/i.test(subject) ? Database : /backend|server|api/i.test(subject) ? Server
    : /frontend|interface|design/i.test(subject) ? Monitor : /tool|deployment/i.test(subject) ? Wrench
    : /python|shell/i.test(name) ? Terminal : /language/i.test(subject) ? Braces
    : /framework/i.test(subject) ? Layers : CodeXml;
  return <Icon size={23} strokeWidth={1.65} />;
}

export function SkillCards({ items }: { items: PublicItem[] }) {
  return <div className="skill-groups">
    {items.map(item => <article className="skill-card" key={item.id} title={item.description || undefined}>
      <div className="skill-card__icon" aria-hidden="true"><SkillIcon item={item} /></div>
      <h3>{item.name}</h3>
      {item.category && <p>{item.category}</p>}
      {item.is_learning && <small>Currently learning</small>}
    </article>)}
  </div>;
}
