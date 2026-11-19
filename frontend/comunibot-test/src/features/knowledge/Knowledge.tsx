import { useEffect, useState } from 'react';
import { request } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

interface Document { material: string; title: string; sourceUrl: string; guidance: string; recipient: string; contactUrl: string; reviewBy: string }
interface Entry { id: string; document: Document; state: string; version: number }
const empty: Document = {material: 'basura', title: '', sourceUrl: '', guidance: '', recipient: '', contactUrl: '', reviewBy: ''};
const labels: [keyof Document, string, number, string][] = [
  ['title', 'Source title', 120, 'text'], ['sourceUrl', 'Source URL', 400, 'url'],
  ['recipient', 'Institutional recipient', 120, 'text'], ['contactUrl', 'Official contact channel', 400, 'url'],
  ['reviewBy', 'Review again by', 10, 'date']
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
    operation.setNotice(state === 'approved' ? 'Source approved. New responses may use it while it remains valid.' : 'Source withdrawn from new responses.');
  }
  return <div className="two-columns"><section className="card"><h2>Register source</h2>
    <p>Use reviewed, public guidance only. Do not include citizen data. New sources start as pending.</p>
    <form onSubmit={event => {event.preventDefault(); void operation.run(async () => {
      setSelected(null); setConfirmed(false);
      const entry = await request<Entry>('/api/knowledge', token, 'POST', document);
      setSelected(entry); setDocument(empty); await list(); operation.setNotice('Source saved, pending human review.');
    });}}><fieldset disabled={operation.busy}>
      <label htmlFor="knowledge-material">Topic or question</label><select id="knowledge-material" value={document.material} onChange={e => setDocument({...document, material: e.target.value})}><option value="basura">Garbage</option><option value="reciclaje">Recycling</option>{questions.map(q => <option key={q.id} value={q.id}>{q.topic}: {q.question}</option>)}</select>
      {labels.map(([key, label, maxLength, type]) => <div key={key}><label htmlFor={`knowledge-${key}`}>{label}</label><input id={`knowledge-${key}`} required type={type} maxLength={maxLength} value={document[key]} onChange={e => setDocument({...document, [key]: e.target.value})}/></div>)}
      <label htmlFor="knowledge-guidance">Guidance shown to the citizen</label><textarea id="knowledge-guidance" required maxLength={600} value={document.guidance} onChange={e => setDocument({...document, guidance: e.target.value})}/>
      <button className="primary">Save pending source</button>
    </fieldset></form></section>
    <section className="card"><h2>Review sources</h2><fieldset disabled={operation.busy}>
      <button className="secondary" onClick={() => void operation.run(() => list())}>Load sources</button>
      <ul>{entries.map(entry => <li key={entry.id}><button className="secondary" onClick={() => void operation.run(async () => {
        setSelected(null); setConfirmed(false); setSelected(await request<Entry>(`/api/knowledge/${entry.id}`, token));
      })}>{entry.document.title} · {entry.state}</button></li>)}</ul>
      {entries.length === 50 && <button onClick={() => void operation.run(() => list(entries[entries.length - 1].id))}>Next sources</button>}
      {selected && <article><h3>{selected.document.title}</h3><p>Topic: {selected.document.material === 'basura' ? 'Garbage' : selected.document.material === 'reciclaje' ? 'Recycling' : selected.document.material} · Status: {selected.state}</p>
        <p>{selected.document.guidance}</p><p>Recipient: {selected.document.recipient}</p>
        <p><a href={selected.document.sourceUrl} target="_blank" rel="noopener noreferrer">Open original source</a> · <a href={selected.document.contactUrl} target="_blank" rel="noopener noreferrer">View official channel</a></p>
        <p>Review valid through: {selected.document.reviewBy}</p>
        <label><input type="checkbox" checked={confirmed} onChange={e => setConfirmed(e.target.checked)}/> I have reviewed the source, its validity, guidance and recipient.</label>
        <div className="row actions"><button className="primary" disabled={!confirmed || selected.state !== 'draft'} onClick={() => void operation.run(() => review('approved'))}>Approve source</button>
        <button className="danger" disabled={!confirmed || selected.state === 'withdrawn'} onClick={() => void operation.run(() => review('withdrawn'))}>Withdraw source</button></div>
      </article>}
    </fieldset><Feedback {...operation}/></section></div>;
}
