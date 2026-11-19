import { useState } from 'react';
import { request, requireId, type Operator } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

export function Operators({ token }: { token: string }) {
  const [subject, setSubject] = useState(''); const [issuer, setIssuer] = useState('comunibot-local');
  const [result, setResult] = useState<Operator | null>(null);
  const operation = useOperation();
  return <div className="two-columns"><section className="card"><h2>Operator directory</h2><p className="muted">Look up an identity or change its local access status.</p><form onSubmit={e => { e.preventDefault(); void operation.run(async () => { setResult(null); setResult(await request<Operator>('/api/operators/lookup', token, 'POST', { subject, issuer })); }); }}><fieldset disabled={operation.busy}><label htmlFor="subject">Operator identifier (subject)</label><input id="subject" required maxLength={256} value={subject} onChange={e => {setSubject(e.target.value); setResult(null);}}/><label htmlFor="issuer">Issuer (issuer)</label><input id="issuer" required maxLength={256} value={issuer} onChange={e => {setIssuer(e.target.value); setResult(null);}}/><button className="secondary" type="submit">Look up operator</button><div className="row actions">{[true, false].map(enabled => <button key={String(enabled)} type="button" className={enabled ? 'primary' : 'danger'} disabled={!subject.trim() || !issuer.trim()} onClick={() => {
    if (!enabled && !window.confirm('Disable this operator? Their assignments will be kept.')) return;
    void operation.run(async () => {setResult(null); setResult(await request<Operator>('/api/operators/registration', token, 'PUT', { subject, issuer, enabled })); operation.setNotice(enabled ? 'Operator registered and enabled.' : 'Operator disabled.');});
  }}>{enabled ? 'Register / enable' : 'Disable'}</button>)}</div></fieldset></form><Feedback {...operation}/>{result && <div className="result"><span className={`badge ${result.enabled ? '' : 'off'}`}>{result.enabled ? 'Enabled' : 'Disabled'}</span><h3>{result.subject}</h3><p>{result.issuer}</p></div>}</section><aside className="card"><h2>Clear permissions</h2><div className="info"><strong>Access and assignment</strong><p>An enabled operator can only work on conversations assigned to their identity.</p></div><p>This registry does not create accounts or passwords and does not grant roles. The token issuer manages the Administrator role.</p><p className="muted">Identities are kept exactly as provided by the issuer. Letter case and spaces are preserved.</p></aside></div>;
}

export function Assignments({ token }: { token: string }) {
  const [id, setId] = useState(''); const [subject, setSubject] = useState(''); const [issuer, setIssuer] = useState('comunibot-local');
  const operation = useOperation();
  async function change(remove: boolean) {
    await request<void>(`/api/conversations/${requireId(id)}/assignment`, token, 'PUT', { subject: remove ? null : subject, issuer: remove ? null : issuer });
    operation.setNotice(remove ? 'Assignment removed.' : 'Conversation assigned to the operator.');
  }
  return <section className="card narrow"><h2>Assign a conversation</h2><p className="muted">WhatsApp conversations remain unassigned until an administrator selects an enabled operator.</p><form onSubmit={e => {e.preventDefault(); void operation.run(() => change(false));}}><fieldset disabled={operation.busy}><label htmlFor="assign-id">Conversation ID</label><input id="assign-id" required value={id} onChange={e => setId(e.target.value)}/><label htmlFor="assign-subject">Operator identifier</label><input id="assign-subject" required maxLength={256} value={subject} onChange={e => setSubject(e.target.value)}/><label htmlFor="assign-issuer">Issuer</label><input id="assign-issuer" required maxLength={256} value={issuer} onChange={e => setIssuer(e.target.value)}/><div className="row actions"><button className="primary" disabled={!subject.trim() || !issuer.trim()}>Save assignment</button><button className="danger" type="button" disabled={!id.trim()} onClick={() => {if(window.confirm('Remove the assignment for this conversation?')) void operation.run(() => change(true));}}>Remove assignment</button></div></fieldset></form><Feedback {...operation}/></section>;
}
