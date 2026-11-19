import { useState } from 'react';
import { request, requireId } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

interface Entry { id: string; conversationId: string; state: string; outcome: string | null; followUpAt: string | null; version: number; snapshot: {material: string; neighborhood: string; intersection: string; scheduledDate: string} }
interface Queue { id: string; conversationId: string; state: string; followUpAt: string | null; version: number }
interface Event { id: number; action: string; state: string; outcome: string | null; followUpAt: string | null; version: number; createdAt: string }
const states = {open: 'Abierto', in_progress: 'En atención', resolved: 'Resuelto', closed: 'Cerrado'};
// Mirrors the available actions in CaseLifecycle; the API remains authoritative.
const nextStates: Record<string, string[]> = {
  open: ['open', 'in_progress'],
  in_progress: ['in_progress', 'resolved'],
  resolved: ['resolved', 'closed', 'in_progress'],
  closed: ['closed', 'in_progress']
};
function localDateInput(value: string | null) {
  const date = value ? new Date(value) : null;
  return date ? new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16) : '';
}
export function Cases({token}: {token: string}) {
  const operation = useOperation();
  const [id, setId] = useState(''); const [entry, setEntry] = useState<Entry | null>(null);
  const [queue, setQueue] = useState<Queue[]>([]); const [events, setEvents] = useState<Event[]>([]);
  const [state, setState] = useState('open'); const [outcome, setOutcome] = useState(''); const [followUp, setFollowUp] = useState('');
  const [dueOnly, setDueOnly] = useState(false);
  function display(value: Entry) {
    setEntry(value); setState(value.state); setOutcome(value.outcome ?? '');
    setFollowUp(localDateInput(value.followUpAt));
  }
  async function load(value: string, create = false) {
    const valid = requireId(value); setEntry(null); setEvents([]);
    display(await request<Entry>(`/api/conversations/${valid}/case`, token, create ? 'POST' : 'GET'));
  }
  async function list(after = '') {
    setQueue(await request<Queue[]>(`/api/cases?limit=50&dueOnly=${dueOnly}${after ? `&after=${after}` : ''}`, token));
  }
  return <div className="two-columns"><section className="card"><h2>Seguimiento del reporte</h2><p>Un caso interno por conversación. No equivale a una solicitud presentada a NYC311.</p>
    <fieldset disabled={operation.busy}><label htmlFor="case-id">Conversación del caso</label><input id="case-id" value={id} onChange={e => {setId(e.target.value); setEntry(null); setEvents([]);}}/>
    <div className="row actions"><button className="secondary" onClick={() => void operation.run(() => load(id))}>Consultar caso</button><button className="primary" onClick={() => void operation.run(() => load(id, true))}>Crear caso del reporte confirmado</button></div>
    {entry && <article><h3>Caso {entry.id}</h3><p>{entry.snapshot.material} · {entry.snapshot.neighborhood} · {entry.snapshot.intersection} · {entry.snapshot.scheduledDate}</p>
      <label htmlFor="case-state">Estado del caso</label><select id="case-state" value={state} onChange={e => {setState(e.target.value); setOutcome(''); if (['resolved','closed'].includes(e.target.value)) setFollowUp('');}}>{Object.entries(states).filter(([value]) => nextStates[entry.state]?.includes(value)).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select>
      {['resolved','closed'].includes(state) ? <><label htmlFor="case-outcome">Resultado registrado por el operador</label><select id="case-outcome" value={outcome} onChange={e => setOutcome(e.target.value)}><option value="">Selecciona un resultado</option><option value="collection_completed">Recolección completada</option><option value="redirected">Derivado a otra atención</option><option value="unable_to_confirm">No fue posible confirmar</option></select></> : <><label htmlFor="case-followup">Próxima revisión interna (hora local)</label><input id="case-followup" type="datetime-local" value={followUp} onChange={e => setFollowUp(e.target.value)}/><p className="muted">Recordatorio interno; no es un plazo legal ni una notificación externa.</p></>}
      <button className="primary" disabled={['resolved','closed'].includes(state) && !outcome} onClick={() => void operation.run(async () => {
        const current = entry; setEntry(null); setEvents([]);
        const followUpAt = followUp === localDateInput(current.followUpAt) ? current.followUpAt : followUp ? new Date(followUp).toISOString() : null;
        display(await request<Entry>(`/api/conversations/${current.conversationId}/case`, token, 'PATCH', {state, outcome: outcome || null, followUpAt, version: current.version}));
        operation.setNotice('Caso actualizado.');
      })}>Guardar seguimiento</button>
      <button className="secondary" onClick={() => void operation.run(async () => setEvents(await request<Event[]>(`/api/conversations/${entry.conversationId}/case/history?limit=100`, token)))}>Ver historial del caso</button>
    </article>}
    </fieldset><Feedback {...operation}/><ol>{events.map(event => <li key={event.id}>{new Date(event.createdAt).toLocaleString()} · {event.state} · {event.outcome ?? 'Sin resultado'} · revisión {event.version}</li>)}</ol>
    {entry && events.length === 100 && <button disabled={operation.busy} onClick={() => void operation.run(async () => setEvents(await request<Event[]>(`/api/conversations/${entry.conversationId}/case/history?limit=100&after=${events[events.length - 1].id}`, token)))}>Siguiente página del historial</button>}
    </section><section className="card"><h2>Cola de casos</h2><fieldset disabled={operation.busy}><label><input type="checkbox" checked={dueOnly} onChange={e => {setDueOnly(e.target.checked); setQueue([]);}}/> Solo revisiones internas pendientes por fecha</label><button className="secondary" onClick={() => void operation.run(() => list())}>Cargar casos</button>
      <ul>{queue.map(item => <li key={item.id}><button className="secondary" onClick={() => void operation.run(async () => {setId(item.conversationId); await load(item.conversationId);})}>{item.id} · {states[item.state as keyof typeof states]}{item.followUpAt ? ` · ${new Date(item.followUpAt).toLocaleString()}` : ''}</button></li>)}</ul>
      {queue.length === 50 && <button onClick={() => void operation.run(() => list(queue[queue.length - 1].conversationId))}>Siguientes casos</button>}
    </fieldset></section></div>;
}
