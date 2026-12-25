import { Component, EventEmitter, Input, Output, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ItemRadarDjen } from '../models/processo.model';
import { WatchlistDrawerItem } from './watchlist-drawer.component';

@Component({
  selector: 'app-inbox-triagem-panel',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="inb-wrap">
      <section class="inb-card">
        <div class="inb-head">
          <div>
            <h2>Triagem de Publicações DJEN</h2>
            <p class="inb-sub">Centralize intimações por OAB, filtre o que falta tratar e converta direto em prazo no Kanban.</p>
          </div>
          <div class="inb-actions">
            <div class="inb-pills">
              <button type="button" [class.active]="filtro() === 'todas'" (click)="filtro.set('todas')">Todas ({{ itensRadar.length }})</button>
              <button type="button" [class.active]="filtro() === 'pendentes'" (click)="filtro.set('pendentes')">A tratar ({{ totalPendentes() }})</button>
              <button type="button" [class.active]="filtro() === 'convertidas'" (click)="filtro.set('convertidas')">No Kanban</button>
            </div>
            <button type="button" class="inb-btn-sync" (click)="sincronizar.emit()" [disabled]="sincronizando">
              {{ sincronizando ? 'Varrendo...' : 'Varrer DJEN Agora' }}
            </button>
          </div>
        </div>

        @if (diagnostico) {
          <div class="inb-diag">{{ diagnostico }}</div>
        }

        <div class="inb-list">
          @for (item of itensFiltrados(); track item.id) {
            <article class="inb-item" [class.done]="item.convertidaEmTarefa">
              <div class="inb-item-top">
                <span class="inb-badge">{{ item.tribunal }} • OAB {{ item.oabOrigem }}</span>
                <span class="inb-date">{{ item.dataDisponibilizacao | date:'dd/MM/yyyy' }}</span>
              </div>
              <strong class="inb-cnj">{{ item.numeroProcesso }}</strong>
              <span class="inb-tipo">{{ item.tipoComunicacao }}</span>
              <p class="inb-text">{{ item.teorResumo }}</p>
              <div class="inb-item-actions">
                <button type="button" class="inb-btn-kanban" (click)="converterEmTarefa.emit(item)">
                  {{ item.convertidaEmTarefa ? 'Já no Kanban (Recriar)' : 'Converter em Prazo' }}
                </button>
                <a class="inb-link" [href]="item.linkInteiroTeor" target="_blank" rel="noopener">Certidão Oficial ↗</a>
              </div>
            </article>
          } @empty {
            <p class="inb-empty">Nenhuma publicação neste filtro.</p>
          }
        </div>
      </section>

      <aside class="inb-card">
        <div class="inb-head">
          <div>
            <h3>Processos Monitorados (Watchlist)</h3>
            <p class="inb-sub">{{ watchlist.length }} processo(s) fixados neste escritório.</p>
          </div>
        </div>
        <div class="inb-list">
          @for (w of watchlist; track w.numeroCnjLimpo) {
            <button type="button" class="inb-watch" (click)="abrirWatchlist.emit(w)">
              <span class="inb-badge">{{ w.tribunal }}</span>
              <strong class="inb-cnj">{{ w.numeroCnjFormatado }}</strong>
              <small>{{ w.ultimoAndamentoTitulo || w.classe || 'Processo monitorado' }}</small>
            </button>
          } @empty {
            <p class="inb-empty">Nenhum processo fixado na Watchlist ainda.</p>
          }
        </div>
      </aside>
    </div>
  `,
  styles: [`
    .inb-wrap { display: grid; grid-template-columns: minmax(0, 1.8fr) minmax(260px, 1fr); gap: 1rem; margin-bottom: 1rem; }
    @media (max-width: 960px) { .inb-wrap { grid-template-columns: 1fr; } }
    .inb-card { background: #0f131c; border: 1px solid rgba(255,255,255,0.08); border-radius: 12px; padding: 1.15rem; display: flex; flex-direction: column; gap: 0.85rem; }
    .inb-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
    .inb-head h2, .inb-head h3 { margin: 0; color: #f1f5f9; font-size: 1.02rem; }
    .inb-sub { margin: 0.2rem 0 0; font-size: 0.78rem; color: #94a3b8; }
    .inb-actions { display: flex; gap: 0.5rem; flex-wrap: wrap; align-items: center; }
    .inb-pills { display: inline-flex; gap: 0.3rem; }
    .inb-pills button { padding: 0.32rem 0.65rem; border-radius: 7px; border: 1px solid rgba(255,255,255,0.12); background: #090b10; color: #94a3b8; font-size: 0.74rem; cursor: pointer; }
    .inb-pills button.active { border-color: rgba(201,162,75,0.55); color: #e5c982; background: rgba(201,162,75,0.12); }
    .inb-btn-sync { padding: 0.38rem 0.8rem; border-radius: 7px; border: none; background: #059669; color: #fff; font-size: 0.76rem; font-weight: 700; cursor: pointer; }
    .inb-btn-sync:disabled { opacity: 0.6; cursor: not-allowed; }
    .inb-diag { padding: 0.55rem 0.75rem; border-radius: 8px; background: rgba(16,185,129,0.14); border: 1px solid rgba(16,185,129,0.35); color: #a7f3d0; font-size: 0.76rem; }
    .inb-list { display: flex; flex-direction: column; gap: 0.55rem; max-height: 460px; overflow-y: auto; }
    .inb-item { padding: 0.75rem; border-radius: 9px; background: #090b10; border: 1px solid rgba(255,255,255,0.08); display: flex; flex-direction: column; gap: 0.25rem; }
    .inb-item.done { border-color: rgba(16,185,129,0.28); opacity: 0.82; }
    .inb-item-top { display: flex; justify-content: space-between; align-items: center; gap: 0.5rem; }
    .inb-badge { font-size: 0.68rem; font-weight: 700; padding: 0.12rem 0.45rem; border-radius: 5px; background: rgba(201,162,75,0.14); color: #e5c982; }
    .inb-date { font-size: 0.72rem; color: #94a3b8; }
    .inb-cnj { font-size: 0.84rem; color: #f1f5f9; }
    .inb-tipo { font-size: 0.76rem; color: #93c5fd; font-weight: 600; }
    .inb-text { margin: 0.2rem 0; font-size: 0.78rem; color: #cbd5e1; line-height: 1.4; }
    .inb-item-actions { display: flex; gap: 0.5rem; margin-top: 0.25rem; flex-wrap: wrap; }
    .inb-btn-kanban { padding: 0.3rem 0.65rem; border-radius: 6px; border: 1px solid rgba(201,162,75,0.45); background: rgba(201,162,75,0.12); color: #e5c982; font-size: 0.74rem; font-weight: 600; cursor: pointer; }
    .inb-link { padding: 0.3rem 0.65rem; border-radius: 6px; border: 1px solid rgba(59,130,246,0.4); background: rgba(59,130,246,0.14); color: #93c5fd; font-size: 0.74rem; text-decoration: none; }
    .inb-watch { text-align: left; padding: 0.65rem; border-radius: 9px; border: 1px solid rgba(255,255,255,0.08); background: #090b10; color: #f1f5f9; display: flex; flex-direction: column; gap: 0.2rem; cursor: pointer; }
    .inb-watch:hover { border-color: rgba(201,162,75,0.45); }
    .inb-watch small { font-size: 0.72rem; color: #94a3b8; }
    .inb-empty { margin: 0; font-size: 0.78rem; color: #64748b; }
  `]
})
export class InboxTriagemPanelComponent {
  readonly filtro = signal<'todas' | 'pendentes' | 'convertidas'>('todas');
  private readonly radarSig = signal<ItemRadarDjen[]>([]);

  @Input({ required: true }) set itensRadar(value: ItemRadarDjen[]) {
    this.radarSig.set(value ?? []);
  }
  get itensRadar(): ItemRadarDjen[] {
    return this.radarSig();
  }

  @Input({ required: true }) watchlist: WatchlistDrawerItem[] = [];
  @Input() sincronizando = false;
  @Input() diagnostico: string | null = null;

  @Output() sincronizar = new EventEmitter<void>();
  @Output() converterEmTarefa = new EventEmitter<ItemRadarDjen>();
  @Output() abrirWatchlist = new EventEmitter<WatchlistDrawerItem>();

  readonly totalPendentes = computed(() => this.radarSig().filter(i => !i.convertidaEmTarefa).length);
  readonly itensFiltrados = computed(() => {
    const f = this.filtro();
    const list = this.radarSig();
    if (f === 'pendentes') return list.filter(i => !i.convertidaEmTarefa);
    if (f === 'convertidas') return list.filter(i => i.convertidaEmTarefa);
    return list;
  });
}
