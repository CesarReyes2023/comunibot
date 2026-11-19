export interface Message { sequence: number; role: string; content: string; createdAt: string }
export interface Conversation { id: string; messages: Message[] }
export interface ChatResult { conversationId: string; response: string }
export interface Operator { subject: string; issuer: string; enabled: boolean }
export interface OutboxEntry { id: string; inboxId: string; conversationId: string; body: string; state: string }

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

const errors: Record<number, string> = {
  429: 'Too many attempts. Wait a minute before trying again.',
  400: 'Check your input. A field does not match the required format.',
  401: 'Your session expired or your credential is invalid. Sign in again.',
  403: 'Your role does not allow this operation.',
  404: 'Resource unavailable. Check the ID, your assignments and API availability.',
  409: 'This change cannot be applied to the current state. Reload the resource before trying again.',
  503: 'The service is not ready. Check PostgreSQL and migrations.'
};

// No persistence of tokens, response bodies or citizen messages in browser storage.
export async function request<T>(path: string, token = '', method = 'GET', body?: unknown): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, {
      method, cache: 'no-store', signal: AbortSignal.timeout(20000),
      headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}), ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}) },
      ...(body !== undefined ? { body: JSON.stringify(body) } : {})
    });
  } catch {
    throw new ApiError(0, 'The API did not respond. If you were saving, reload the resource before retrying: the change may have been applied.');
  }
  if (!response.ok) throw new ApiError(response.status, errors[response.status] ?? 'The operation failed. Reload the resource before retrying a change.');
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}

export const uuidPattern = '[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}';
export function requireId(value: string): string {
  const id = value.trim();
  if (!new RegExp(`^${uuidPattern}$`).test(id) || id === '00000000-0000-0000-0000-000000000000') throw new Error('Enter a valid, non-zero UUID.');
  return id;
}

export interface ConversationSummary { id: string; createdAt: string; lastMessageAt: string | null; messageCount: number }
