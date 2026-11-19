import { useState } from 'react';
import { request, requireId } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

interface Entry {conversationId: string; reason: string; state: string; version: number}
export function Handoffs({token}: {token: string}) {
  const operation = useOperation(); const [id, setId] = useState(''); const [entries, setEntries] = useState<Entry[]>([]); const [selected, setSelected] = useState<Entry | null>(null);
  async function list(after = '') {setEntries(await request<Entry[]>(`/api/handoffs?limit=50${after ? `&after=${after}` : ''}`, token));}
  async function transition(state: string) {
    if (!selected) return;
    const entry = selected; setSelected(null);
    setSelected(await request<Entry>(`/api/conversations/${entry.conversationId}/handoff`, token, 'PATCH', {state, version: entry.version}));
    await list();
  }
  return <section className="card"><h2>Atención humana</h2><p>La cola requiere atención de un operador. No se envían avisos externos ni se prometen tiempos de respuesta.</p><fieldset disabled={operation.busy}>
    <button className="secondary" onClick={() => void operation.run(() => list())}>Cargar cola humana</button><ul>{entries.map(entry => <li key={entry.conversationId}><button className="secondary" onClick={() => {setId(entry.conversationId); setSelected(entry);}}>{entry.conversationId} · {entry.reason} · {entry.state}</button></li>)}</ul>
    {entries.length === 50 && <button onClick={() => void operation.run(() => list(entries[entries.length - 1].conversationId))}>Siguiente página de atención</button>}
    <label htmlFor="handoff-id">Conversación para atención humana</label><input id="handoff-id" value={id} onChange={e => {setId(e.target.value); setSelected(null);}}/>
    <button className="secondary" onClick={() => void operation.run(async () => {setSelected(null); setSelected(await request<Entry>(`/api/conversations/${requireId(id)}/handoff`, token));})}>Consultar atención</button>
    <button className="primary" onClick={() => void operation.run(async () => {setSelected(null); setSelected(await request<Entry>(`/api/conversations/${requireId(id)}/handoff`, token, 'POST', {reason: 'citizen_request'})); await list();})}>Solicitar atención en prueba local</button>
    {selected && <article><p>Estado: {selected.state} · Motivo: {selected.reason}</p><div className="row actions"><button disabled={selected.state !== 'pending'} onClick={() => void operation.run(() => transition('in_progress'))}>Iniciar atención</button><button disabled={selected.state !== 'in_progress'} onClick={() => void operation.run(() => transition('closed'))}>Cerrar atención</button><button disabled={selected.state !== 'closed'} onClick={() => void operation.run(() => transition('pending'))}>Reabrir atención</button></div></article>}
  </fieldset><Feedback {...operation}/></section>;
}
