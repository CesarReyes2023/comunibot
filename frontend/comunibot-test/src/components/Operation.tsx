import { useRef, useState } from 'react';

export function useOperation() {
  const lock = useRef(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  async function run(action: () => Promise<void>) {
    if (lock.current) return;
    lock.current = true; setBusy(true); setError(''); setNotice('');
    try { await action(); }
    catch (e) { setError(e instanceof Error ? e.message : 'The operation could not be completed.'); }
    finally { lock.current = false; setBusy(false); }
  }
  return { busy, error, notice, setNotice, run };
}

export function Feedback({ busy, error, notice }: { busy: boolean; error: string; notice: string }) {
  return <div aria-live="polite">{busy && <p className="muted">Processing…</p>}{error && <p className="alert error" role="alert">{error}</p>}{notice && <p className="alert success" role="status">{notice}</p>}</div>;
}
