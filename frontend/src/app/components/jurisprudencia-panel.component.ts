import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

interface JulgadoOficial {
  id: string;
  tribunal: string;
  numeroProcesso: string;
  orgaoJulgador: string;
  classe: string;
  dataPublicacao?: string | null;
  ementaResumo: string;
  fonteOficial: string;
  urlOficial?: string | null;
}

interface ResultadoBuscaJurisprudencia {
  termo: string;
  tribunal?: string | null;
  totalEncontrado: number;
  itens: JulgadoOficial[];
  fonteConsultada: string;
  aviso?: string | null;
}

@Component({
  selector: 'app-jurisprudencia-panel',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="jur-shell">
      <div class="jur-header">
        <div>
          <h2>Jurisprudência & Publicações Oficiais (DJEN / CNJ)</h2>
          <p class="jur-sub">Pesquisa direta na API oficial do CNJ. Sem dados fictícios — apenas decisões e publicações reais com link de origem.</p>
        </div>
      </div>

      <form class="jur-form" (ngSubmit)="buscar()">
        <input type="text" [(ngModel)]="termo" name="termo" placeholder="Ex.: prescrição intercorrente, dano moral, tutela de urgência..." required />
        <select [(ngModel)]="fonte" name="fonte" (ngModelChange)="aoMudarFonte($event)">
          <option value="DJEN">Fonte: DJEN (CNJ)</option>
          <option value="STJ">Fonte: STJ Oficial</option>
        </select>
        <select [(ngModel)]="tribunal" name="tribunal" [disabled]="fonte === 'STJ'">
          <option value="">Todos os tribunais</option>
          <option value="STJ">STJ</option>
          <option value="TJSP">TJSP</option>
          <option value="TJRJ">TJRJ</option>
          <option value="TRF2">TRF2</option>
          <option value="TRF3">TRF3</option>
          <option value="TRT1">TRT1</option>
        </select>
        <button type="submit" class="btn-solid" [disabled]="carregando()">{{ carregando() ? 'Consultando...' : 'Buscar no CNJ' }}</button>
      </form>

      @if (erro()) {
        <div class="jur-warn">{{ erro() }}</div>
      }

      @if (resultado(); as r) {
        @if (r.aviso) {
          <div class="jur-warn">{{ r.aviso }}</div>
        }
        <div class="jur-meta">
          <span>Fonte: <strong>{{ r.fonteConsultada }}</strong></span>
          <span class="lex-tabular">{{ r.totalEncontrado }} resultado(s)</span>
        </div>

        <div class="jur-list">
          @for (item of r.itens; track item.id) {
            <article class="jur-card">
              <div class="jur-card-top">
                <span class="jur-trib">{{ item.tribunal }}</span>
                <span class="jur-classe">{{ item.classe }}</span>
                @if (item.dataPublicacao) {
                  <span class="jur-date lex-tabular">{{ item.dataPublicacao | date:'dd/MM/yyyy' }}</span>
                }
              </div>
              <div class="jur-proc lex-tabular">{{ item.numeroProcesso }} · {{ item.orgaoJulgador }}</div>
              <p class="jur-ementa">{{ item.ementaResumo }}</p>
              @if (item.urlOficial) {
                <a class="jur-link" [href]="item.urlOficial" target="_blank" rel="noopener">Ver publicação oficial ↗</a>
              }
            </article>
          } @empty {
            @if (!r.aviso) {
              <p class="jur-empty">Nenhuma publicação encontrada para os filtros informados.</p>
            }
          }
        </div>
      }
    </div>
  `,
  styles: [`
    .jur-shell { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.25rem; background: #0f131c; border: 1px solid rgba(255,255,255,0.08); border-radius: 12px; }
    .jur-header h2 { margin: 0; font-size: 1.08rem; color: #f1f5f9; }
    .jur-sub { margin: 0.2rem 0 0; font-size: 0.8rem; color: #94a3b8; }
    .jur-form { display: flex; gap: 0.5rem; flex-wrap: wrap; }
    input { flex: 1; min-width: 220px; padding: 0.55rem 0.75rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.12); background: #090b10; color: #f1f5f9; font-size: 0.82rem; }
    select { padding: 0.55rem 0.7rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.12); background: #090b10; color: #e2e8f0; font-size: 0.82rem; }
    .btn-solid { padding: 0.55rem 1rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.14); background: #2563eb; color: #fff; font-weight: 600; font-size: 0.82rem; cursor: pointer; white-space: nowrap; }
    .btn-solid:disabled { opacity: 0.65; cursor: not-allowed; }
    .jur-warn { padding: 0.65rem 0.85rem; border-radius: 8px; background: rgba(201,162,75,0.1); border: 1px solid rgba(201,162,75,0.35); color: #e5c982; font-size: 0.8rem; }
    .jur-meta { display: flex; justify-content: space-between; font-size: 0.74rem; color: #94a3b8; flex-wrap: wrap; gap: 0.5rem; }
    .jur-list { display: flex; flex-direction: column; gap: 0.6rem; }
    .jur-card { padding: 0.9rem; border-radius: 9px; background: #0c0f16; border: 1px solid rgba(255,255,255,0.08); display: flex; flex-direction: column; gap: 0.38rem; }
    .jur-card-top { display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
    .jur-trib { font-size: 0.7rem; font-weight: 700; padding: 0.14rem 0.48rem; border-radius: 5px; background: rgba(201,162,75,0.14); color: #c9a24b; border: 1px solid rgba(201,162,75,0.32); }
    .jur-classe { font-size: 0.76rem; color: #e2e8f0; font-weight: 600; }
    .jur-date { margin-left: auto; font-size: 0.72rem; color: #94a3b8; }
    .jur-proc { font-size: 0.74rem; color: #94a3b8; }
    .jur-ementa { margin: 0.15rem 0 0; font-size: 0.82rem; line-height: 1.45; color: #cbd5e1; }
    .jur-link { align-self: flex-start; font-size: 0.76rem; color: #60a5fa; text-decoration: none; margin-top: 0.15rem; }
    .jur-link:hover { text-decoration: underline; }
    .jur-empty { margin: 0; font-size: 0.8rem; color: #64748b; }
  `]
})
export class JurisprudenciaPanelComponent {
  private readonly http = inject(HttpClient);
  private readonly baseUrl =
    typeof window !== 'undefined' && window.location.hostname === 'localhost'
      ? 'http://localhost:5000/api'
      : 'https://legal-process-monitor-api.onrender.com/api';

  termo = '';
  fonte: 'DJEN' | 'STJ' = 'STJ';
  tribunal = 'STJ';

  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);
  readonly resultado = signal<ResultadoBuscaJurisprudencia | null>(null);

  aoMudarFonte(novaFonte: 'DJEN' | 'STJ'): void {
    if (novaFonte === 'STJ') {
      this.tribunal = 'STJ';
    }
  }

  buscar(): void {
    const q = this.termo.trim();
    if (q.length < 3) {
      this.erro.set('Digite ao menos 3 caracteres para pesquisar.');
      return;
    }

    this.carregando.set(true);
    this.erro.set(null);

    const params = new URLSearchParams({ termo: q, limite: '10', fonte: this.fonte });
    if (this.tribunal) params.set('tribunal', this.tribunal);

    this.http.get<ResultadoBuscaJurisprudencia>(`${this.baseUrl}/jurisprudencia/buscar?${params.toString()}`).subscribe({
      next: res => {
        this.resultado.set(res);
        this.carregando.set(false);
      },
      error: err => {
        this.erro.set(err?.error?.detail || 'Não foi possível consultar a API oficial.');
        this.carregando.set(false);
      }
    });
  }
}
