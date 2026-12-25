import { describe, expect, it } from 'vitest';
import { normalizarNomeTag } from './dossie-tags.utils';

describe('normalizarNomeTag', () => {
  it('remove espaços e aceita nome válido entre 2 e 32 chars', () => {
    expect(normalizarNomeTag('  Urgente  ')).toBe('Urgente');
    expect(normalizarNomeTag('TJ')).toBe('TJ');
  });

  it('rejeita tag vazia, muito curta ou maior que 32 caracteres', () => {
    expect(normalizarNomeTag('')).toBeNull();
    expect(normalizarNomeTag(' a ')).toBeNull();
    expect(normalizarNomeTag('x'.repeat(33))).toBeNull();
  });
});
