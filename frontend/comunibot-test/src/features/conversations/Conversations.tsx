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
  return <div className="conversation-grid"><aside className="card"><h2>Your support workspace</h2><p className="muted">Create a test or open a saved conversation.</p><button className="primary full" disabled={operation.busy} onClick={() => { setConversation(null); setLookup(''); setDraft(''); }}>＋ New conversation</button><form className="separated" onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    await open(lookup);
  }); }}><label htmlFor="history-id">Conversation ID</label><input id="history-id" value={lookup} onChange={e => setLookup(e.target.value)} placeholder="xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx" required disabled={operation.busy}/><button className="secondary full" disabled={operation.busy}>Load history</button></form><section aria-label="Saved conversations" className="separated"><h3>Saved conversations</h3>
      <button className="secondary full" disabled={operation.busy} onClick={() => void operation.run(() => list())}>Refresh conversations</button>
      {listed && entries.length === 0 && <p>No conversations available on this page.</p>}
      <ul className="conversation-list">{entries.map(entry => <li key={entry.id}>
        <button className="secondary full" disabled={operation.busy} aria-label={'Open conversation ' + entry.id} onClick={() => void operation.run(() => open(entry.id))}>
          {entry.id.slice(0,8)} · {entry.messageCount} messages<br/><small>{new Date(entry.lastMessageAt ?? entry.createdAt).toLocaleString('en-US')}</small>
        </button></li>)}</ul>
      {entries.length === 20 && <button disabled={operation.busy} onClick={() => void operation.run(() => list(entries[entries.length - 1].id))}>Next conversations</button>}
    </section><div className="info"><strong>Before you start</strong><p>Enter topics to browse 50 questions about housing, health, jobs and other Queens services. Enter garbage or recycling to prepare a collection report. Queries do not submit requests.</p></div></aside><section className="card chat"><div className="chat-heading"><div><span className="avatar">c.</span><strong>Community assistant</strong></div><span className="pill">LOCAL TEST</span></div><div className="messages" role="log" aria-label="Messages" aria-live="polite">{!conversation?.messages.length && <div className="empty"><div className="empty-icon">↗</div><h2>What happened in the neighborhood?</h2><p className="muted">Start with an example message.</p>{[{label: 'Browse topics', value: 'topics'}, {label: 'Find a job', value: 'I need a job'}, {label: 'No heating at home', value: 'I have no heating'}, {label: 'Missed garbage collection in Queens', value: 'My garbage was not collected in Queens'}, {label: 'Missed recycling collection in Astoria', value: 'My recycling was not collected in Astoria'}].map(({label, value}) => <button className="example" key={value} disabled={operation.busy} onClick={() => setDraft(value)}>{label} <span>↗</span></button>)}</div>}{conversation?.messages.map(message => <article className={`message ${message.role === 'citizen' ? 'citizen' : ''}`} key={message.sequence}><small>{message.role === 'citizen' ? 'Citizen · test' : 'Comunibot'}</small><p>{message.content}</p><time>{new Date(message.createdAt).toLocaleString('en-US')}</time></article>)}<div ref={end}/></div><Feedback {...operation}/><form className="composer" onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    const text = draft.trim(); if (!text) throw new Error('Enter a message.');
    const result = await request<ChatResult>('/chat', token, 'POST', { message: text, ...(conversation ? { conversationId: conversation.id } : {}) });
    // Record the confirmed write before attempting a separate history read.
    setLookup(result.conversationId); setDraft('');
    setConversation(previous => ({ id: result.conversationId, messages: [...(previous?.messages ?? []), { sequence: -Date.now(), role: 'citizen', content: text, createdAt: new Date().toISOString() }, { sequence: -Date.now() - 1, role: 'assistant', content: result.response, createdAt: new Date().toISOString() }] }));
    operation.setNotice('Message saved. You can reload its history.');
  }); }}><label htmlFor="message">Test message</label><textarea id="message" value={draft} onChange={e => setDraft(e.target.value)} maxLength={4000} required disabled={operation.busy} placeholder="Describe what happened…" rows={3}/><div className="row between"><small className="muted">{draft.length}/4000 characters</small><button className="primary" disabled={operation.busy || !draft.trim()}>Send message ↑</button></div></form><div className="id-line">{conversation ? `ID: ${conversation.id}` : 'History will be saved when you send your first message.'}</div></section></div>;
}
