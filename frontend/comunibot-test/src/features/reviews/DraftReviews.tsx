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
    operation.setNotice('Decisión local registrada. No se ha enviado ninguna solicitud.');
  }
  return <section className="card"><h2>Revisión local del borrador</h2><p>Prueba del operador. No acredita consentimiento de un ciudadano real ni habilita envíos.</p><fieldset disabled={operation.busy}>
    <label htmlFor="review-id">Conversación para revisar</label><input id="review-id" value={id} onChange={e => {setId(e.target.value); setReview(null); setConfirmed(false);}}/>
    <button className="secondary" onClick={() => void operation.run(async () => {setReview(null); setConfirmed(false); setReview(await request<Review>(`/api/conversations/${requireId(id)}/draft-review`, token));})}>Cargar borrador para revisión</button>
    {review && <article><p>Estado: {review.state} · {review.approvalEffective ? 'Aprobación local vigente' : 'Sin aprobación local vigente'}</p><p>{review.isCurrent ? 'Último borrador.' : 'Borrador anterior: no se puede aprobar.'} {review.evidenceAvailable ? 'Fuente vigente.' : 'Fuente no disponible para uso actual.'}</p><div className="message"><p>{review.content}</p></div>
      <label><input type="checkbox" checked={confirmed} onChange={e => setConfirmed(e.target.checked)}/> Revisé el texto completo; confirmo que es una prueba local sin envío.</label>
      <div className="row actions"><button className="primary" disabled={!confirmed || review.state !== 'pending' || !review.isCurrent || !review.evidenceAvailable} onClick={() => void operation.run(() => decide('approved'))}>Aprobar prueba local</button><button className="danger" disabled={!confirmed || review.state !== 'pending'} onClick={() => void operation.run(() => decide('rejected'))}>Rechazar borrador</button><button className="secondary" disabled={!confirmed || review.state !== 'approved'} onClick={() => void operation.run(() => decide('revoked'))}>Revocar aprobación local</button></div>
    </article>}
  </fieldset><Feedback {...operation}/></section>;
}
