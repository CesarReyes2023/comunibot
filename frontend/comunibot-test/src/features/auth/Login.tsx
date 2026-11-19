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
  } catch { throw new Error('Usa un token vigente con rol Operator o Administrator.'); }
}

export function Login({ onLogin }: { onLogin: (session: Session) => void }) {
  const [token, setToken] = useState('');
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const operation = useOperation();
  return <div className="login-layout"><section className="login-intro"><span className="brand"><b className="logo">c.</b>Comunibot</span><p className="eyebrow">PARTICIPACIÓN CIUDADANA · COMUNIDADES</p><h1>Más cerca de<br />tu comunidad.</h1><p>Un lugar para atender conversaciones, coordinar operadores y revisar cada respuesta.</p><div className="login-note">Piloto activo: recolección de basura y reciclaje en Queens.<br />{import.meta.env.DEV ? 'Entorno local · Usa datos ficticios.' : 'Acceso exclusivo para el equipo autorizado.'}</div></section><main className="login-panel"><div className="card"><span className="pill">{import.meta.env.DEV ? 'ACCESO DE PRUEBAS' : 'ACCESO DEL EQUIPO'}</span><h2>Bienvenido al equipo</h2><p className="muted">Conecta tu sesión de administrador u operador.</p><form onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    try {
      const result = await request<{token: string}>('/api/auth/local/login', '', 'POST', {username, password});
      const session = sessionFromToken(result.token);
      setUsername(''); setToken(''); onLogin(session);
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) throw new Error('Usuario o contraseña incorrectos, o cuenta temporalmente bloqueada.');
      throw error;
    } finally { setPassword(''); }
  }); }}><label htmlFor="username">Usuario</label><input id="username" value={username} onChange={e => setUsername(e.target.value)} autoComplete="username" maxLength={64} required disabled={operation.busy}/><label htmlFor="password">Contraseña</label><input id="password" type="password" value={password} onChange={e => setPassword(e.target.value)} autoComplete="current-password" maxLength={128} required disabled={operation.busy}/><button className="primary full" disabled={operation.busy || !username.trim() || !password}>Iniciar sesión</button></form><Feedback {...operation}/>{import.meta.env.DEV && <><p className="small muted">Acceso alternativo con token de pruebas:</p><form onSubmit={e => { e.preventDefault(); void operation.run(async () => {
    const session = sessionFromToken(token.trim());
    await request('/swagger/v1/swagger.json', session.token);
    setToken(''); onLogin(session);
  }); }}><label htmlFor="token">Token de acceso</label><input id="token" type="password" value={token} onChange={e => setToken(e.target.value)} autoComplete="off" spellCheck={false} required disabled={operation.busy} placeholder="Pega tu token de pruebas"/><button className="primary full" disabled={operation.busy || !token.trim()}>Entrar al panel →</button></form><details><summary>Cómo obtener el acceso local</summary><p>En la misma terminal donde iniciarás la API:</p><pre>./backend/scripts/Use-LocalAdmin.ps1{'\n'}$env:COMUNIBOT_OPERATOR_TOKEN | Set-Clipboard</pre><p>Inicia la API desde esa terminal y pega el token aquí. Caduca en 30 minutos. Limpia el portapapeles al terminar.</p></details></>}<p className="small muted">La credencial permanece solo en memoria. Al recargar o cerrar la página tendrás que conectar de nuevo.</p></div></main></div>;
}
