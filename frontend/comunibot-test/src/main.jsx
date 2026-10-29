import React, { useEffect, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import './styles.css';

async function request(path, options = {}) {
  let response;
  try {
    response = await fetch(path, { ...options, signal: AbortSignal.timeout(20000) });
  } catch {
    throw new Error('No se pudo conectar o la solicitud tardó demasiado. Revisa que la API esté encendida. Si estabas enviando, consulta el historial antes de repetir el mensaje.');
  }
  if (!response.ok) {
    if (response.status === 404) throw new Error('No se encontró la conversación. Revisa el ID y que la API esté en Development.');
    if (response.status === 400) throw new Error('Revisa el mensaje: debe tener entre 1 y 4000 caracteres.');
    throw new Error('No se pudo completar la operación. Revisa la API, la conexión a PostgreSQL y las migraciones. Consulta el historial antes de reenviar.');
  }
  return response.json();
}

function App() {
  const [messages, setMessages] = useState([]);
  const [conversationId, setConversationId] = useState('');
  const [lookupId, setLookupId] = useState('');
  const [draft, setDraft] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [health, setHealth] = useState('Comprobando API…');
  const end = useRef(null);
  const input = useRef(null);
  const pending = useRef(false);

  useEffect(() => {
    let active = true;
    request('/api/health').then(() => active && setHealth('API disponible'))
      .catch(() => active && setHealth('API sin conexión'));
    return () => { active = false; };
  }, []);
  useEffect(() => { end.current?.scrollIntoView({ behavior: 'smooth', block: 'nearest' }); }, [messages, busy]);

  async function send(event) {
    event.preventDefault();
    if (pending.current || !draft.trim()) return;
    pending.current = true;
    setBusy(true); setError('');
    const message = draft.trim();
    try {
      const result = await request('/chat', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ message, ...(conversationId ? { conversationId } : {}) }),
      });
      setConversationId(result.conversationId); setLookupId(result.conversationId);
      setMessages(previous => [...previous, { role: 'citizen', content: message }, { role: 'assistant', content: result.response }]);
      setDraft(''); setHealth('API disponible');
    } catch (failure) { setError(failure.message); }
    finally { pending.current = false; setBusy(false); input.current?.focus(); }
  }

  async function load(event) {
    event.preventDefault();
    if (pending.current) return;
    const id = lookupId.trim();
    if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id) || /^0{8}-0{4}-0{4}-0{4}-0{12}$/.test(id)) {
      setError('Introduce un ID de conversación válido.'); return;
    }
    pending.current = true; setBusy(true); setError('');
    try {
      const result = await request(`/api/conversations/${id}`);
      setMessages(result.messages); setConversationId(result.id); setLookupId(result.id); setDraft('');
    } catch (failure) { setError(failure.message); }
    finally { pending.current = false; setBusy(false); }
  }

  function reset() {
    setConversationId(''); setLookupId(''); setMessages([]); setDraft(''); setError(''); input.current?.focus();
  }

  return <div className="app">
    <header className="topbar"><a className="brand" href="/" aria-label="Comunibot, inicio"><span className="logo">c.</span>comunibot<span className="tag">LAB</span></a><span className="status" role="status"><i className={health === 'API disponible' ? 'online' : ''} />{health}</span></header>
    <main>
      <aside>
        <p className="eyebrow">PILOTO · QUEENS, NYC</p>
        <h1>Probemos una<br />conversación.</h1>
        <p className="intro">Un espacio para probar cómo Comunibot responde a reportes de basura y reciclaje.</p>
        <div className="note"><strong>Antes de empezar</strong><p>Usa datos ficticios. Este prototipo responde con textos predefinidos y no envía reportes a NYC 311.</p></div>
        <form onSubmit={load} className="history">
          <label htmlFor="conversation">Retomar una conversación</label>
          <p>Pega el ID de una prueba anterior para cargar su historial.</p>
          <input id="conversation" value={lookupId} onChange={e => setLookupId(e.target.value)} placeholder="ID de conversación" disabled={busy} autoComplete="off" />
          <button className="secondary" disabled={busy || !lookupId.trim()}>Cargar historial</button>
        </form>
        <p className="footnote">La disponibilidad de la API no confirma la conexión a la base de datos.</p>
      </aside>
      <section className="chat" aria-label="Chat de prueba">
        <div className="chat-header"><div><strong>Asistente comunitario</strong><span>Basura y reciclaje · Queens</span></div><button className="secondary" onClick={reset} disabled={busy}>Nueva conversación</button></div>
        <div className="messages" role="log" aria-label="Mensajes" aria-live="polite" aria-busy={busy}>
          {!messages.length && <div className="welcome"><span className="welcome-icon" aria-hidden="true">↗</span><h2>¿Qué pasó en tu barrio?</h2><p>Escribe un mensaje informal o elige un ejemplo para comenzar.</p><div className="examples">{['No recogieron la basura en Queens', 'No pasaron por el reciclaje en Astoria', 'Hay un bache en mi calle'].map(example => <button key={example} disabled={busy} onClick={() => { setDraft(example); input.current?.focus(); }}>{example}<span aria-hidden="true">↗</span></button>)}</div></div>}
          {messages.map((message, index) => <article key={message.sequence ?? `local-${index}`} className={`message ${message.role === 'citizen' ? 'citizen' : 'assistant'}`}><span>{message.role === 'citizen' ? 'Tú' : 'Comunibot'}</span><p>{message.content}</p></article>)}
          {busy && <p className="working">Procesando…</p>}<div ref={end} />
        </div>
        {error && <div className="error" role="alert">{error}</div>}
        <form className="composer" onSubmit={send}>
          <label htmlFor="message">Tu mensaje</label>
          <textarea ref={input} id="message" placeholder="Por ejemplo: no recogieron la basura ayer…" value={draft} maxLength={4000} rows={3} readOnly={busy} onChange={e => setDraft(e.target.value)} />
          <div className="composer-bottom"><span>{draft.length}/4000 caracteres</span><button className="primary" disabled={busy || !draft.trim()}>{busy ? 'Procesando…' : 'Enviar mensaje'} <span aria-hidden="true">↑</span></button></div>
        </form>
        <div className="conversation-id">{conversationId ? <>ID: <code>{conversationId}</code></> : 'La conversación se guardará al enviar el primer mensaje.'}</div>
      </section>
    </main>
    <footer>Comunibot · Entorno de pruebas local<span>Una comunidad mejor conectada.</span></footer>
  </div>;
}

createRoot(document.getElementById('root')).render(<App />);
