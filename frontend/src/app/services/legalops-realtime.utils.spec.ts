import { describe, expect, it } from 'vitest';
import { resolveHubUrlFromApiBase } from './legalops-realtime.utils';

describe('resolveHubUrlFromApiBase', () => {
  it('deriva URL do hub SignalR a partir de localhost', () => {
    expect(resolveHubUrlFromApiBase('http://localhost:5000/api')).toBe('http://localhost:5000/hubs/legalops');
  });

  it('deriva URL do hub SignalR removendo barra final opcional', () => {
    expect(resolveHubUrlFromApiBase('https://legal-process-monitor-api.onrender.com/api/')).toBe(
      'https://legal-process-monitor-api.onrender.com/hubs/legalops'
    );
  });
});
