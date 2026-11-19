import { useState } from 'react';
import { request, requireId, type OutboxEntry } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

const states: Record<string, string> = {
  pending_review: 'Pending review', approved: 'Approved · not sent', cancelled: 'Cancelled',
  dispatching: 'Dispatch started · outcome pending', accepted: 'Accepted by Meta · delivery unconfirmed',
  rejected: 'Rejected', unknown: 'Uncertain outcome · do not resend'
};
export function Outbox({ token }: { token: string }) {
  const [inboxId, setInboxId] = useState(''); const [id, setId] = useState(''); const [entry, setEntry] = useState<OutboxEntry | null>(null);
  const operation = useOperation();
  async function review(action: 'approve' | 'cancel') {
    if (!entry) return;
    const result = await request<OutboxEntry>(`/api/whatsapp/outbox/${entry.id}/${action}`, token, 'POST');
    setEntry(result); operation.setNotice(action === 'approve' ? 'Acknowledgement approved for future sending. It has not been sent to WhatsApp.' : 'Acknowledgement permanently cancelled.');
  }
  return <div className="two-columns"><section className="card"><h2>Find or prepare an acknowledgement</h2><p className="muted">Review is available for incoming messages that have been processed.</p><form onSubmit={e => {e.preventDefault(); void operation.run(async () => {setEntry(null); const result=await request<OutboxEntry>('/api/whatsapp/outbox/', token, 'POST', { inboxId: requireId(inboxId) });setEntry(result);setId(result.id);});}}><label htmlFor="inbox-id">Processed inbox entry ID</label><input id="inbox-id" required disabled={operation.busy} value={inboxId} onChange={e => setInboxId(e.target.value)}/><button className="primary" disabled={operation.busy}>Prepare acknowledgement</button></form><form className="separated" onSubmit={e => {e.preventDefault();void operation.run(async () => {setEntry(null);setEntry(await request<OutboxEntry>(`/api/whatsapp/outbox/${requireId(id)}`, token));});}}><label htmlFor="outbox-id">Existing acknowledgement ID (outbox)</label><input id="outbox-id" required disabled={operation.busy} value={id} onChange={e => setId(e.target.value)}/><button className="secondary" disabled={operation.busy}>View acknowledgement</button></form><Feedback {...operation}/></section><section className="card"><h2>Response review</h2>{entry ? <><span className="badge">{states[entry.state] ?? entry.state}</span><blockquote>{entry.body}</blockquote><dl><dt>Acknowledgement</dt><dd>{entry.id}</dd><dt>Conversation</dt><dd>{entry.conversationId}</dd><dt>Inbox entry</dt><dd>{entry.inboxId}</dd></dl><div className="row actions"><button className="primary" disabled={operation.busy || entry.state !== 'pending_review'} onClick={() => void operation.run(() => review('approve'))}>Approve acknowledgement</button><button className="danger" disabled={operation.busy || !['pending_review', 'approved'].includes(entry.state)} onClick={() => {if(window.confirm('Cancellation is permanent. Cancel this acknowledgement?')) void operation.run(() => review('cancel'));}}>Cancel acknowledgement</button></div></> : <div className="empty"><div className="empty-icon">✓</div><h3>Every response deserves review</h3><p className="muted">Find or prepare an acknowledgement to view its content and status.</p></div>}<div className="info"><strong>Approval does not mean sending</strong><p>Sending requires a separate administrative operation and is not enabled from this panel. This review does not replace citizen consent for formal requests.</p></div></section></div>;
}
