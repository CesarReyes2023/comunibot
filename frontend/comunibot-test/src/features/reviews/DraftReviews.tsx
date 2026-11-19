import { useState } from 'react';
import { request, requireId } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

interface Review {messageSequence: number; content: string; contentHash: string; state: string; version: number; isCurrent: boolean; evidenceAvailable: boolean; approvalEffective: boolean; canSend: boolean; approvalScope: string}
export function DraftReviews({token}: {token: string}) {
  const operation = useOperation(); const [id, setId] = useState('');
  const [review, setReview] = useState<Review | null>(null); const [confirmed, setConfirmed] = useState(false);
  async function decide(decision: string) {
    if (!review || !confirmed) return;
    const current = review; setReview(null); setConfirmed(false);
    setReview(await request<Review>(`/api/conversations/${requireId(id)}/draft-review`, token, 'POST', {
      messageSequence: current.messageSequence, contentHash: current.contentHash, version: current.version, decision, confirmedLocalTest: true
    }));
    operation.setNotice('Local decision recorded. No request has been sent.');
  }
  return <section className="card"><h2>Local draft review</h2><p>Operator test. This does not establish real citizen consent or enable sending.</p><fieldset disabled={operation.busy}>
    <label htmlFor="review-id">Conversation to review</label><input id="review-id" value={id} onChange={e => {setId(e.target.value); setReview(null); setConfirmed(false);}}/>
    <button className="secondary" onClick={() => void operation.run(async () => {setReview(null); setConfirmed(false); setReview(await request<Review>(`/api/conversations/${requireId(id)}/draft-review`, token));})}>Load draft for review</button>
    {review && <article><p>Status: {review.state} · {review.approvalEffective ? 'Local approval valid' : 'No valid local approval'}</p><p>{review.isCurrent ? 'Latest draft.' : 'Older draft: cannot be approved.'} {review.evidenceAvailable ? 'Source valid.' : 'Source unavailable for current use.'}</p><div className="message"><p>{review.content}</p></div>
      <label><input type="checkbox" checked={confirmed} onChange={e => setConfirmed(e.target.checked)}/> I reviewed the full text and confirm this is a local test without sending.</label>
      <div className="row actions"><button className="primary" disabled={!confirmed || review.state !== 'pending' || !review.isCurrent || !review.evidenceAvailable} onClick={() => void operation.run(() => decide('approved'))}>Approve local test</button><button className="danger" disabled={!confirmed || review.state !== 'pending'} onClick={() => void operation.run(() => decide('rejected'))}>Reject draft</button><button className="secondary" disabled={!confirmed || review.state !== 'approved'} onClick={() => void operation.run(() => decide('revoked'))}>Revoke local approval</button></div>
    </article>}
  </fieldset><Feedback {...operation}/></section>;
}
