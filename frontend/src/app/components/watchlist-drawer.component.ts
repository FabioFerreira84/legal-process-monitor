import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';

export interface WatchlistDrawerItem {
  numeroCnjFormatado: string;
  numeroCnjLimpo: string;
  tribunal: string;
  classe?: string;
  ultimoAndamentoTitulo?: string;
  dataSalvo: string;
}

@Component({
  selector: 'app-watchlist-drawer',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="watchlist-backdrop animate-fade-in" (click)="fechar.emit()">
      <div class="watchlist-drawer animate-slide-left" (click)="$event.stopPropagation()">
        <div class="drawer-header">
          <div class="drawer-title-group">
            <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true">
              <path d="M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2" />
              <rect x="9" y="3" width="6" height="4" rx="1" />
            </svg>
            <div>
              <h4>Watchlist Forense</h4>
              <span class="sub">Processos monitorados em tempo real</span>
            </div>
          </div>
          <button class="close-drawer-btn" (click)="fechar.emit()" type="button" aria-label="Fechar watchlist">×</button>
        </div>

        <div class="drawer-body">
          @if (itens.length === 0) {
            <div class="empty-watchlist">
              <p>Nenhum processo salvo na watchlist ainda.</p>
              <small>Clique em <strong>+ Fixar na Watchlist</strong> em qualquer processo para acompanhar novas movimentações.</small>
            </div>
          } @else {
            <div class="watchlist-items-list">
              @for (item of itens; track item.numeroCnjLimpo) {
                <div class="watchlist-item-card" (click)="selecionar.emit(item)">
                  <div class="item-top">
                    <span class="badge-tribunal">{{ item.tribunal }}</span>
                    <span class="item-time">Salvo em {{ item.dataSalvo | date:'dd/MM' }}</span>
                  </div>
                  <strong class="item-cnj">{{ item.numeroCnjFormatado }}</strong>
                  <span class="item-classe">{{ item.classe || 'Processo Judicial' }}</span>
                  @if (item.ultimoAndamentoTitulo) {
                    <div class="item-last-mov">
                      <span class="dot-mov"></span>
                      <span>{{ item.ultimoAndamentoTitulo }}</span>
                    </div>
                  }
                </div>
              }
            </div>
          }
        </div>
      </div>
    </div>
  `
})
export class WatchlistDrawerComponent {
  @Input({ required: true }) itens: WatchlistDrawerItem[] = [];
  @Output() fechar = new EventEmitter<void>();
  @Output() selecionar = new EventEmitter<WatchlistDrawerItem>();
}
