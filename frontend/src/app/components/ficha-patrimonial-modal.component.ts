import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { FichaPatrimonialParte } from '../models/processo.model';

@Component({
  selector: 'app-ficha-patrimonial-modal',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="modal-backdrop animate-fade-in" (click)="fechar.emit()">
      <div class="magistrado-modal-card animate-slide-up" (click)="$event.stopPropagation()">
        <div class="modal-close-header">
          <span class="modal-badge-court">DILIGÊNCIA PATRIMONIAL & SOCIETÁRIA (QSA RECEITA FEDERAL + DIÁRIOS MUNICIPAIS)</span>
          <button class="close-btn" (click)="fechar.emit()" type="button" aria-label="Fechar">×</button>
        </div>

        <div class="fp-search">
          <input
            type="text"
            class="fp-input"
            [ngModel]="cnpjInput"
            (ngModelChange)="cnpjInputChange.emit($event)"
            placeholder="Digite qualquer CNPJ (14 dígitos) ou Razão Social..."
          />
          <button type="button" class="fp-btn" (click)="consultar.emit(cnpjInput)">Consultar CNPJ / Parte</button>
        </div>

        @if (carregando) {
          <p class="fp-loading">Consultando Quadro Societário (BrasilAPI / Receita Federal) e Diários Oficiais Municipais...</p>
        } @else if (ficha) {
          <div class="fp-summary">
            <div class="fp-summary-head">
              <div>
                <h4 class="fp-h4">{{ ficha.razaoSocial }}</h4>
                <span class="fp-meta">
                  {{ ficha.cnpjFormatado ? 'CNPJ: ' + ficha.cnpjFormatado : 'Busca textual: ' + ficha.termoConsultado }} • Fonte: {{ ficha.fonteDados }}
                </span>
              </div>
              <span class="fp-status">{{ ficha.situacaoCadastral }}</span>
            </div>

            <div class="fp-grid">
              <div>
                <strong class="fp-lbl-gold">Capital Social Declarado</strong><br>
                {{ ficha.capitalSocial | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}
              </div>
              <div>
                <strong class="fp-lbl-blue">Natureza Jurídica / Porte</strong><br>
                {{ ficha.naturezaJuridica }} ({{ ficha.porteEmpresa }})
              </div>
              <div>
                <strong class="fp-lbl-violet">Endereço p/ Citação / Penhora</strong><br>
                {{ ficha.enderecoDiligenciaCitacao }}
              </div>
            </div>

            <div class="fp-cnae"><strong>CNAE Principal:</strong> {{ ficha.atividadePrincipalCnae }}</div>
          </div>

          @if (ficha.quadroSocietario && ficha.quadroSocietario.length > 0) {
            <div class="fp-block">
              <h5 class="fp-h5">Quadro de Sócios e Administradores (QSA)</h5>
              <div class="fp-qsa-grid">
                @for (socio of ficha.quadroSocietario; track socio.nome) {
                  <div class="fp-qsa-card">
                    <strong class="fp-socio-name">{{ socio.nome }}</strong>
                    <span class="fp-socio-role">{{ socio.qualificacao }}</span>
                    @if (socio.faixaEtaria) {
                      <span class="fp-meta"> • {{ socio.faixaEtaria }}</span>
                    }
                  </div>
                }
              </div>
            </div>
          }

          @if (ficha.mencoesDiariosMunicipais && ficha.mencoesDiariosMunicipais.length > 0) {
            <div>
              <h5 class="fp-h5">Menções em Diários Oficiais Municipais</h5>
              <div class="fp-pubs">
                @for (pub of ficha.mencoesDiariosMunicipais; track pub.urlDiario) {
                  <div class="fp-pub-card">
                    <div class="fp-pub-head">
                      <strong>{{ pub.municipio }}/{{ pub.uf }}</strong>
                      <span>{{ pub.dataPublicacao }}</span>
                    </div>
                    <p class="fp-pub-text">{{ pub.excertoTexto }}</p>
                    <a class="fp-link" [href]="pub.urlDiario" target="_blank" rel="noopener">Abrir Diário Oficial ↗</a>
                  </div>
                }
              </div>
            </div>
          }
        }

        <div class="modal-footer-actions fp-footer">
          <button class="btn-close-modal" (click)="fechar.emit()" type="button">Fechar Ficha Patrimonial</button>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .fp-search { display: flex; gap: 8px; margin-bottom: 14px; }
    .fp-input { flex: 1; padding: 8px 12px; border-radius: 6px; background: #0f172a; border: 1px solid rgba(255,255,255,0.18); color: #f8fafc; font-size: 0.82rem; }
    .fp-btn { padding: 8px 16px; border-radius: 6px; background: #2563eb; border: none; color: #fff; font-weight: 700; font-size: 0.82rem; cursor: pointer; }
    .fp-loading { color: #93c5fd; font-size: 0.9rem; padding: 18px 0; margin: 0; }
    .fp-summary { padding: 14px; border-radius: 10px; background: rgba(15,23,42,0.8); border: 1px solid rgba(59,130,246,0.35); margin-bottom: 14px; }
    .fp-summary-head { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 8px; margin-bottom: 8px; }
    .fp-h4 { color: #f8fafc; margin: 0; }
    .fp-h5 { color: #f8fafc; margin: 0 0 8px; font-size: 0.86rem; }
    .fp-meta { font-size: 0.78rem; color: #94a3b8; }
    .fp-status { padding: 4px 10px; border-radius: 99px; background: rgba(16,185,129,0.2); color: #6ee7b7; font-size: 0.76rem; font-weight: 700; align-self: flex-start; }
    .fp-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 10px; font-size: 0.8rem; color: #cbd5e1; margin-top: 10px; }
    .fp-lbl-gold { color: #e5c982; }
    .fp-lbl-blue { color: #93c5fd; }
    .fp-lbl-violet { color: #c4b5fd; }
    .fp-cnae { margin-top: 10px; font-size: 0.79rem; color: #94a3b8; }
    .fp-block { margin-bottom: 14px; }
    .fp-qsa-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 8px; }
    .fp-qsa-card { padding: 8px 10px; border-radius: 8px; background: rgba(30,41,59,0.75); border: 1px solid rgba(255,255,255,0.08); font-size: 0.78rem; }
    .fp-socio-name { color: #f8fafc; display: block; }
    .fp-socio-role { color: #93c5fd; }
    .fp-pubs { display: grid; gap: 8px; }
    .fp-pub-card { padding: 10px; border-radius: 8px; background: rgba(15,23,42,0.7); border: 1px solid rgba(255,255,255,0.1); font-size: 0.78rem; }
    .fp-pub-head { display: flex; justify-content: space-between; color: #e5c982; margin-bottom: 4px; }
    .fp-pub-text { color: #cbd5e1; margin: 4px 0; }
    .fp-link { color: #60a5fa; }
    .fp-footer { margin-top: 12px; }
  `]
})
export class FichaPatrimonialModalComponent {
  @Input() cnpjInput = '';
  @Input() carregando = false;
  @Input() ficha: FichaPatrimonialParte | null = null;

  @Output() fechar = new EventEmitter<void>();
  @Output() cnpjInputChange = new EventEmitter<string>();
  @Output() consultar = new EventEmitter<string>();
}
