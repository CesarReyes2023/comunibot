import { useEffect, useRef, useState } from 'react';
import { request, requireId, type Conversation, type ConversationSummary, type ChatResult } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

export function Conversations({ token }: { token: string }) {
  const [conversation, setConversation] = useState<Conversation | null>(null);
  const [lookup, setLookup] = useState('');
  const [draft, setDraft] = useState('');
  const [entries, setEntries] = useState<ConversationSummary[]>([]);
  const [listed, setListed] = useState(false);
  async function list(after = '') {
    setEntries([]); setListed(false);
    const items = await request<ConversationSummary[]>('/api/conversations?limit=20' + (after ? '&after=' + after : ''), token);
    setEntries(items); setListed(true);
  }
  async function open(id: string) {
    setConversation(null); setDraft(''); setLookup(id);
    try { setConversation(await request<Conversation>('/api/conversations/' + requireId(id), token)); }
    catch (error) { setEntries(items => items.filter(item => item.id !== id)); throw error; }
  }
  const end = useRef<HTMLDivElement>(null);
  const operation = useOperation();
  useEffect(() => { end.current?.scrollIntoView({ block: 'nearest' }); }, [conversation]);
  return <div className="conversation-grid"><aside className="card"><h2>Tu espacio de atención</h2><p className="muted">Crea una prueba o abre una conversación guardada.</p><button className="primary full" disabled={operation.busy} onClick={() => { setConversation(null); setLookup(''); setDraft(''); }}>＋ Nueva conversación</button><form className="separated" onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    await open(lookup);
  }); }}><label htmlFor="history-id">ID de conversación</label><input id="history-id" value={lookup} onChange={e => setLookup(e.target.value)} placeholder="xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx" required disabled={operation.busy}/><button className="secondary full" disabled={operation.busy}>Cargar historial</button></form><section aria-label="Conversaciones guardadas" className="separated"><h3>Conversaciones guardadas</h3>
      <button className="secondary full" disabled={operation.busy} onClick={() => void operation.run(() => list())}>Actualizar conversaciones</button>
      {listed && entries.length === 0 && <p>No hay conversaciones disponibles en esta página.</p>}
      <ul className="conversation-list">{entries.map(entry => <li key={entry.id}>
        <button className="secondary full" disabled={operation.busy} aria-label={'Abrir conversación ' + entry.id} onClick={() => void operation.run(() => open(entry.id))}>
          {entry.id.slice(0,8)} · {entry.messageCount} mensajes<br/><small>{new Date(entry.lastMessageAt ?? entry.createdAt).toLocaleString('es')}</small>
        </button></li>)}</ul>
      {entries.length === 20 && <button disabled={operation.busy} onClick={() => void operation.run(() => list(entries[entries.length - 1].id))}>Siguientes conversaciones</button>}
    </section><div className="info"><strong>Antes de comenzar</strong><p>Escribe temas para consultar 50 preguntas sobre vivienda, salud, empleo y otros servicios de Queens. Para preparar un reporte de recolección, escribe basura o reciclaje. Las consultas no envían solicitudes.</p></div></aside><section className="card chat"><div className="chat-heading"><div><span className="avatar">c.</span><strong>Asistente comunitario</strong></div><span className="pill">PRUEBA LOCAL</span></div><div className="messages" role="log" aria-label="Mensajes" aria-live="polite">{!conversation?.messages.length && <div className="empty"><div className="empty-icon">↗</div><h2>¿Qué pasó en el barrio?</h2><p className="muted">Empieza con un mensaje de ejemplo.</p>{['temas', 'Busco trabajo', 'No tengo calefacción', 'No recogieron la basura en Queens', 'No pasaron por el reciclaje en Astoria'].map(value => <button className="example" key={value} disabled={operation.busy} onClick={() => setDraft(value)}>{value} <span>↗</span></button>)}</div>}{conversation?.messages.map(message => <article className={`message ${message.role === 'citizen' ? 'citizen' : ''}`} key={message.sequence}><small>{message.role === 'citizen' ? 'Ciudadano · prueba' : 'Comunibot'}</small><p>{message.content}</p><time>{new Date(message.createdAt).toLocaleString('es')}</time></article>)}<div ref={end}/></div><Feedback {...operation}/><form className="composer" onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    const text = draft.trim(); if (!text) throw new Error('Escribe un mensaje.');
    const result = await request<ChatResult>('/chat', token, 'POST', { message: text, ...(conversation ? { conversationId: conversation.id } : {}) });
    // Record the confirmed write before attempting a separate history read.
    setLookup(result.conversationId); setDraft('');
    setConversation(previous => ({ id: result.conversationId, messages: [...(previous?.messages ?? []), { sequence: -Date.now(), role: 'citizen', content: text, createdAt: new Date().toISOString() }, { sequence: -Date.now() - 1, role: 'assistant', content: result.response, createdAt: new Date().toISOString() }] }));
    operation.setNotice('Mensaje guardado. Puedes volver a cargar su historial.');
  }); }}><label htmlFor="message">Mensaje de prueba</label><textarea id="message" value={draft} onChange={e => setDraft(e.target.value)} maxLength={4000} required disabled={operation.busy} placeholder="Escribe lo que ocurrió…" rows={3}/><div className="row between"><small className="muted">{draft.length}/4000 caracteres</small><button className="primary" disabled={operation.busy || !draft.trim()}>Enviar mensaje ↑</button></div></form><div className="id-line">{conversation ? `ID: ${conversation.id}` : 'El historial se guardará al enviar tu primer mensaje.'}</div></section></div>;
}
