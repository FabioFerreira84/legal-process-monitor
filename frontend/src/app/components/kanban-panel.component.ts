import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { StatusTarefaColuna, TarefaProcessual } from '../models/processo.model';
import { AgendaCalendarioComponent } from './agenda-calendario.component';

@Component({
  selector: 'app-kanban-panel',
  standalone: true,
  imports: [CommonModule, FormsModule, AgendaCalendarioComponent],
  template: `
    <div class="inteligencia-tab-content animate-fade-in">
      <div class="legal-card-ai">
        <div class="card-ai-header">
          <div class="ai-badge-title">
            <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true">
              <rect x="3" y="3" width="18" height="18" rx="2" />
              <path d="M9 3v18M15 3v18" />
            </svg>
            <div>
              <h4>Quadro Kanban de Prazos & Tarefas • {{ nomeEscritorio }}</h4>
              <span class="subtitle">Fluxo isolado por escritório ({{ tenantId }}) em SQLite WAL: Intimação → Elaboração → Revisão → Protocolado</span>
            </div>
          </div>
          <div class="kb-head-actions">
            <div class="kb-view-toggle" role="tablist" aria-label="Alternar visualização">
              <button type="button" [class.active]="visao === 'quadro'" (click)="visao = 'quadro'">Quadro</button>
              <button type="button" [class.active]="visao === 'agenda'" (click)="visao = 'agenda'">Agenda</button>
            </div>
            <button type="button" class="kb-btn-import" (click)="importarPrazo.emit()">
              + Importar Prazo da Calculadora
            </button>
          </div>
        </div>

        @if (visao === 'agenda') {
          <app-agenda-calendario [tarefas]="todasTarefas()" />
        } @else {

        <div class="kb-create-bar">
          <input
            type="text"
            class="kb-input kb-input-wide"
            [ngModel]="novaTitulo"
            (ngModelChange)="novaTituloChange.emit($event)"
            placeholder="Nova tarefa processual (ex: Minutar Agravo Interno)..."
          />
          <input
            type="text"
            class="kb-input"
            [ngModel]="novaResponsavel"
            (ngModelChange)="novaResponsavelChange.emit($event)"
            placeholder="Advogado(a) responsável"
          />
          <input
            type="date"
            class="kb-input kb-input-date"
            [ngModel]="novaPrazoIso"
            (ngModelChange)="novaPrazoIsoChange.emit($event)"
          />
          <button type="button" class="kb-btn-add" (click)="criarManual.emit()">+ Criar Tarefa</button>
        </div>

        <div class="kb-grid">
          <section class="kb-col kb-col-red" [class.drop-over]="colunaHover === 0" (dragover)="aoArrastarSobre($event, 0)" (dragleave)="colunaHover = null" (drop)="aoSoltar($event, 0)">
            <div class="kb-col-head">
              <strong>1. Intimação Recebida</strong>
              <span class="kb-count">{{ intimacao.length }}</span>
            </div>
            @for (t of intimacao; track t.id) {
              <article class="kb-card" draggable="true" (dragstart)="aoIniciarArraste(t)">
                <div class="kb-card-top">
                  <span>{{ t.numeroProcesso }}</span>
                  <button type="button" class="kb-del" (click)="remover.emit(t.id)" title="Excluir tarefa">×</button>
                </div>
                <strong class="kb-card-title">{{ t.titulo }}</strong>
                <p class="kb-card-desc">{{ t.descricao }}</p>
                <div class="kb-card-meta">Prazo Fatal: <strong>{{ t.prazoFatal }}</strong> • {{ t.responsavel }}</div>
                <button type="button" class="kb-move kb-move-blue" (click)="mover.emit({ tarefa: t, coluna: 1 })">
                  Iniciar Elaboração →
                </button>
              </article>
            }
          </section>

          <section class="kb-col kb-col-blue" [class.drop-over]="colunaHover === 1" (dragover)="aoArrastarSobre($event, 1)" (dragleave)="colunaHover = null" (drop)="aoSoltar($event, 1)">
            <div class="kb-col-head">
              <strong>2. Em Elaboração (Minuta)</strong>
              <span class="kb-count">{{ elaboracao.length }}</span>
            </div>
            @for (t of elaboracao; track t.id) {
              <article class="kb-card" draggable="true" (dragstart)="aoIniciarArraste(t)">
                <div class="kb-card-top">
                  <span>{{ t.numeroProcesso }}</span>
                  <button type="button" class="kb-del" (click)="remover.emit(t.id)" title="Excluir tarefa">×</button>
                </div>
                <strong class="kb-card-title">{{ t.titulo }}</strong>
                <p class="kb-card-desc">{{ t.descricao }}</p>
                <div class="kb-card-meta">Prazo Fatal: <strong>{{ t.prazoFatal }}</strong> • {{ t.responsavel }}</div>
                <div class="kb-card-actions">
                  <button type="button" class="kb-move-back" (click)="mover.emit({ tarefa: t, coluna: 0 })">←</button>
                  <button type="button" class="kb-move kb-move-gold" (click)="mover.emit({ tarefa: t, coluna: 2 })">
                    Enviar p/ Revisão →
                  </button>
                </div>
              </article>
            }
          </section>

          <section class="kb-col kb-col-gold" [class.drop-over]="colunaHover === 2" (dragover)="aoArrastarSobre($event, 2)" (dragleave)="colunaHover = null" (drop)="aoSoltar($event, 2)">
            <div class="kb-col-head">
              <strong>3. Revisão Sócio / Certificado</strong>
              <span class="kb-count">{{ revisao.length }}</span>
            </div>
            @for (t of revisao; track t.id) {
              <article class="kb-card" draggable="true" (dragstart)="aoIniciarArraste(t)">
                <div class="kb-card-top">
                  <span>{{ t.numeroProcesso }}</span>
                  <button type="button" class="kb-del" (click)="remover.emit(t.id)" title="Excluir tarefa">×</button>
                </div>
                <strong class="kb-card-title">{{ t.titulo }}</strong>
                <div class="kb-card-meta">Prazo Fatal: <strong>{{ t.prazoFatal }}</strong> • {{ t.responsavel }}</div>
                <input
                  type="text"
                  class="kb-input kb-input-proto"
                  [ngModel]="protocolos[t.id] || ''"
                  (ngModelChange)="protocoloChange.emit({ tarefaId: t.id, valor: $event })"
                  placeholder="Nº Recibo Protocolo e-SAJ/PJe..."
                />
                <div class="kb-card-actions">
                  <button type="button" class="kb-move-back" (click)="mover.emit({ tarefa: t, coluna: 1 })">←</button>
                  <button type="button" class="kb-move kb-move-green" (click)="mover.emit({ tarefa: t, coluna: 3 })">
                    Confirmar Protocolo
                  </button>
                </div>
              </article>
            }
          </section>

          <section class="kb-col kb-col-green" [class.drop-over]="colunaHover === 3" (dragover)="aoArrastarSobre($event, 3)" (dragleave)="colunaHover = null" (drop)="aoSoltar($event, 3)">
            <div class="kb-col-head">
              <strong>4. Protocolado nos Autos</strong>
              <span class="kb-count">{{ protocolado.length }}</span>
            </div>
            @for (t of protocolado; track t.id) {
              <article class="kb-card kb-card-done" draggable="true" (dragstart)="aoIniciarArraste(t)">
                <div class="kb-card-top">
                  <span class="kb-proto-cnj">{{ t.numeroProcesso }}</span>
                  <button type="button" class="kb-del" (click)="remover.emit(t.id)" title="Excluir tarefa">×</button>
                </div>
                <strong class="kb-card-title">{{ t.titulo }}</strong>
                <div class="kb-proto-rec">Recibo: <strong>{{ t.numeroProtocolo || 'Certificado' }}</strong></div>
                <div class="kb-proto-meta">{{ t.responsavel }} • Prazo: {{ t.prazoFatal }}</div>
              </article>
            }
          </section>
        </div>
        }
      </div>
    </div>
  `,
  styles: [`
    .kb-head-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.55rem; }
    .kb-view-toggle { display: inline-flex; padding: 3px; border-radius: 9px; background: #090b10; border: 1px solid rgba(255,255,255,0.12); }
    .kb-view-toggle button { padding: 5px 12px; border-radius: 6px; border: none; background: transparent; color: #94a3b8; font-size: 0.78rem; font-weight: 600; cursor: pointer; }
    .kb-view-toggle button.active { background: rgba(201,162,75,0.18); color: #e5c982; }
    .kb-btn-import { padding: 8px 14px; border-radius: 8px; background: #2563eb; border: none; color: #fff; font-size: 0.82rem; font-weight: 600; cursor: pointer; }
    .kb-create-bar { display: flex; flex-wrap: wrap; gap: 8px; margin-bottom: 18px; padding: 12px; border-radius: 10px; background: rgba(15,23,42,0.7); border: 1px solid rgba(255,255,255,0.08); }
    .kb-input { flex: 1; min-width: 170px; padding: 8px 12px; border-radius: 6px; background: #0f172a; border: 1px solid rgba(255,255,255,0.16); color: #f8fafc; font-size: 0.84rem; }
    .kb-input-wide { flex: 2; min-width: 240px; }
    .kb-input-date { flex: 0 0 auto; min-width: 150px; }
    .kb-input-proto { width: 100%; box-sizing: border-box; margin-bottom: 8px; padding: 6px 8px; font-size: 0.76rem; }
    .kb-btn-add { padding: 8px 16px; border-radius: 6px; background: #10b981; border: none; color: #052e16; font-weight: 700; font-size: 0.84rem; cursor: pointer; }
    .kb-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(250px, 1fr)); gap: 14px; }
    .kb-col { background: rgba(15,23,42,0.75); border: 1px solid rgba(255,255,255,0.12); border-radius: 12px; padding: 12px; transition: border-color 0.15s ease, background 0.15s ease; }
    .kb-col.drop-over { border-color: #c9a24b; background: rgba(201,162,75,0.08); }
    .kb-card[draggable="true"] { cursor: grab; }
    .kb-col-red { border-color: rgba(239,68,68,0.35); color: #fca5a5; }
    .kb-col-blue { border-color: rgba(59,130,246,0.35); color: #93c5fd; }
    .kb-col-gold { border-color: rgba(201,162,75,0.35); color: #e5c982; }
    .kb-col-green { border-color: rgba(16,185,129,0.35); color: #6ee7b7; }
    .kb-col-head { display: flex; justify-content: space-between; align-items: center; margin-bottom: 12px; padding-bottom: 8px; border-bottom: 1px solid rgba(255,255,255,0.08); font-size: 0.86rem; }
    .kb-count { padding: 2px 8px; border-radius: 99px; background: rgba(255,255,255,0.08); font-size: 0.76rem; font-weight: 700; }
    .kb-card { background: rgba(30,41,59,0.85); border: 1px solid rgba(255,255,255,0.1); border-radius: 10px; padding: 12px; margin-bottom: 10px; color: #f8fafc; }
    .kb-card-done { background: rgba(6,78,59,0.25); border-color: rgba(16,185,129,0.35); }
    .kb-card-top { display: flex; justify-content: space-between; font-size: 0.74rem; color: #93c5fd; margin-bottom: 4px; }
    .kb-proto-cnj { color: #6ee7b7; }
    .kb-del { background: none; border: none; color: #94a3b8; cursor: pointer; padding: 0; }
    .kb-card-title { display: block; color: #f8fafc; font-size: 0.86rem; margin-bottom: 6px; }
    .kb-card-desc { font-size: 0.78rem; color: #cbd5e1; margin: 0 0 8px; }
    .kb-card-meta { font-size: 0.75rem; color: #e5c982; margin-bottom: 8px; }
    .kb-proto-rec { font-size: 0.76rem; color: #a7f3d0; margin-bottom: 4px; }
    .kb-proto-meta { font-size: 0.74rem; color: #94a3b8; }
    .kb-card-actions { display: flex; gap: 6px; }
    .kb-move { flex: 1; width: 100%; padding: 6px; border-radius: 6px; font-size: 0.78rem; font-weight: 600; cursor: pointer; border: 1px solid transparent; }
    .kb-move-blue { background: rgba(59,130,246,0.22); border-color: rgba(59,130,246,0.45); color: #93c5fd; }
    .kb-move-gold { background: rgba(201,162,75,0.2); border-color: rgba(201,162,75,0.45); color: #e5c982; }
    .kb-move-green { background: rgba(16,185,129,0.24); border-color: rgba(16,185,129,0.5); color: #6ee7b7; font-weight: 700; }
    .kb-move-back { padding: 6px 10px; border-radius: 6px; background: rgba(255,255,255,0.06); border: 1px solid rgba(255,255,255,0.12); color: #cbd5e1; font-size: 0.76rem; cursor: pointer; }
  `]
})
export class KanbanPanelComponent {
  @Input({ required: true }) nomeEscritorio = '';
  @Input({ required: true }) tenantId = '';
  @Input() novaTitulo = '';
  @Input() novaResponsavel = '';
  @Input() novaPrazoIso = '';
  @Input() intimacao: TarefaProcessual[] = [];
  @Input() elaboracao: TarefaProcessual[] = [];
  @Input() revisao: TarefaProcessual[] = [];
  @Input() protocolado: TarefaProcessual[] = [];
  @Input() protocolos: Record<string, string> = {};

  @Output() importarPrazo = new EventEmitter<void>();
  @Output() novaTituloChange = new EventEmitter<string>();
  @Output() novaResponsavelChange = new EventEmitter<string>();
  @Output() novaPrazoIsoChange = new EventEmitter<string>();
  @Output() criarManual = new EventEmitter<void>();
  @Output() remover = new EventEmitter<string>();
  @Output() mover = new EventEmitter<{ tarefa: TarefaProcessual; coluna: StatusTarefaColuna }>();
  @Output() protocoloChange = new EventEmitter<{ tarefaId: string; valor: string }>();

  visao: 'quadro' | 'agenda' = 'quadro';
  tarefaArrastada: TarefaProcessual | null = null;
  colunaHover: StatusTarefaColuna | null = null;

  aoIniciarArraste(t: TarefaProcessual): void {
    this.tarefaArrastada = t;
  }

  aoArrastarSobre(event: DragEvent, col: StatusTarefaColuna): void {
    event.preventDefault();
    this.colunaHover = col;
  }

  aoSoltar(event: DragEvent, col: StatusTarefaColuna): void {
    event.preventDefault();
    this.colunaHover = null;
    if (this.tarefaArrastada && this.tarefaArrastada.coluna !== col) {
      this.mover.emit({ tarefa: this.tarefaArrastada, coluna: col });
    }
    this.tarefaArrastada = null;
  }

  todasTarefas(): TarefaProcessual[] {
    return [...this.intimacao, ...this.elaboracao, ...this.revisao, ...this.protocolado];
  }
}
