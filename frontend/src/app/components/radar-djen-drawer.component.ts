import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ItemRadarDjen } from '../models/processo.model';

@Component({
  selector: 'app-radar-djen-drawer',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="watchlist-backdrop animate-fade-in" (click)="fechar.emit()">
      <div class="watchlist-drawer animate-slide-left radar-drawer" (click)="$event.stopPropagation()">
        <div class="drawer-header">
          <div class="drawer-title-group">
            <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true">
              <circle cx="12" cy="12" r="2" />
              <path d="M16.24 7.76a6 6 0 0 1 0 8.49m-8.48-.01a6 6 0 0 1 0-8.49m11.31-2.82a10 10 0 0 1 0 14.14m-14.14 0a10 10 0 0 1 0-14.14" />
            </svg>
            <div>
              <h4>Radar Proativo DJEN • {{ nomeEscritorio }}</h4>
              <span class="sub">Intimações por OAB ({{ oabMonitorada }}) • ComunicaAPI CNJ</span>
            </div>
          </div>
          <button class="close-drawer-btn" (click)="fechar.emit()" type="button" aria-label="Fechar radar">×</button>
        </div>

        <div class="drawer-body">
          <div class="radar-actions">
            <button
              type="button"
              class="radar-btn-sync"
              (click)="sincronizar.emit()"
              [disabled]="sincronizando"
            >
              {{ sincronizando ? 'Varrendo DJEN/CNJ e disparando alertas...' : 'Varrer DJEN Agora & Disparar Alertas' }}
            </button>
            <button type="button" class="radar-btn-webhook" (click)="configurarWebhook.emit()">
              Webhook
            </button>
          </div>

          @if (diagnostico) {
            <div class="radar-diagnostico">{{ diagnostico }}</div>
          }

          @if (itens.length === 0) {
            <div class="empty-watchlist">
              <p>Nenhuma publicação do DJEN armazenada para este escritório.</p>
              <small>Clique em <strong>Varrer DJEN Agora</strong> para buscar as comunicações da OAB {{ oabMonitorada }}.</small>
            </div>
          } @else {
            <div class="watchlist-items-list">
              @for (item of itens; track item.id) {
                <div class="watchlist-item-card radar-card">
                  <div class="item-top">
                    <span class="badge-tribunal">{{ item.tribunal }} • OAB {{ item.oabOrigem }}</span>
                    <span class="item-time">DJEN {{ item.dataDisponibilizacao | date:'dd/MM/yyyy' }}</span>
                  </div>
                  <strong class="item-cnj">{{ item.numeroProcesso }}</strong>
                  <span class="item-classe radar-tipo">{{ item.tipoComunicacao }}</span>
                  <p class="radar-resumo">{{ item.teorResumo }}</p>
                  <div class="radar-item-actions">
                    <button type="button" class="radar-btn-kanban" (click)="converterEmTarefa.emit(item)">
                      {{ item.convertidaEmTarefa ? 'Já no Kanban (Recriar)' : 'Converter em Prazo no Kanban' }}
                    </button>
                    <a class="radar-link-certidao" [href]="item.linkInteiroTeor" target="_blank" rel="noopener">
                      Certidão ↗
                    </a>
                  </div>
                </div>
              }
            </div>
          }
        </div>
      </div>
    </div>
  `,
  styles: [`
    .radar-drawer { max-width: 480px; width: 100%; }
    .radar-actions { margin-bottom: 14px; display: flex; gap: 8px; }
    .radar-btn-sync { flex: 1; padding: 9px 12px; border-radius: 8px; background: #059669; border: none; color: #fff; font-weight: 700; font-size: 0.82rem; cursor: pointer; }
    .radar-btn-sync:disabled { opacity: 0.65; cursor: not-allowed; }
    .radar-btn-webhook { padding: 9px 12px; border-radius: 8px; background: rgba(99,102,241,0.16); border: 1px solid rgba(99,102,241,0.42); color: #c7d2fe; font-size: 0.8rem; cursor: pointer; }
    .radar-diagnostico { margin-bottom: 12px; padding: 10px; border-radius: 8px; background: rgba(16,185,129,0.14); border: 1px solid rgba(16,185,129,0.35); color: #a7f3d0; font-size: 0.78rem; }
    .radar-card { cursor: default; }
    .radar-tipo { color: #e5c982; font-weight: 600; }
    .radar-resumo { font-size: 0.78rem; color: #cbd5e1; margin: 6px 0; }
    .radar-item-actions { display: flex; gap: 8px; margin-top: 8px; }
    .radar-btn-kanban { flex: 1; padding: 6px 10px; border-radius: 6px; background: rgba(139,92,246,0.22); border: 1px solid rgba(139,92,246,0.48); color: #ddd6fe; font-size: 0.76rem; font-weight: 600; cursor: pointer; }
    .radar-link-certidao { padding: 6px 10px; border-radius: 6px; background: rgba(59,130,246,0.16); border: 1px solid rgba(59,130,246,0.4); color: #93c5fd; font-size: 0.76rem; text-decoration: none; }
  `]
})
export class RadarDjenDrawerComponent {
  @Input({ required: true }) nomeEscritorio = '';
  @Input({ required: true }) oabMonitorada = '';
  @Input({ required: true }) itens: ItemRadarDjen[] = [];
  @Input() sincronizando = false;
  @Input() diagnostico: string | null = null;

  @Output() fechar = new EventEmitter<void>();
  @Output() sincronizar = new EventEmitter<void>();
  @Output() configurarWebhook = new EventEmitter<void>();
  @Output() converterEmTarefa = new EventEmitter<ItemRadarDjen>();
}
