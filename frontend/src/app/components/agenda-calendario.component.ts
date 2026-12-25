import { Component, Input, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { TarefaProcessual } from '../models/processo.model';
import {
  DiaCalendarioAgenda,
  classificarDotEvento,
  gerarGradeMensal,
  gerarIcsEventoReal,
  normalizarPrazoParaIso
} from './agenda-calendario.utils';

const MESES_PT = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'
];

@Component({
  selector: 'app-agenda-calendario',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ag-wrap">
      <div class="ag-card">
        <div class="ag-head">
          <div>
            <h3>Agenda Forense • {{ tituloMes() }}</h3>
            <p class="ag-sub">Prazos reais do escritório com alertas visuais — clique no dia para ver detalhes e adicionar ao calendário.</p>
          </div>
          <div class="ag-nav">
            <button type="button" class="ag-btn" (click)="mudarMes(-1)" aria-label="Mês anterior">‹</button>
            <button type="button" class="ag-btn ag-btn-today" (click)="irParaHoje()">Hoje</button>
            <button type="button" class="ag-btn" (click)="mudarMes(1)" aria-label="Próximo mês">›</button>
          </div>
        </div>

        <div class="ag-legend">
          <span><i class="dot urgente"></i>Vencido / D-1</span>
          <span><i class="dot aberto"></i>Prazo aberto</span>
          <span><i class="dot andamento"></i>Em elaboração / revisão</span>
          <span><i class="dot concluido"></i>Protocolado</span>
        </div>

        <div class="ag-weekdays">
          <span>Dom</span><span>Seg</span><span>Ter</span><span>Qua</span><span>Qui</span><span>Sex</span><span>Sáb</span>
        </div>

        <div class="ag-grid">
          @for (d of grade(); track d.iso) {
            <button
              type="button"
              class="ag-day"
              [class.muted]="!d.doMesAtual"
              [class.today]="d.ehHoje"
              [class.selected]="diaSelecionadoIso() === d.iso"
              [class.holiday]="!!d.feriadoLabel"
              [attr.title]="d.feriadoLabel || null"
              (click)="diaSelecionadoIso.set(d.iso)"
            >
              <span class="ag-num">{{ d.dia }}</span>
              @if (d.dots.length > 0) {
                <span class="ag-dots">
                  @for (dot of d.dots; track dot) {
                    <i class="dot" [class]="'dot ' + dot"></i>
                  }
                </span>
              }
              @if (d.eventos.length > 0) {
                <span class="ag-count">{{ d.eventos.length }}</span>
              }
            </button>
          }
        </div>
      </div>

      <aside class="ag-side">
        <div class="ag-side-head">
          <h4>Compromissos de {{ dataSelecionadaFormatada() }}</h4>
          <span class="ag-pill">{{ eventosDoDia().length }}</span>
        </div>

        @if (feriadoDoDiaSelecionado(); as fer) {
          <div class="ag-holiday-banner">{{ fer }}</div>
        }

        @for (ev of eventosDoDia(); track ev.id) {
          <article class="ag-ev">
            <div class="ag-ev-top">
              <span class="ag-status" [class]="classeDot(ev)">{{ rotuloStatus(ev.coluna) }}</span>
              <span class="ag-cnj">{{ ev.numeroProcesso }}</span>
            </div>
            <strong class="ag-ev-title">{{ ev.titulo }}</strong>
            <div class="ag-ev-meta">Responsável: {{ ev.responsavel || 'Não informado' }} • Fatal: {{ ev.prazoFatal }}</div>
            <button type="button" class="ag-btn-cal" (click)="adicionarAoCalendario(ev)">
              Adicionar ao Calendário (.ics)
            </button>
          </article>
        } @empty {
          <p class="ag-empty">Nenhum prazo agendado para esta data.</p>
        }

        <div class="ag-upcoming">
          <h5>Próximos prazos em aberto</h5>
          @for (ev of proximosPrazos(); track ev.id) {
            <button type="button" class="ag-up-row" (click)="selecionarEvento(ev)">
              <i class="dot" [class]="'dot ' + classeDot(ev)"></i>
              <span class="ag-up-title">{{ ev.titulo }}</span>
              <span class="ag-up-date">{{ ev.prazoFatal }}</span>
            </button>
          } @empty {
            <p class="ag-empty">Sem prazos pendentes no momento.</p>
          }
        </div>
      </aside>
    </div>
  `,
  styles: [`
    .ag-wrap { display: grid; grid-template-columns: minmax(0, 1.55fr) minmax(280px, 1fr); gap: 1rem; margin-top: 0.75rem; }
    @media (max-width: 960px) { .ag-wrap { grid-template-columns: 1fr; } }
    .ag-card, .ag-side { background: #0f131c; border: 1px solid rgba(255,255,255,0.08); border-radius: 12px; padding: 1.1rem; }
    .ag-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
    .ag-head h3 { margin: 0; font-size: 1.05rem; color: #f1f5f9; }
    .ag-sub { margin: 0.2rem 0 0; font-size: 0.76rem; color: #94a3b8; }
    .ag-nav { display: flex; gap: 0.35rem; }
    .ag-btn { padding: 0.35rem 0.7rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.14); background: #090b10; color: #e2e8f0; cursor: pointer; font-size: 0.86rem; }
    .ag-btn-today { font-size: 0.76rem; font-weight: 600; }
    .ag-legend { display: flex; flex-wrap: wrap; gap: 0.9rem; margin: 0.85rem 0; font-size: 0.73rem; color: #94a3b8; }
    .ag-legend span { display: inline-flex; align-items: center; gap: 0.35rem; }
    .dot { display: inline-block; width: 7px; height: 7px; border-radius: 999px; background: #94a3b8; }
    .dot.urgente { background: #ef4444; }
    .dot.aberto { background: #c9a24b; }
    .dot.andamento { background: #3b82f6; }
    .dot.concluido { background: #10b981; }
    .ag-weekdays { display: grid; grid-template-columns: repeat(7, 1fr); text-align: center; font-size: 0.7rem; text-transform: uppercase; color: #64748b; margin-bottom: 0.35rem; letter-spacing: 0.04em; }
    .ag-grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: 0.35rem; }
    .ag-day { position: relative; min-height: 62px; border-radius: 9px; border: 1px solid rgba(255,255,255,0.06); background: #090b10; color: #e2e8f0; display: flex; flex-direction: column; align-items: center; justify-content: space-between; padding: 0.4rem 0.25rem; cursor: pointer; transition: border-color 0.15s ease; }
    .ag-day:hover { border-color: rgba(201,162,75,0.5); }
    .ag-day.muted { opacity: 0.38; }
    .ag-day.today { border-color: rgba(37,99,235,0.75); }
    .ag-day.holiday { background: rgba(201,162,75,0.05); }
    .ag-day.selected { border-color: #c9a24b; background: rgba(201,162,75,0.09); }
    .ag-holiday-banner { margin-bottom: 0.65rem; padding: 0.45rem 0.65rem; border-radius: 7px; border: 1px solid rgba(201,162,75,0.35); background: rgba(201,162,75,0.1); color: #e5c982; font-size: 0.74rem; font-weight: 600; }
    .ag-num { font-size: 0.8rem; font-weight: 600; }
    .ag-dots { display: flex; gap: 3px; align-items: center; justify-content: center; flex-wrap: wrap; }
    .ag-count { position: absolute; top: 4px; right: 5px; font-size: 0.62rem; color: #94a3b8; }
    .ag-side-head { display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.75rem; }
    .ag-side-head h4 { margin: 0; font-size: 0.9rem; color: #f1f5f9; }
    .ag-pill { font-size: 0.72rem; padding: 0.12rem 0.5rem; border-radius: 999px; background: rgba(201,162,75,0.16); color: #e5c982; font-weight: 700; }
    .ag-ev { padding: 0.7rem; border-radius: 9px; background: #090b10; border: 1px solid rgba(255,255,255,0.08); margin-bottom: 0.55rem; display: flex; flex-direction: column; gap: 0.3rem; }
    .ag-ev-top { display: flex; justify-content: space-between; gap: 0.4rem; flex-wrap: wrap; align-items: center; }
    .ag-status { font-size: 0.67rem; padding: 0.12rem 0.45rem; border-radius: 5px; font-weight: 600; }
    .ag-status.urgente { background: rgba(239,68,68,0.16); color: #fca5a5; }
    .ag-status.aberto { background: rgba(201,162,75,0.16); color: #e5c982; }
    .ag-status.andamento { background: rgba(59,130,246,0.16); color: #93c5fd; }
    .ag-status.concluido { background: rgba(16,185,129,0.16); color: #6ee7b7; }
    .ag-cnj { font-size: 0.7rem; color: #94a3b8; }
    .ag-ev-title { font-size: 0.84rem; color: #f1f5f9; }
    .ag-ev-meta { font-size: 0.72rem; color: #94a3b8; }
    .ag-btn-cal { align-self: flex-start; margin-top: 0.25rem; padding: 0.32rem 0.65rem; border-radius: 7px; border: 1px solid rgba(201,162,75,0.45); background: rgba(201,162,75,0.1); color: #e5c982; font-size: 0.73rem; font-weight: 600; cursor: pointer; }
    .ag-upcoming { margin-top: 1rem; padding-top: 0.85rem; border-top: 1px solid rgba(255,255,255,0.08); }
    .ag-upcoming h5 { margin: 0 0 0.5rem; font-size: 0.76rem; text-transform: uppercase; color: #94a3b8; letter-spacing: 0.04em; }
    .ag-up-row { width: 100%; display: flex; align-items: center; gap: 0.5rem; padding: 0.42rem 0.5rem; border-radius: 7px; border: 1px solid transparent; background: transparent; color: #e2e8f0; cursor: pointer; font-size: 0.78rem; text-align: left; }
    .ag-up-row:hover { background: rgba(255,255,255,0.04); border-color: rgba(255,255,255,0.08); }
    .ag-up-title { flex: 1; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .ag-up-date { font-size: 0.72rem; color: #94a3b8; }
    .ag-empty { margin: 0; font-size: 0.76rem; color: #64748b; }
  `]
})
export class AgendaCalendarioComponent {
  private readonly hojeIso = new Date().toISOString().slice(0, 10);
  private readonly ano = signal(new Date().getFullYear());
  private readonly mes = signal(new Date().getMonth());
  readonly diaSelecionadoIso = signal(this.hojeIso);
  private readonly eventosSignal = signal<TarefaProcessual[]>([]);

  @Input({ required: true }) set tarefas(value: TarefaProcessual[]) {
    this.eventosSignal.set(value ?? []);
  }

  readonly tituloMes = computed(() => `${MESES_PT[this.mes()]} ${this.ano()}`);

  readonly grade = computed<DiaCalendarioAgenda<TarefaProcessual>[]>(() =>
    gerarGradeMensal(this.ano(), this.mes(), this.eventosSignal(), this.hojeIso)
  );

  readonly eventosDoDia = computed(() =>
    this.eventosSignal().filter(ev => normalizarPrazoParaIso(ev.prazoFatal) === this.diaSelecionadoIso())
  );

  readonly proximosPrazos = computed(() =>
    this.eventosSignal()
      .filter(ev => ev.coluna !== 3 && Boolean(normalizarPrazoParaIso(ev.prazoFatal)))
      .sort((a, b) => (normalizarPrazoParaIso(a.prazoFatal) ?? '').localeCompare(normalizarPrazoParaIso(b.prazoFatal) ?? ''))
      .slice(0, 5)
  );

  readonly dataSelecionadaFormatada = computed(() => {
    const [y, m, d] = this.diaSelecionadoIso().split('-');
    return `${d}/${m}/${y}`;
  });

  readonly feriadoDoDiaSelecionado = computed(() => {
    const cell = this.grade().find(d => d.iso === this.diaSelecionadoIso());
    return cell?.feriadoLabel ?? null;
  });

  mudarMes(delta: number): void {
    const dt = new Date(Date.UTC(this.ano(), this.mes() + delta, 1));
    this.ano.set(dt.getUTCFullYear());
    this.mes.set(dt.getUTCMonth());
  }

  irParaHoje(): void {
    const hoje = new Date();
    this.ano.set(hoje.getFullYear());
    this.mes.set(hoje.getMonth());
    this.diaSelecionadoIso.set(this.hojeIso);
  }

  selecionarEvento(ev: TarefaProcessual): void {
    const iso = normalizarPrazoParaIso(ev.prazoFatal);
    if (!iso) return;
    const [y, m] = iso.split('-').map(Number);
    this.ano.set(y);
    this.mes.set(m - 1);
    this.diaSelecionadoIso.set(iso);
  }

  classeDot(ev: TarefaProcessual): string {
    return classificarDotEvento(ev, this.hojeIso);
  }

  rotuloStatus(status: number): string {
    switch (status) {
      case 0: return 'Intimação';
      case 1: return 'Elaboração';
      case 2: return 'Revisão';
      case 3: return 'Protocolado';
      default: return 'Prazo';
    }
  }

  adicionarAoCalendario(ev: TarefaProcessual): void {
    const ics = gerarIcsEventoReal(ev);
    const blob = new Blob([ics], { type: 'text/calendar;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `prazo-${ev.numeroProcesso.replace(/[^0-9.-]/g, '') || ev.id}.ics`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}
