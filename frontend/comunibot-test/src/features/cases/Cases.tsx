import { useState } from 'react';
import { request, requireId } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

interface Entry { id: string; conversationId: string; state: string; outcome: string | null; followUpAt: string | null; version: number; snapshot: {material: string; neighborhood: string; intersection: string; scheduledDate: string} }
interface Queue { id: string; conversationId: string; state: string; followUpAt: string | null; version: number }
interface Event { id: number; action: string; state: string; outcome: string | null; followUpAt: string | null; version: number; createdAt: string }
const states = {open: 'Open', in_progress: 'In progress', resolved: 'Resolved', closed: 'Closed'};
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
  return <div className="two-columns"><section className="card"><h2>Report tracking</h2><p>One internal case per conversation. This is not a request submitted to NYC311.</p>
    <fieldset disabled={operation.busy}><label htmlFor="case-id">Case conversation</label><input id="case-id" value={id} onChange={e => {setId(e.target.value); setEntry(null); setEvents([]);}}/>
    <div className="row actions"><button className="secondary" onClick={() => void operation.run(() => load(id))}>View case</button><button className="primary" onClick={() => void operation.run(() => load(id, true))}>Create case from confirmed report</button></div>
    {entry && <article><h3>Case {entry.id}</h3><p>{entry.snapshot.material === 'basura' ? 'Garbage' : entry.snapshot.material === 'reciclaje' ? 'Recycling' : entry.snapshot.material} · {entry.snapshot.neighborhood} · {entry.snapshot.intersection} · {entry.snapshot.scheduledDate}</p>
      <label htmlFor="case-state">Case status</label><select id="case-state" value={state} onChange={e => {setState(e.target.value); setOutcome(''); if (['resolved','closed'].includes(e.target.value)) setFollowUp('');}}>{Object.entries(states).filter(([value]) => nextStates[entry.state]?.includes(value)).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select>
      {['resolved','closed'].includes(state) ? <><label htmlFor="case-outcome">Outcome recorded by the operator</label><select id="case-outcome" value={outcome} onChange={e => setOutcome(e.target.value)}><option value="">Select an outcome</option><option value="collection_completed">Collection completed</option><option value="redirected">Referred for other support</option><option value="unable_to_confirm">Unable to confirm</option></select></> : <><label htmlFor="case-followup">Next internal review (local time)</label><input id="case-followup" type="datetime-local" value={followUp} onChange={e => setFollowUp(e.target.value)}/><p className="muted">Internal reminder; not a legal deadline or an external notification.</p></>}
      <button className="primary" disabled={['resolved','closed'].includes(state) && !outcome} onClick={() => void operation.run(async () => {
        const current = entry; setEntry(null); setEvents([]);
        const followUpAt = followUp === localDateInput(current.followUpAt) ? current.followUpAt : followUp ? new Date(followUp).toISOString() : null;
        display(await request<Entry>(`/api/conversations/${current.conversationId}/case`, token, 'PATCH', {state, outcome: outcome || null, followUpAt, version: current.version}));
        operation.setNotice('Case updated.');
      })}>Save follow-up</button>
      <button className="secondary" onClick={() => void operation.run(async () => setEvents(await request<Event[]>(`/api/conversations/${entry.conversationId}/case/history?limit=100`, token)))}>View case history</button>
    </article>}
    </fieldset><Feedback {...operation}/><ol>{events.map(event => <li key={event.id}>{new Date(event.createdAt).toLocaleString('en-US')} · {event.state} · {event.outcome ?? 'No outcome'} · revision {event.version}</li>)}</ol>
    {entry && events.length === 100 && <button disabled={operation.busy} onClick={() => void operation.run(async () => setEvents(await request<Event[]>(`/api/conversations/${entry.conversationId}/case/history?limit=100&after=${events[events.length - 1].id}`, token)))}>Next history page</button>}
    </section><section className="card"><h2>Case queue</h2><fieldset disabled={operation.busy}><label><input type="checkbox" checked={dueOnly} onChange={e => {setDueOnly(e.target.checked); setQueue([]);}}/> Only internal reviews due by date</label><button className="secondary" onClick={() => void operation.run(() => list())}>Load cases</button>
      <ul>{queue.map(item => <li key={item.id}><button className="secondary" onClick={() => void operation.run(async () => {setId(item.conversationId); await load(item.conversationId);})}>{item.id} · {states[item.state as keyof typeof states]}{item.followUpAt ? ` · ${new Date(item.followUpAt).toLocaleString('en-US')}` : ''}</button></li>)}</ul>
      {queue.length === 50 && <button onClick={() => void operation.run(() => list(queue[queue.length - 1].conversationId))}>Next cases</button>}
    </fieldset></section></div>;
}
