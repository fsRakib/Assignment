/** Backend base URL, overridable at build/dev time with VITE_API_URL. */
export const API_URL: string = (import.meta.env.VITE_API_URL ?? 'http://localhost:8080').replace(/\/+$/, '')
