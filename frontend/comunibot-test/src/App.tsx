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
  { id: 'overview', title: 'Resumen', icon: '◫', subtitle: 'Tu comunidad, en un solo lugar.' },
  { id: 'conversations', title: 'Conversaciones', icon: '◷', subtitle: 'Escucha, responde y recupera el historial.' },
  { id: 'knowledge', title: 'Fuentes', icon: '▤', admin: true, subtitle: 'Revisa la orientación y sus fuentes antes de aprobarlas.' },
  { id: 'reviews', title: 'Revisión de borradores', icon: '✓', subtitle: 'Comprueba el texto exacto en una prueba local sin envío.' },
  { id: 'handoffs', title: 'Atención humana', icon: '♧', subtitle: 'Atiende conversaciones que requieren revisión.' },
  { id: 'cases', title: 'Casos', icon: '◫', subtitle: 'Da seguimiento al reporte y a la próxima revisión interna.' },
  { id: 'outbox', title: 'Bandeja de salida', icon: '↗', subtitle: 'Revisa los acuses antes de su futuro envío.' },
  { id: 'operators', title: 'Operadores', icon: '♧', admin: true, subtitle: 'Gestiona la habilitación de tu equipo.' },
  { id: 'assignments', title: 'Asignaciones', icon: '⇄', admin: true, subtitle: 'Conecta cada conversación con su responsable.' }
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
  return <><section className="hero"><div><span className="eyebrow">PILOTO · QUEENS, NUEVA YORK</span><h2>Una conversación.<br />Una comunidad más conectada.</h2><p>Comunibot organiza conversaciones, conocimiento revisado y seguimiento de solicitudes comunitarias. El piloto activo prueba este recorrido con recolección omitida en Queens.</p><button onClick={() => navigate('conversations')} className="light-button">Abrir conversaciones ↗</button></div><div className="hero-art" aria-hidden="true"><div className="bubble">Hola, ¿qué pasó<br />en tu barrio? <span>•••</span></div><div className="bubble reply">Estamos para ayudarte. ↗</div><div className="art-label">COMUNIDAD + ACOMPAÑAMIENTO</div></div></section><div className="summary-grid"><section className="card"><span className="eyebrow">CONEXIÓN</span><h3>{health === 'ready' ? 'Sistema disponible' : health === 'checking' ? 'Comprobando…' : 'Revisar conexión'}</h3><p className="muted">{health === 'ready' ? 'API y esquema PostgreSQL disponibles.' : 'Se consulta la disponibilidad real del backend.'}</p></section><section className="card"><span className="eyebrow">TU SESIÓN</span><h3>{session.admin ? 'Administrador' : 'Operador'}</h3><p className="muted">Expira a las {new Date(session.expires).toLocaleTimeString('es', {hour: '2-digit', minute: '2-digit'})}.</p></section><section className="card"><span className="eyebrow">CANAL WHATSAPP</span><h3>Revisión local</h3><p className="muted">Aprobar un acuse no lo envía automáticamente.</p></section></div><section className="card"><div className="row between"><h2>Tu siguiente acción</h2><span className="small muted">Herramientas disponibles</span></div><div className="quick-grid">{pages.filter(p => p.id !== 'overview' && (!p.admin || session.admin)).map(p => <button className="quick-action" key={p.id} onClick={() => navigate(p.id)}><span className="quick-icon">{p.icon}</span><strong>{p.title}</strong><span>{p.subtitle}</span><b>↗</b></button>)}</div></section><section className="roadmap"><h3>Próximamente en Comunibot</h3><p>Consentimiento ciudadano por canal real · Recuperación documental ampliada · Plazos con fuentes verificadas</p><span className="small muted">El panel permite pruebas locales; el piloto con ciudadanos requiere cerrar estas capacidades y validar el canal real.</span></section></>;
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
  return <div className="workspace"><a className="skip-link" href="#content">Ir al contenido</a><aside className="sidebar"><div className="brand"><b className="logo">c.</b>Comunibot</div><div className="workspace-label"><span className="avatar">Q</span><div><strong>Comunibot</strong><small>Piloto activo · Queens</small></div></div><span className="nav-label">OPERACIÓN</span><nav aria-label="Navegación principal">{pages.filter(p => !p.admin || session.admin).map(p => <button key={p.id} aria-current={page === p.id ? 'page' : undefined} className={page === p.id ? 'active' : ''} onClick={() => setPage(p.id)}><span aria-hidden="true">{p.icon}</span>{p.title}</button>)}</nav><div className="sidebar-bottom"><div className="local-label"><i/> Entorno local de pruebas</div><p>Datos ficticios.<br />Atención con propósito.</p><div className="profile"><span className="avatar">{session.subject.slice(0, 1).toUpperCase()}</span><div><strong>{session.subject}</strong><small>{session.admin ? 'Administrador' : 'Operador'}</small></div></div><button className="secondary full" onClick={() => {setSession(null); setPage('overview');}}>Cerrar sesión</button></div></aside><div className="workspace-main"><header className="topbar"><span>Espacio de trabajo <span className="muted">/ {current.title}</span></span><span className={`connection ${health}`} role="status"><i/>{health === 'ready' ? 'Sistema disponible' : health === 'checking' ? 'Comprobando…' : 'Sin conexión a datos'}</span></header><main id="content"><div className="page-heading"><div><h1>{current.title}</h1><p className="muted">{current.subtitle}</p></div><span className="pill">QUEENS · PILOTO</span></div>{page === 'overview' && <Dashboard session={session} health={health} navigate={setPage}/>}
    <div hidden={page !== 'conversations'}><Conversations token={session.token}/></div>
    <div hidden={page !== 'outbox'}><Outbox token={session.token}/></div>
    <div hidden={page !== 'reviews'}><DraftReviews token={session.token}/></div>
    <div hidden={page !== 'handoffs'}><Handoffs token={session.token}/></div>
    <div hidden={page !== 'cases'}><Cases token={session.token}/></div>
    {session.admin && <div hidden={page !== 'knowledge'}><Knowledge token={session.token}/></div>}
    {session.admin && <><div hidden={page !== 'operators'}><Operators token={session.token}/></div><div hidden={page !== 'assignments'}><Assignments token={session.token}/></div></>}
    <footer>Comunibot · Una comunidad mejor conectada.<span>Panel de operación local</span></footer></main></div></div>;
}
