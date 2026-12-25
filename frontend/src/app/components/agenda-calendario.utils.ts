export type DotCategoria = 'urgente' | 'aberto' | 'andamento' | 'concluido';

export interface EventoAgendaMinimo {
  id: string;
  titulo: string;
  numeroProcesso: string;
  prazoFatal: string; // dd/MM/yyyy ou yyyy-MM-dd
  coluna: number; // 0 Intimação, 1 Elaboração, 2 Revisão, 3 Protocolado
  responsavel?: string;
}

export interface DiaCalendarioAgenda<T extends EventoAgendaMinimo = EventoAgendaMinimo> {
  iso: string; // yyyy-MM-dd
  dia: number;
  doMesAtual: boolean;
  ehHoje: boolean;
  feriadoLabel?: string | null;
  eventos: T[];
  dots: DotCategoria[];
}

const FERIADOS_NACIONAIS_FIXOS: Record<string, string> = {
  '01-01': 'Confraternização Universal',
  '04-21': 'Tiradentes',
  '05-01': 'Dia do Trabalho',
  '09-07': 'Independência do Brasil',
  '10-12': 'Nossa Sra. Aparecida',
  '11-02': 'Finados',
  '11-15': 'Proclamação da República',
  '11-20': 'Consciência Negra (Lei 14.759/23)',
  '12-25': 'Natal'
};

export function obterFeriadoOuRecesso(iso: string): string | null {
  const mmdd = iso.slice(5, 10);
  if (FERIADOS_NACIONAIS_FIXOS[mmdd]) return FERIADOS_NACIONAIS_FIXOS[mmdd];
  if (mmdd >= '12-20' || mmdd <= '01-20') return 'Recesso Forense (Art. 220 CPC)';
  return null;
}

export function normalizarPrazoParaIso(raw: string): string | null {
  const s = (raw || '').trim();
  if (/^\d{4}-\d{2}-\d{2}/.test(s)) return s.slice(0, 10);
  const br = s.match(/^(\d{2})\/(\d{2})\/(\d{4})/);
  if (br) return `${br[3]}-${br[2]}-${br[1]}`;
  return null;
}

export function classificarDotEvento(ev: EventoAgendaMinimo, hojeIso: string): DotCategoria {
  if (ev.coluna === 3) return 'concluido';
  const iso = normalizarPrazoParaIso(ev.prazoFatal);
  if (iso && iso <= adicionarDiasIso(hojeIso, 1)) return 'urgente';
  if (ev.coluna === 1 || ev.coluna === 2) return 'andamento';
  return 'aberto';
}

export function adicionarDiasIso(iso: string, dias: number): string {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d + dias));
  return dt.toISOString().slice(0, 10);
}

export function gerarGradeMensal<T extends EventoAgendaMinimo>(
  ano: number,
  mesZeroIndexed: number,
  eventos: T[],
  hojeIso: string
): DiaCalendarioAgenda<T>[] {
  const primeiroDiaMes = new Date(Date.UTC(ano, mesZeroIndexed, 1));
  const inicioSemana = primeiroDiaMes.getUTCDay(); // 0 = Dom
  const cursor = new Date(Date.UTC(ano, mesZeroIndexed, 1 - inicioSemana));

  const porData = new Map<string, T[]>();
  for (const ev of eventos) {
    const iso = normalizarPrazoParaIso(ev.prazoFatal);
    if (!iso) continue;
    const lista = porData.get(iso) ?? [];
    lista.push(ev);
    porData.set(iso, lista);
  }

  const dias: DiaCalendarioAgenda<T>[] = [];
  for (let i = 0; i < 42; i++) {
    const iso = cursor.toISOString().slice(0, 10);
    const evs = porData.get(iso) ?? [];
    const cats = Array.from(new Set(evs.map(e => classificarDotEvento(e, hojeIso)))).slice(0, 4);
    dias.push({
      iso,
      dia: cursor.getUTCDate(),
      doMesAtual: cursor.getUTCMonth() === mesZeroIndexed,
      ehHoje: iso === hojeIso,
      feriadoLabel: obterFeriadoOuRecesso(iso),
      eventos: evs,
      dots: cats
    });
    cursor.setUTCDate(cursor.getUTCDate() + 1);
  }
  return dias;
}

export function gerarIcsEventoReal(ev: EventoAgendaMinimo): string {
  const iso = normalizarPrazoParaIso(ev.prazoFatal) ?? new Date().toISOString().slice(0, 10);
  const compact = iso.replaceAll('-', '');
  const [y, m, d] = iso.split('-').map(Number);
  const endCompact = new Date(Date.UTC(y, m - 1, d + 1)).toISOString().slice(0, 10).replaceAll('-', '');
  const stamp = new Date().toISOString().replace(/[-:]/g, '').slice(0, 15) + 'Z';
  const esc = (v: string) => v.replaceAll('\\', '\\\\').replaceAll(';', '\\;').replaceAll(',', '\\,').replaceAll('\n', '\\n');

  return [
    'BEGIN:VCALENDAR',
    'VERSION:2.0',
    'PRODID:-//LexFerreira//Agenda Forense//PT-BR',
    'CALSCALE:GREGORIAN',
    'METHOD:PUBLISH',
    'BEGIN:VEVENT',
    `UID:agenda-${ev.id}-${compact}@lexferreira`,
    `DTSTAMP:${stamp}`,
    `DTSTART;VALUE=DATE:${compact}`,
    `DTEND;VALUE=DATE:${endCompact}`,
    `SUMMARY:${esc(`[PRAZO FATAL] ${ev.numeroProcesso} — ${ev.titulo}`)}`,
    `DESCRIPTION:${esc(`Processo: ${ev.numeroProcesso}\nTarefa: ${ev.titulo}\nResponsável: ${ev.responsavel || 'Não informado'}\nPrazo Fatal: ${ev.prazoFatal}`)}`,
    'STATUS:CONFIRMED',
    'BEGIN:VALARM',
    'TRIGGER:-P2D',
    'ACTION:DISPLAY',
    `DESCRIPTION:${esc(`Lembrete D-2: ${ev.titulo} (${ev.numeroProcesso})`)}`,
    'END:VALARM',
    'BEGIN:VALARM',
    'TRIGGER:-P1D',
    'ACTION:DISPLAY',
    `DESCRIPTION:${esc(`URGENTE D-1: ${ev.titulo} vence amanhã (${ev.numeroProcesso})`)}`,
    'END:VALARM',
    'END:VEVENT',
    'END:VCALENDAR'
  ].join('\r\n') + '\r\n';
}
