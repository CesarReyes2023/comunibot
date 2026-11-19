import { useState } from 'react';
import { request, requireId, type Operator } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

export function Operators({ token }: { token: string }) {
  const [subject, setSubject] = useState(''); const [issuer, setIssuer] = useState('comunibot-local');
  const [result, setResult] = useState<Operator | null>(null);
  const operation = useOperation();
  return <div className="two-columns"><section className="card"><h2>Directorio de operadores</h2><p className="muted">Consulta una identidad o cambia su habilitación local.</p><form onSubmit={e => { e.preventDefault(); void operation.run(async () => { setResult(null); setResult(await request<Operator>('/api/operators/lookup', token, 'POST', { subject, issuer })); }); }}><fieldset disabled={operation.busy}><label htmlFor="subject">Identificador del operador (subject)</label><input id="subject" required maxLength={256} value={subject} onChange={e => {setSubject(e.target.value); setResult(null);}}/><label htmlFor="issuer">Emisor (issuer)</label><input id="issuer" required maxLength={256} value={issuer} onChange={e => {setIssuer(e.target.value); setResult(null);}}/><button className="secondary" type="submit">Consultar operador</button><div className="row actions">{[true, false].map(enabled => <button key={String(enabled)} type="button" className={enabled ? 'primary' : 'danger'} disabled={!subject.trim() || !issuer.trim()} onClick={() => {
    if (!enabled && !window.confirm('¿Deshabilitar este operador? Sus asignaciones se conservarán.')) return;
    void operation.run(async () => {setResult(null); setResult(await request<Operator>('/api/operators/registration', token, 'PUT', { subject, issuer, enabled })); operation.setNotice(enabled ? 'Operador registrado y habilitado.' : 'Operador deshabilitado.');});
  }}>{enabled ? 'Registrar / habilitar' : 'Deshabilitar'}</button>)}</div></fieldset></form><Feedback {...operation}/>{result && <div className="result"><span className={`badge ${result.enabled ? '' : 'off'}`}>{result.enabled ? 'Habilitado' : 'Deshabilitado'}</span><h3>{result.subject}</h3><p>{result.issuer}</p></div>}</section><aside className="card"><h2>Permisos claros</h2><div className="info"><strong>Habilitación y asignación</strong><p>Un operador habilitado solo puede trabajar en conversaciones asignadas a su identidad.</p></div><p>Este registro no crea cuentas ni contraseñas y no concede roles. El rol Administrator se gestiona en el emisor del token.</p><p className="muted">Las identidades se conservan exactamente como las proporciona el emisor. No se cambian mayúsculas ni espacios.</p></aside></div>;
}

export function Assignments({ token }: { token: string }) {
  const [id, setId] = useState(''); const [subject, setSubject] = useState(''); const [issuer, setIssuer] = useState('comunibot-local');
  const operation = useOperation();
  async function change(remove: boolean) {
    await request<void>(`/api/conversations/${requireId(id)}/assignment`, token, 'PUT', { subject: remove ? null : subject, issuer: remove ? null : issuer });
    operation.setNotice(remove ? 'Asignación retirada.' : 'Conversación asignada al operador.');
  }
  return <section className="card narrow"><h2>Asignar una conversación</h2><p className="muted">Las conversaciones de WhatsApp quedan sin asignar hasta que un administrador seleccione un operador habilitado.</p><form onSubmit={e => {e.preventDefault(); void operation.run(() => change(false));}}><fieldset disabled={operation.busy}><label htmlFor="assign-id">ID de conversación</label><input id="assign-id" required value={id} onChange={e => setId(e.target.value)}/><label htmlFor="assign-subject">Identificador del operador</label><input id="assign-subject" required maxLength={256} value={subject} onChange={e => setSubject(e.target.value)}/><label htmlFor="assign-issuer">Emisor</label><input id="assign-issuer" required maxLength={256} value={issuer} onChange={e => setIssuer(e.target.value)}/><div className="row actions"><button className="primary" disabled={!subject.trim() || !issuer.trim()}>Guardar asignación</button><button className="danger" type="button" disabled={!id.trim()} onClick={() => {if(window.confirm('¿Retirar la asignación de esta conversación?')) void operation.run(() => change(true));}}>Retirar asignación</button></div></fieldset></form><Feedback {...operation}/></section>;
}
