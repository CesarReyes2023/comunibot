export interface Message { sequence: number; role: string; content: string; createdAt: string }
export interface Conversation { id: string; messages: Message[] }
export interface ChatResult { conversationId: string; response: string }
export interface Operator { subject: string; issuer: string; enabled: boolean }
export interface OutboxEntry { id: string; inboxId: string; conversationId: string; body: string; state: string }

export class ApiError extends Error {
  constructor(public status: number, message: string) { super(message); }
}

const errors: Record<number, string> = {
  429: 'Demasiados intentos. Espera un minuto antes de volver a intentar.',
  400: 'Revisa los datos. Algún campo no cumple el formato permitido.',
  401: 'La sesión venció o la credencial no es válida. Vuelve a conectar tu sesión.',
  403: 'Tu rol no permite realizar esta operación.',
  404: 'Recurso no disponible. Comprueba el identificador, tus asignaciones y que la API esté en Development.',
  409: 'No se puede aplicar este cambio al estado actual. Consulta el recurso antes de volver a intentarlo.',
  503: 'El servicio no está listo. Comprueba PostgreSQL y las migraciones.'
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
    throw new ApiError(0, 'No se obtuvo respuesta de la API. Si estabas guardando, consulta el recurso antes de repetir: el cambio podría haberse aplicado.');
  }
  if (!response.ok) throw new ApiError(response.status, errors[response.status] ?? 'La operación falló. Consulta el recurso antes de repetir un cambio.');
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}

export const uuidPattern = '[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}';
export function requireId(value: string): string {
  const id = value.trim();
  if (!new RegExp(`^${uuidPattern}$`).test(id) || id === '00000000-0000-0000-0000-000000000000') throw new Error('Introduce un UUID válido y distinto de cero.');
  return id;
}

export interface ConversationSummary { id: string; createdAt: string; lastMessageAt: string | null; messageCount: number }
