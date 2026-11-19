import { useEffect, useState } from 'react';
import { request } from './api/client';
import { Login, type Session } from './features/auth/Login';
import { Conversations } from './features/conversations/Conversations';
import { Assignments, Operators } from './features/operators/Operators';
import { Outbox } from './features/outbox/Outbox';
import { Knowledge } from './features/knowledge/Knowledge';
import { Cases } from './features/cases/Cases';
import { DraftReviews } from './features/reviews/DraftReviews';
import { Handoffs } from './features/handoffs/Handoffs';

type Page = 'overview' | 'conversations' | 'outbox' | 'operators' | 'assignments' | 'knowledge' | 'cases' | 'reviews' | 'handoffs';
const pages: { id: Page; title: string; icon: string; admin?: boolean; subtitle: string }[] = [
  { id: 'overview', title: 'Overview', icon: '◫', subtitle: 'Your community, all in one place.' },
  { id: 'conversations', title: 'Conversations', icon: '◷', subtitle: 'Listen, respond and retrieve conversation history.' },
  { id: 'knowledge', title: 'Sources', icon: '▤', admin: true, subtitle: 'Review guidance and its sources before approving them.' },
  { id: 'reviews', title: 'Draft reviews', icon: '✓', subtitle: 'Review the exact text in a local test without sending it.' },
  { id: 'handoffs', title: 'Human support', icon: '♧', subtitle: 'Handle conversations that need review.' },
  { id: 'cases', title: 'Cases', icon: '◫', subtitle: 'Track reports and their next internal review.' },
  { id: 'outbox', title: 'Outbox', icon: '↗', subtitle: 'Review acknowledgements before they are sent.' },
  { id: 'operators', title: 'Operators', icon: '♧', admin: true, subtitle: 'Manage team access.' },
  { id: 'assignments', title: 'Assignments', icon: '⇄', admin: true, subtitle: 'Assign each conversation to a responsible operator.' }
];

function useHealth() {
  const [health, setHealth] = useState<'checking' | 'ready' | 'offline'>('checking');
  useEffect(() => {
    let active = true;
    const check = () => { void request('/api/health/ready').then(() => { if (active) setHealth('ready'); }).catch(() => { if (active) setHealth('offline'); }); };
    check(); const interval = window.setInterval(check, 30000);
    return () => {active = false; window.clearInterval(interval);};
  }, []);
  return health;
}

function Dashboard({ session, health, navigate }: { session: Session; health: string; navigate: (page: Page) => void }) {
  return <><section className="hero"><div><span className="eyebrow">PILOT · QUEENS, NEW YORK</span><h2>One conversation.<br />A more connected community.</h2><p>Comunibot brings together conversations, reviewed knowledge and community request tracking. The active pilot tests this workflow for missed collections in Queens.</p><button onClick={() => navigate('conversations')} className="light-button">Open conversations ↗</button></div><div className="hero-art" aria-hidden="true"><div className="bubble">Hi, what happened<br />in your neighborhood? <span>•••</span></div><div className="bubble reply">We are here to help. ↗</div><div className="art-label">COMMUNITY + SUPPORT</div></div></section><div className="summary-grid"><section className="card"><span className="eyebrow">CONNECTION</span><h3>{health === 'ready' ? 'System available' : health === 'checking' ? 'Checking…' : 'Check connection'}</h3><p className="muted">{health === 'ready' ? 'API and PostgreSQL schema are available.' : 'Checking live backend availability.'}</p></section><section className="card"><span className="eyebrow">YOUR SESSION</span><h3>{session.admin ? 'Administrator' : 'Operator'}</h3><p className="muted">Expires at {new Date(session.expires).toLocaleTimeString('en-US', {hour: '2-digit', minute: '2-digit'})}.</p></section><section className="card"><span className="eyebrow">WHATSAPP CHANNEL</span><h3>Local review</h3><p className="muted">Approving an acknowledgement does not send it automatically.</p></section></div><section className="card"><div className="row between"><h2>Your next action</h2><span className="small muted">Available tools</span></div><div className="quick-grid">{pages.filter(p => p.id !== 'overview' && (!p.admin || session.admin)).map(p => <button className="quick-action" key={p.id} onClick={() => navigate(p.id)}><span className="quick-icon">{p.icon}</span><strong>{p.title}</strong><span>{p.subtitle}</span><b>↗</b></button>)}</div></section><section className="roadmap"><h3>Coming next to Comunibot</h3><p>Citizen consent through the live channel · Broader document retrieval · Evidence-based deadlines</p><span className="small muted">This panel supports local testing. A citizen pilot requires completing these capabilities and validating the live channel.</span></section></>;
}

export function App() {
  const [session, setSession] = useState<Session | null>(null);
  const [page, setPage] = useState<Page>('overview');
  const health = useHealth();
  useEffect(() => {
    if (!session) return;
    const check = () => { if (Date.now() >= session.expires) { setSession(null); setPage('overview'); } };
    const timer = window.setInterval(check, 1000);
    return () => window.clearInterval(timer);
  }, [session]);
  if (!session) return <Login onLogin={value => {setSession(value); setPage('overview');}}/>;
  const current = pages.find(p => p.id === page)!;
  return <div className="workspace"><a className="skip-link" href="#content">Skip to content</a><aside className="sidebar"><div className="brand"><b className="logo">c.</b>Comunibot</div><div className="workspace-label"><span className="avatar">Q</span><div><strong>Comunibot</strong><small>Active pilot · Queens</small></div></div><span className="nav-label">OPERATIONS</span><nav aria-label="Main navigation">{pages.filter(p => !p.admin || session.admin).map(p => <button key={p.id} aria-current={page === p.id ? 'page' : undefined} className={page === p.id ? 'active' : ''} onClick={() => setPage(p.id)}><span aria-hidden="true">{p.icon}</span>{p.title}</button>)}</nav><div className="sidebar-bottom"><div className="local-label"><i/> Local test environment</div><p>Synthetic data.<br />Support with purpose.</p><div className="profile"><span className="avatar">{session.subject.slice(0, 1).toUpperCase()}</span><div><strong>{session.subject}</strong><small>{session.admin ? 'Administrator' : 'Operator'}</small></div></div><button className="secondary full" onClick={() => {setSession(null); setPage('overview');}}>Sign out</button></div></aside><div className="workspace-main"><header className="topbar"><span>Workspace <span className="muted">/ {current.title}</span></span><span className={`connection ${health}`} role="status"><i/>{health === 'ready' ? 'System available' : health === 'checking' ? 'Checking…' : 'Data connection unavailable'}</span></header><main id="content"><div className="page-heading"><div><h1>{current.title}</h1><p className="muted">{current.subtitle}</p></div><span className="pill">QUEENS · PILOT</span></div>{page === 'overview' && <Dashboard session={session} health={health} navigate={setPage}/>}
    <div hidden={page !== 'conversations'}><Conversations token={session.token}/></div>
    <div hidden={page !== 'outbox'}><Outbox token={session.token}/></div>
    <div hidden={page !== 'reviews'}><DraftReviews token={session.token}/></div>
    <div hidden={page !== 'handoffs'}><Handoffs token={session.token}/></div>
    <div hidden={page !== 'cases'}><Cases token={session.token}/></div>
    {session.admin && <div hidden={page !== 'knowledge'}><Knowledge token={session.token}/></div>}
    {session.admin && <><div hidden={page !== 'operators'}><Operators token={session.token}/></div><div hidden={page !== 'assignments'}><Assignments token={session.token}/></div></>}
    <footer>Comunibot · A better connected community.<span>Local operations panel</span></footer></main></div></div>;
}
