import { useState } from 'react';
import { ApiError, request } from '../../api/client';
import { Feedback, useOperation } from '../../components/Operation';

export interface Session { token: string; subject: string; admin: boolean; expires: number }

// Claims are display hints only. The API validates signature, issuer, audience and roles.
function sessionFromToken(token: string): Session {
  try {
    const segment = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const bytes = Uint8Array.from(atob(segment), c => c.charCodeAt(0));
    const claims = JSON.parse(new TextDecoder().decode(bytes));
    const roles = Array.isArray(claims.role) ? claims.role : [claims.role];
    if (typeof claims.sub !== 'string' || !claims.sub.trim() || typeof claims.exp !== 'number' || claims.exp * 1000 <= Date.now()) throw new Error();
    if (!roles.includes('Administrator') && !roles.includes('Operator')) throw new Error();
    return { token, subject: claims.sub, admin: roles.includes('Administrator'), expires: claims.exp * 1000 };
  } catch { throw new Error('Use a valid token with the Operator or Administrator role.'); }
}

export function Login({ onLogin }: { onLogin: (session: Session) => void }) {
  const [token, setToken] = useState('');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const operation = useOperation();
  return <div className="login-layout"><section className="login-intro"><span className="brand"><b className="logo">c.</b>Comunibot</span><p className="eyebrow">CIVIC ENGAGEMENT · COMMUNITIES</p><h1>Closer to<br />your community.</h1><p>A place to handle conversations, coordinate operators and review every response.</p><div className="login-note">Active pilot: garbage and recycling collection in Queens.<br />{import.meta.env.DEV ? 'Local environment · Use synthetic data.' : 'Access for authorized team members only.'}</div></section><main className="login-panel"><div className="card"><span className="pill">{import.meta.env.DEV ? 'TEST ACCESS' : 'TEAM ACCESS'}</span><h2>Welcome to the team</h2><p className="muted">Sign in as an administrator or operator.</p><form onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    try {
      const result = await request<{token: string}>('/api/auth/local/login', '', 'POST', {username, password});
      const session = sessionFromToken(result.token);
      setUsername(''); setToken(''); onLogin(session);
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) throw new Error('Incorrect username or password, or account temporarily locked.');
      throw error;
    } finally { setPassword(''); }
  }); }}><label htmlFor="username">Username</label><input id="username" value={username} onChange={e => setUsername(e.target.value)} autoComplete="username" maxLength={64} required disabled={operation.busy}/><label htmlFor="password">Password</label><input id="password" type="password" value={password} onChange={e => setPassword(e.target.value)} autoComplete="current-password" maxLength={128} required disabled={operation.busy}/><button className="primary full" disabled={operation.busy || !username.trim() || !password}>Sign in</button></form><Feedback {...operation}/>{import.meta.env.DEV && <><p className="small muted">Alternative access with a test token:</p><form onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    const session = sessionFromToken(token.trim());
    await request('/swagger/v1/swagger.json', session.token);
    setToken(''); onLogin(session);
  }); }}><label htmlFor="token">Access token</label><input id="token" type="password" value={token} onChange={e => setToken(e.target.value)} autoComplete="off" spellCheck={false} required disabled={operation.busy} placeholder="Paste your test token"/><button className="primary full" disabled={operation.busy || !token.trim()}>Open dashboard →</button></form><details><summary>How to get local access</summary><p>In the terminal where you will start the API:</p><pre>./backend/scripts/Use-LocalAdmin.ps1{'\n'}$env:COMUNIBOT_OPERATOR_TOKEN | Set-Clipboard</pre><p>Start the API from that terminal and paste the token here. It expires in 30 minutes. Clear your clipboard when finished.</p></details></>}<p className="small muted">Your credential stays in memory only. Sign in again after reloading or closing this page.</p></div></main></div>;
}
