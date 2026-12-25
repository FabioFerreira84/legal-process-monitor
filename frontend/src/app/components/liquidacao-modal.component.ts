import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ResultadoCalculoFinanceiroProcesso } from '../models/processo.model';

@Component({
  selector: 'app-liquidacao-modal',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="modal-backdrop animate-fade-in" (click)="fechar.emit()">
      <div class="magistrado-modal-card animate-slide-up lq-modal" (click)="$event.stopPropagation()">
        <div class="modal-close-header">
          <span class="modal-badge-court">LIQUIDAÇÃO PRELIMINAR & EXPOSIÇÃO FINANCEIRA (BACEN SGS + LEI Nº 14.905/2024)</span>
          <button class="close-btn" (click)="fechar.emit()" type="button" aria-label="Fechar">×</button>
        </div>

        <div class="lq-controls">
          <div class="lq-field lq-field-val">
            <label class="lq-label">Valor Base / Histórico (R$)</label>
            <input
              type="number"
              step="0.01"
              class="lq-input lq-input-gold"
              [ngModel]="valorCustom"
              (ngModelChange)="valorCustomChange.emit($event)"
            />
          </div>
          <div class="lq-field">
            <label class="lq-label">Termo Inicial (Ajuizamento / Vencimento)</label>
            <input
              type="date"
              class="lq-input"
              [ngModel]="dataBase"
              (ngModelChange)="dataBaseChange.emit($event)"
            />
          </div>
          <button type="button" class="lq-btn-calc" (click)="recalcular.emit()">Recalcular Índices Bacen</button>
        </div>

        <div class="lq-kpis">
          <div class="lq-kpi">
            <span class="lq-kpi-lbl">Valor Histórico ({{ fin.quantidadeMeses }} meses)</span>
            <strong class="lq-kpi-val">{{ fin.valorOriginalCausa | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
          </div>
          <div class="lq-kpi lq-blue">
            <span class="lq-kpi-lbl">Corrigido IPCA (+{{ fin.ipcaAcumuladoPercentual }}%)</span>
            <strong class="lq-kpi-val">{{ fin.valorCorrigidoIpca | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
          </div>
          <div class="lq-kpi lq-gold">
            <span class="lq-kpi-lbl">Juros Taxa Legal (+{{ fin.jurosLegaisAcumuladosPercentual }}%)</span>
            <strong class="lq-kpi-val">{{ fin.valorJurosMoraLei14905 | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
          </div>
          <div class="lq-kpi lq-green">
            <span class="lq-kpi-lbl">VALOR ATUALIZADO HOJE</span>
            <strong class="lq-kpi-val lq-kpi-big">{{ fin.valorTotalAtualizado | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
          </div>
        </div>

        <div class="lq-sim">
          <h5 class="lq-sim-title">Simulador de Sucumbência (Art. 85, § 2º CPC) & Cumprimento de Sentença (Art. 523, § 1º CPC)</h5>
          <div class="lq-sim-grid">
            <div><span class="lq-muted">Honorários Mínimos (10%):</span><br><strong class="lq-violet">{{ fin.honorariosSucumbencia10Porcento | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong></div>
            <div><span class="lq-muted">Honorários Médios (15%):</span><br><strong class="lq-violet">{{ fin.honorariosSucumbencia15Porcento | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong></div>
            <div><span class="lq-muted">Honorários Máximos (20%):</span><br><strong class="lq-violet">{{ fin.honorariosSucumbencia20Porcento | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong></div>
            <div><span class="lq-red">Total c/ Multa + Hon. Art. 523:</span><br><strong class="lq-red">{{ fin.totalCondenacaoCumprimentoSentenca | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong></div>
          </div>
        </div>

        <div class="lq-table-wrap">
          <table class="lq-table">
            <thead>
              <tr>
                <th>Competência</th>
                <th>IPCA (IBGE)</th>
                <th>SELIC (Bacen)</th>
                <th>Taxa Legal (14.905)</th>
                <th>Principal Corrigido</th>
                <th>Subtotal c/ Juros</th>
              </tr>
            </thead>
            <tbody>
              @for (m of fin.memoriaCalculoMensal; track m.competenciaMesAno) {
                <tr>
                  <td class="lq-bold">{{ m.competenciaMesAno }}</td>
                  <td>{{ m.taxaIpcaPercentual }}%</td>
                  <td>{{ m.taxaSelicPercentual }}%</td>
                  <td class="lq-text-gold">+{{ m.taxaJurosLegalAplicadaPercentual }}%</td>
                  <td>{{ m.valorCorrigidoParcial | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                  <td class="lq-text-green">{{ m.subtotalMes | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>

        <div class="lq-source">
          <strong>Base Normativa & Fonte Oficial:</strong> {{ fin.regimeJuridicoAplicado }} • {{ fin.fonteIndices }}
        </div>

        <div class="modal-footer-actions">
          <button class="btn-close-modal" (click)="fechar.emit()" type="button">Fechar Memória de Cálculo</button>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .lq-modal { max-width: 880px; }
    .lq-controls { display: flex; flex-wrap: wrap; gap: 10px; align-items: flex-end; margin-bottom: 14px; padding: 12px; border-radius: 10px; background: rgba(15,23,42,0.75); border: 1px solid rgba(255,255,255,0.1); }
    .lq-field { flex: 1; min-width: 160px; }
    .lq-field-val { min-width: 180px; }
    .lq-label { display: block; font-size: 0.74rem; color: #94a3b8; margin-bottom: 4px; }
    .lq-input { width: 100%; box-sizing: border-box; padding: 7px 10px; border-radius: 6px; background: #0f172a; border: 1px solid rgba(255,255,255,0.18); color: #f8fafc; font-size: 0.84rem; }
    .lq-input-gold { color: #e5c982; font-weight: 700; }
    .lq-btn-calc { padding: 8px 16px; border-radius: 6px; background: #c9a24b; border: none; color: #090b10; font-weight: 800; font-size: 0.82rem; cursor: pointer; }
    .lq-kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 10px; margin-bottom: 14px; }
    .lq-kpi { padding: 12px; border-radius: 10px; background: rgba(15,23,42,0.8); border: 1px solid rgba(255,255,255,0.1); }
    .lq-blue { border-color: rgba(59,130,246,0.35); color: #93c5fd; }
    .lq-gold { border-color: rgba(201,162,75,0.4); color: #e5c982; }
    .lq-green { background: rgba(6,78,59,0.32); border-color: rgba(16,185,129,0.5); color: #6ee7b7; }
    .lq-kpi-lbl { font-size: 0.73rem; }
    .lq-kpi-val { display: block; font-size: 1.05rem; margin-top: 4px; color: inherit; }
    .lq-kpi-big { font-size: 1.15rem; }
    .lq-sim { padding: 12px; border-radius: 10px; background: rgba(30,41,59,0.75); border: 1px solid rgba(139,92,246,0.35); margin-bottom: 14px; }
    .lq-sim-title { color: #f8fafc; margin: 0 0 8px; font-size: 0.86rem; }
    .lq-sim-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 10px; font-size: 0.8rem; }
    .lq-muted { color: #94a3b8; }
    .lq-violet { color: #c4b5fd; }
    .lq-red { color: #fca5a5; }
    .lq-table-wrap { max-height: 220px; overflow-y: auto; border-radius: 8px; border: 1px solid rgba(255,255,255,0.1); margin-bottom: 10px; }
    .lq-table { width: 100%; border-collapse: collapse; font-size: 0.76rem; color: #cbd5e1; }
    .lq-table thead tr { background: #0f172a; color: #93c5fd; text-align: left; }
    .lq-table th { padding: 8px; }
    .lq-table tbody tr { border-top: 1px solid rgba(255,255,255,0.06); }
    .lq-table td { padding: 6px 8px; }
    .lq-bold { font-weight: 600; }
    .lq-text-gold { color: #e5c982; }
    .lq-text-green { color: #6ee7b7; font-weight: 700; }
    .lq-source { font-size: 0.73rem; color: #94a3b8; margin-bottom: 10px; }
  `]
})
export class LiquidacaoModalComponent {
  @Input({ required: true }) fin!: ResultadoCalculoFinanceiroProcesso;
  @Input() valorCustom = 0;
  @Input() dataBase = '';

  @Output() fechar = new EventEmitter<void>();
  @Output() valorCustomChange = new EventEmitter<number>();
  @Output() dataBaseChange = new EventEmitter<string>();
  @Output() recalcular = new EventEmitter<void>();
}
