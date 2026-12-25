import { describe, expect, it } from 'vitest';
import {
  classificarDotEvento,
  gerarGradeMensal,
  gerarIcsEventoReal,
  normalizarPrazoParaIso,
  obterFeriadoOuRecesso
} from './agenda-calendario.utils';

describe('agenda-calendario.utils', () => {
  it('normaliza datas BR e ISO corretamente', () => {
    expect(normalizarPrazoParaIso('25/12/2026')).toBe('2026-12-25');
    expect(normalizarPrazoParaIso('2026-12-25T10:00:00Z')).toBe('2026-12-25');
    expect(normalizarPrazoParaIso('inválido')).toBeNull();
  });

  it('classifica dots por criticidade real', () => {
    expect(classificarDotEvento({ id: '1', titulo: 'P', numeroProcesso: '1', prazoFatal: '2026-12-20', coluna: 3 }, '2026-12-25')).toBe('concluido');
    expect(classificarDotEvento({ id: '2', titulo: 'P', numeroProcesso: '1', prazoFatal: '2026-12-26', coluna: 0 }, '2026-12-25')).toBe('urgente');
    expect(classificarDotEvento({ id: '3', titulo: 'P', numeroProcesso: '1', prazoFatal: '2026-12-30', coluna: 1 }, '2026-12-25')).toBe('andamento');
    expect(classificarDotEvento({ id: '4', titulo: 'P', numeroProcesso: '1', prazoFatal: '2026-12-30', coluna: 0 }, '2026-12-25')).toBe('aberto');
  });

  it('gera grade mensal de 42 células com dots visíveis no dia certo', () => {
    const grade = gerarGradeMensal(2026, 11, [
      { id: 'ev1', titulo: 'Réplica', numeroProcesso: '2101760-84.2025.8.26.0000', prazoFatal: '28/12/2026', coluna: 0 }
    ], '2026-12-25');

    expect(grade).toHaveLength(42);
    const dia28 = grade.find(d => d.iso === '2026-12-28');
    expect(dia28?.eventos).toHaveLength(1);
    expect(dia28?.dots).toEqual(['aberto']);
  });

  it('gera arquivo .ics com data fatal real e alarmes D-2/D-1', () => {
    const ics = gerarIcsEventoReal({
      id: 'ev1',
      titulo: 'Agravo Interno',
      numeroProcesso: '2101760-84.2025.8.26.0000',
      prazoFatal: '28/12/2026',
      coluna: 0,
      responsavel: 'Dr. Fábio'
    });

    expect(ics).toContain('DTSTART;VALUE=DATE:20261228');
    expect(ics).toContain('DTEND;VALUE=DATE:20261229');
    expect(ics).toContain('TRIGGER:-P2D');
    expect(ics).toContain('TRIGGER:-P1D');
  });

  it('identifica feriados nacionais e recesso forense Art. 220 CPC', () => {
    expect(obterFeriadoOuRecesso('2026-11-20')).toContain('Consciência Negra');
    expect(obterFeriadoOuRecesso('2026-12-22')).toContain('Art. 220 CPC');
    expect(obterFeriadoOuRecesso('2027-01-10')).toContain('Art. 220 CPC');
    expect(obterFeriadoOuRecesso('2026-06-15')).toBeNull();
  });
});
