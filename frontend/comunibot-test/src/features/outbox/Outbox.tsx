import { useState } from 'react';
import { request, requireId, type OutboxEntry } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

const states: Record<string, string> = {
  pending_review: 'Pendiente de revisión', approved: 'Aprobado · sin enviar', cancelled: 'Cancelado',
  dispatching: 'Despacho iniciado · resultado pendiente', accepted: 'Aceptado por Meta · entrega sin confirmar',
  rejected: 'Rechazado', unknown: 'Resultado incierto · no reenviar'
};
export function Outbox({ token }: { token: string }) {
  const [inboxId, setInboxId] = useState(''); const [id, setId] = useState(''); const [entry, setEntry] = useState<OutboxEntry | null>(null);
  const operation = useOperation();
  async function review(action: 'approve' | 'cancel') {
    if (!entry) return;
    const result = await request<OutboxEntry>(`/api/whatsapp/outbox/${entry.id}/${action}`, token, 'POST');
    setEntry(result); operation.setNotice(action === 'approve' ? 'Acuse aprobado para futuro envío. No se ha enviado a WhatsApp.' : 'Acuse cancelado definitivamente.');
  }
  return <div className="two-columns"><section className="card"><h2>Buscar o preparar un acuse</h2><p className="muted">La revisión está disponible para mensajes de entrada ya procesados.</p><form onSubmit={e => {e.preventDefault(); void operation.run(async () => {setEntry(null); const result=await request<OutboxEntry>('/api/whatsapp/outbox/', token, 'POST', { inboxId: requireId(inboxId) });setEntry(result);setId(result.id);});}}><label htmlFor="inbox-id">ID de entrada procesada (inbox)</label><input id="inbox-id" required disabled={operation.busy} value={inboxId} onChange={e => setInboxId(e.target.value)}/><button className="primary" disabled={operation.busy}>Preparar acuse</button></form><form className="separated" onSubmit={e => {e.preventDefault();void operation.run(async () => {setEntry(null);setEntry(await request<OutboxEntry>(`/api/whatsapp/outbox/${requireId(id)}`, token));});}}><label htmlFor="outbox-id">ID de acuse existente (outbox)</label><input id="outbox-id" required disabled={operation.busy} value={id} onChange={e => setId(e.target.value)}/><button className="secondary" disabled={operation.busy}>Consultar acuse</button></form><Feedback {...operation}/></section><section className="card"><h2>Revisión de respuesta</h2>{entry ? <><span className="badge">{states[entry.state] ?? entry.state}</span><blockquote>{entry.body}</blockquote><dl><dt>Acuse</dt><dd>{entry.id}</dd><dt>Conversación</dt><dd>{entry.conversationId}</dd><dt>Entrada</dt><dd>{entry.inboxId}</dd></dl><div className="row actions"><button className="primary" disabled={operation.busy || entry.state !== 'pending_review'} onClick={() => void operation.run(() => review('approve'))}>Aprobar acuse</button><button className="danger" disabled={operation.busy || !['pending_review', 'approved'].includes(entry.state)} onClick={() => {if(window.confirm('La cancelación es definitiva. ¿Cancelar este acuse?')) void operation.run(() => review('cancel'));}}>Cancelar acuse</button></div></> : <div className="empty"><div className="empty-icon">✓</div><h3>Cada respuesta merece revisión</h3><p className="muted">Consulta o prepara un acuse para ver su contenido y estado.</p></div>}<div className="info"><strong>Aprobar no significa enviar</strong><p>El envío requiere una operación administrativa separada y no se activa desde este panel. Esta revisión tampoco sustituye el consentimiento del ciudadano para solicitudes formales.</p></div></section></div>;
}
