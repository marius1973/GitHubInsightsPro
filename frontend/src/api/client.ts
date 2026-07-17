import axios from 'axios';
import { Sentry } from '../observability/sentry';

export const API_BASE = (import.meta.env.VITE_API_URL as string) || 'http://localhost:5000/api';
export const API_ORIGIN = API_BASE.replace(/\/api\/?$/, '');

const TOKEN_KEY = 'gh_access_token';

export function getAccessToken(): string | null {
  return localStorage.getItem(TOKEN_KEY);
}

export function setAccessToken(token: string | null) {
  if (token) localStorage.setItem(TOKEN_KEY, token);
  else localStorage.removeItem(TOKEN_KEY);
}

export const api = axios.create({
  baseURL: API_BASE,
  withCredentials: true,
});

api.interceptors.request.use((config) => {
  const token = getAccessToken();
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

api.interceptors.response.use(
  (response) => response,
  (error) => {
    const status = error?.response?.status as number | undefined;
    // Report unexpected server errors; skip expected 4xx auth/not-found/rate-limit
    if (status && status >= 500) {
      Sentry.captureException(error, {
        tags: { api_status: String(status), api_url: error?.config?.url ?? 'unknown' },
      });
    }
    return Promise.reject(error);
  }
);

export interface ApiErrorBody {
  error?: string;
  code?: string;
  message?: string;
  resetUnix?: number;
  resetAt?: string;
  secondsUntilReset?: number;
  remaining?: number;
  limit?: number;
}

export function getApiError(error: unknown): { status?: number; body: ApiErrorBody } {
  if (axios.isAxiosError(error)) {
    return {
      status: error.response?.status,
      body: (error.response?.data as ApiErrorBody) ?? {},
    };
  }
  return { body: {} };
}
