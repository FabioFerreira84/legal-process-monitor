import { describe, expect, it, afterEach } from 'vitest';
import { resolveDefaultApiBaseUrl } from './api-base-url.token';

describe('resolveDefaultApiBaseUrl', () => {
  const originalWindow = globalThis.window;

  afterEach(() => {
    if (originalWindow === undefined) {
      delete (globalThis as { window?: Window }).window;
    } else {
      globalThis.window = originalWindow;
    }
  });

  it('retorna URL local quando hostname é localhost', () => {
    globalThis.window = { location: { hostname: 'localhost' } } as Window;
    expect(resolveDefaultApiBaseUrl()).toBe('http://localhost:5000/api');
  });

  it('retorna URL de produção quando hostname não é localhost', () => {
    globalThis.window = { location: { hostname: 'lexferreira.com.br' } } as Window;
    expect(resolveDefaultApiBaseUrl()).toBe('https://legal-process-monitor-api.onrender.com/api');
  });

  it('faz fallback seguro para produção em SSR (sem window)', () => {
    delete (globalThis as { window?: Window }).window;
    expect(resolveDefaultApiBaseUrl()).toBe('https://legal-process-monitor-api.onrender.com/api');
  });
});
