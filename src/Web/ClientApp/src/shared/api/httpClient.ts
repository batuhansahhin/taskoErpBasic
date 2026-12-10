export type ApiBody = {
  title?: string;
  errors?: Record<string, string[]>;
};

export class ApiError extends Error {
  body?: ApiBody;

  constructor(message: string, body?: ApiBody) {
    super(message);
    this.body = body;
  }
}

export async function http<T = unknown>(path: string, options: RequestInit = {}): Promise<T> {
  const headers = new Headers(options.headers);
  const formData = typeof FormData !== 'undefined' && options.body instanceof FormData;
  if (options.body && !formData && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const response = await fetch(path, {
    credentials: 'include',
    ...options,
    headers,
  });

  if (!response.ok) {
    const parsed: unknown = await response.json().catch(() => ({}));
    // Bazı uçlar (ör. personel) hata metnini düz JSON string olarak döner.
    if (typeof parsed === 'string' && parsed.trim()) throw new ApiError(parsed);
    const body = (parsed ?? {}) as ApiBody;
    throw new ApiError(body.title || 'İstek başarısız.', body);
  }

  if (response.status === 204) return null as T;
  const text = await response.text();
  return (text ? JSON.parse(text) : null) as T;
}

export function errorText(error: unknown) {
  if (error instanceof ApiError && error.body?.errors) {
    return Object.values(error.body.errors).flat().join(' ');
  }
  return error instanceof Error ? error.message : 'İstek başarısız.';
}
