import { useEffect, useState } from 'react';
import { request } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

interface Document { material: string; title: string; sourceUrl: string; guidance: string; recipient: string; contactUrl: string; reviewBy: string }
interface Entry { id: string; document: Document; state: string; version: number }
const empty: Document = {material: 'basura', title: '', sourceUrl: '', guidance: '', recipient: '', contactUrl: '', reviewBy: ''};
const labels: [keyof Document, string, number, string][] = [
  ['title', 'Título de la fuente', 120, 'text'], ['sourceUrl', 'Enlace a la fuente', 400, 'url'],
  ['recipient', 'Destinatario institucional', 120, 'text'], ['contactUrl', 'Canal oficial de contacto', 400, 'url'],
  ['reviewBy', 'Revisar de nuevo antes de', 10, 'date']
];

export function Knowledge({token}: {token: string}) {
  const operation = useOperation();
  const [document, setDocument] = useState<Document>(empty);
  const [questions, setQuestions] = useState<{id: string; topic: string; question: string}[]>([]);
  useEffect(() => { let active = true; void request<{id: string; topic: string; question: string}[]>('/api/knowledge/questions', token).then(items => { if (active) setQuestions(items); }).catch(() => {}); return () => {active = false;}; }, [token]);
  const [entries, setEntries] = useState<Entry[]>([]);
  const [selected, setSelected] = useState<Entry | null>(null);
  const [confirmed, setConfirmed] = useState(false);
  async function list(after = '') {
    setEntries(await request<Entry[]>(`/api/knowledge?limit=50${after ? `&after=${after}` : ''}`, token));
  }
  async function review(state: string) {
    if (!selected || !confirmed) return;
    const current = selected;
    setSelected(null); setConfirmed(false);
    setSelected(await request<Entry>(`/api/knowledge/${current.id}`, token, 'PATCH', {state, version: current.version, confirmedReview: true}));
    await list();
    operation.setNotice(state === 'approved' ? 'Fuente aprobada. Las respuestas nuevas pueden utilizarla mientras esté vigente.' : 'Fuente retirada de respuestas nuevas.');
  }
  return <div className="two-columns"><section className="card"><h2>Registrar fuente</h2>
    <p>Solo orientación revisada y pública. No incluyas datos de ciudadanos. Una fuente nueva queda pendiente.</p>
    <form onSubmit={event => {event.preventDefault(); void operation.run(async () => {
      setSelected(null); setConfirmed(false);
      const entry = await request<Entry>('/api/knowledge', token, 'POST', document);
      setSelected(entry); setDocument(empty); await list(); operation.setNotice('Fuente guardada, pendiente de revisión humana.');
    });}}><fieldset disabled={operation.busy}>
      <label htmlFor="knowledge-material">Tema o pregunta</label><select id="knowledge-material" value={document.material} onChange={e => setDocument({...document, material: e.target.value})}><option value="basura">Basura</option><option value="reciclaje">Reciclaje</option>{questions.map(q => <option key={q.id} value={q.id}>{q.topic}: {q.question}</option>)}</select>
      {labels.map(([key, label, maxLength, type]) => <div key={key}><label htmlFor={`knowledge-${key}`}>{label}</label><input id={`knowledge-${key}`} required type={type} maxLength={maxLength} value={document[key]} onChange={e => setDocument({...document, [key]: e.target.value})}/></div>)}
      <label htmlFor="knowledge-guidance">Orientación que podrá ver el ciudadano</label><textarea id="knowledge-guidance" required maxLength={600} value={document.guidance} onChange={e => setDocument({...document, guidance: e.target.value})}/>
      <button className="primary">Guardar fuente pendiente</button>
    </fieldset></form></section>
    <section className="card"><h2>Revisar fuentes</h2><fieldset disabled={operation.busy}>
      <button className="secondary" onClick={() => void operation.run(() => list())}>Cargar fuentes</button>
      <ul>{entries.map(entry => <li key={entry.id}><button className="secondary" onClick={() => void operation.run(async () => {
        setSelected(null); setConfirmed(false); setSelected(await request<Entry>(`/api/knowledge/${entry.id}`, token));
      })}>{entry.document.title} · {entry.state}</button></li>)}</ul>
      {entries.length === 50 && <button onClick={() => void operation.run(() => list(entries[entries.length - 1].id))}>Siguientes fuentes</button>}
      {selected && <article><h3>{selected.document.title}</h3><p>Tema: {selected.document.material} · Estado: {selected.state}</p>
        <p>{selected.document.guidance}</p><p>Destinatario: {selected.document.recipient}</p>
        <p><a href={selected.document.sourceUrl} target="_blank" rel="noopener noreferrer">Abrir fuente original</a> · <a href={selected.document.contactUrl} target="_blank" rel="noopener noreferrer">Ver canal oficial</a></p>
        <p>Vigencia de revisión: {selected.document.reviewBy}</p>
        <label><input type="checkbox" checked={confirmed} onChange={e => setConfirmed(e.target.checked)}/> He revisado la fuente, su vigencia, orientación y destinatario.</label>
        <div className="row actions"><button className="primary" disabled={!confirmed || selected.state !== 'draft'} onClick={() => void operation.run(() => review('approved'))}>Aprobar fuente</button>
        <button className="danger" disabled={!confirmed || selected.state === 'withdrawn'} onClick={() => void operation.run(() => review('withdrawn'))}>Retirar fuente</button></div>
      </article>}
    </fieldset><Feedback {...operation}/></section></div>;
}
