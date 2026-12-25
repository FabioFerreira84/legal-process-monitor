import { InjectionToken } from '@angular/core';

export function resolveDefaultApiBaseUrl(): string {
  return typeof window !== 'undefined' && window.location.hostname === 'localhost'
    ? 'http://localhost:5000/api'
    : 'https://legal-process-monitor-api.onrender.com/api';
}

export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: resolveDefaultApiBaseUrl
});
