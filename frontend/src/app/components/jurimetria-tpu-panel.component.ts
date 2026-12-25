import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

interface MetricaDuracaoGrupo {
  grupo: string;
  totalProcessosAmostra: number;
  mediaDias: number;
  medianaDias: number;
  minDias: number;
  maxDias: number;
}

interface AlertaProcessoParado {
  numeroCnjFormatado: string;
  tribunal: string;
  orgaoJulgador?: string | null;
  classe?: string | null;
  diasSemMovimentacao: number;
}

interface RelatorioJurimetriaDuracao {
  totalProcessosAnalisados: number;
  totalComDuracaoMensuravel: number;
  mediaGeralDias?: number | null;
  medianaGeralDias?: number | null;
  porTribunal: MetricaDuracaoGrupo[];
  porClasse: MetricaDuracaoGrupo[];
  porOrgaoJulgador?: MetricaDuracaoGrupo[] | null;
  processosParados?: AlertaProcessoParado[] | null;
  metodologia: string;
  avisoAmostra?: string | null;
}

interface ItemTabelaTpu {
  codigo: number;
  tipo: number;
  tipoNome: string;
  nome: string;
  codigoPai?: number | null;
}

interface ResultadoBuscaTpu {
  termo?: string | null;
  tipo?: number | null;
  totalEncontrado: number;
  itens: ItemTabelaTpu[];
  fonteOficial: string;
}

@Component({
  selector: 'app-jurimetria-tpu-panel',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="jt-grid">
      <section class="jt-card">
        <div class="jt-head">
          <div>
            <h2>Jurimetria de Duração (Acervo Real)</h2>
            <p class="jt-sub">Dias corridos entre distribuição e marco final TPU/CNJ — sem projeção fictícia.</p>
          </div>
          <div class="jt-actions">
            <select [(ngModel)]="filtroTribunal" name="filtroTribunal" (ngModelChange)="carregarJurimetria()">
              <option value="">Todos os tribunais</option>
              <option value="TJSP">TJSP</option>
              <option value="TJRJ">TJRJ</option>
              <option value="TRF2">TRF2</option>
              <option value="TRF3">TRF3</option>
              <option value="STJ">STJ</option>
            </select>
            <select [(ngModel)]="diasParado" name="diasParado" (ngModelChange)="carregarJurimetria()" title="Limite para alerta de processo parado">
              <option [ngValue]="30">Parado ≥ 30d</option>
              <option [ngValue]="60">Parado ≥ 60d</option>
              <option [ngValue]="90">Parado ≥ 90d</option>
              <option [ngValue]="180">Parado ≥ 180d</option>
            </select>
            <button type="button" class="btn-ghost" (click)="carregarJurimetria()" [disabled]="carregandoJur()">
              {{ carregandoJur() ? 'Atualizando...' : 'Atualizar' }}
            </button>
          </div>
        </div>

        @if (jurimetria(); as j) {
          <div class="jt-kpis">
            <div class="jt-kpi">
              <span class="jt-kpi-label">Amostra (N)</span>
              <strong class="lex-tabular">{{ j.totalComDuracaoMensuravel }}</strong>
            </div>
            <div class="jt-kpi">
              <span class="jt-kpi-label">Média geral</span>
              <strong class="lex-tabular">{{ j.mediaGeralDias !== null && j.mediaGeralDias !== undefined ? (j.mediaGeralDias + ' dias') : '—' }}</strong>
            </div>
            <div class="jt-kpi">
              <span class="jt-kpi-label">Mediana</span>
              <strong class="lex-tabular">{{ j.medianaGeralDias !== null && j.medianaGeralDias !== undefined ? (j.medianaGeralDias + ' dias') : '—' }}</strong>
            </div>
            <div class="jt-kpi">
              <span class="jt-kpi-label">Autos lidos</span>
              <strong class="lex-tabular">{{ j.totalProcessosAnalisados }}</strong>
            </div>
          </div>

          @if (j.avisoAmostra) {
            <div class="jt-warn">{{ j.avisoAmostra }}</div>
          }

          @if (j.porTribunal.length > 0) {
            <div class="jt-table-wrap">
              <table class="jt-table">
                <thead>
                  <tr>
                    <th>Tribunal</th>
                    <th class="num">N</th>
                    <th class="num">Média (d)</th>
                    <th class="num">Mediana (d)</th>
                    <th class="num">Mín–Máx (d)</th>
                  </tr>
                </thead>
                <tbody>
                  @for (g of j.porTribunal; track g.grupo) {
                    <tr>
                      <td><span class="jt-badge">{{ g.grupo }}</span></td>
                      <td class="num lex-tabular">{{ g.totalProcessosAmostra }}</td>
                      <td class="num lex-tabular">{{ g.mediaDias }}</td>
                      <td class="num lex-tabular">{{ g.medianaDias }}</td>
                      <td class="num lex-tabular">{{ g.minDias }}–{{ g.maxDias }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
          @if (j.porOrgaoJulgador && j.porOrgaoJulgador.length > 0) {
            <div class="jt-subblock">
              <h3 class="jt-mini-title">Gargalos por Vara / Câmara</h3>
              <div class="jt-table-wrap">
                <table class="jt-table">
                  <thead>
                    <tr>
                      <th>Órgão Julgador</th>
                      <th class="num">N</th>
                      <th class="num">Média (d)</th>
                      <th class="num">Mediana (d)</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (o of j.porOrgaoJulgador; track o.grupo) {
                      <tr>
                        <td>{{ o.grupo }}</td>
                        <td class="num lex-tabular">{{ o.totalProcessosAmostra }}</td>
                        <td class="num lex-tabular">{{ o.mediaDias }}</td>
                        <td class="num lex-tabular">{{ o.medianaDias }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            </div>
          }

          @if (j.processosParados && j.processosParados.length > 0) {
            <div class="jt-subblock">
              <h3 class="jt-mini-title">Alerta: Processos Parados (≥ {{ diasParado }} dias)</h3>
              <div class="jt-stalled-list">
                @for (p of j.processosParados; track p.numeroCnjFormatado) {
                  <div class="jt-stalled-row">
                    <span class="jt-badge">{{ p.tribunal }}</span>
                    <strong class="lex-tabular">{{ p.numeroCnjFormatado }}</strong>
                    <span class="jt-stalled-org">{{ p.orgaoJulgador || p.classe || '—' }}</span>
                    <span class="jt-stalled-days lex-tabular">{{ p.diasSemMovimentacao }}d sem mov.</span>
                  </div>
                }
              </div>
            </div>
          }

          <p class="jt-method">{{ j.metodologia }}</p>
        } @else if (erroJur()) {
          <div class="jt-warn">{{ erroJur() }}</div>
        }
      </section>

      <section class="jt-card">
        <div class="jt-head">
          <div>
            <h2>Catálogo TPU / CNJ</h2>
            <p class="jt-sub">Classes, assuntos e movimentos oficiais — busca por código ou termo sem acento.</p>
          </div>
        </div>

        <form class="jt-form" (ngSubmit)="buscarTpu()">
          <input type="text" [(ngModel)]="termoTpu" name="termoTpu" placeholder="Ex.: 202, agravo, dano moral, 848..." />
          <select [(ngModel)]="tipoTpu" name="tipoTpu">
            <option value="">Todos</option>
            <option value="Classe">Classe</option>
            <option value="Assunto">Assunto</option>
            <option value="Movimento">Movimento</option>
          </select>
          <button type="submit" class="btn-solid" [disabled]="carregandoTpu()">
            {{ carregandoTpu() ? 'Buscando...' : 'Consultar' }}
          </button>
        </form>

        @if (erroTpu()) {
          <div class="jt-warn">{{ erroTpu() }}</div>
        }

        @if (resultadoTpu(); as t) {
          <div class="jt-tpu-list">
            @for (item of t.itens; track item.tipo + '-' + item.codigo) {
              <div class="jt-tpu-row">
                <span class="jt-code lex-tabular">{{ item.codigo }}</span>
                <span class="jt-name">{{ item.nome }}</span>
                <span class="jt-kind">{{ item.tipoNome }}</span>
              </div>
            } @empty {
              <p class="jt-empty">Nenhum código TPU encontrado para esse filtro.</p>
            }
          </div>
        }
      </section>
    </div>
  `,
  styles: [`
    .jt-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 1rem; }
    .jt-card { display: flex; flex-direction: column; gap: 0.85rem; padding: 1.2rem; background: #0f131c; border: 1px solid rgba(255,255,255,0.08); border-radius: 12px; }
    .jt-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
    .jt-head h2 { margin: 0; font-size: 1.02rem; color: #f1f5f9; }
    .jt-sub { margin: 0.2rem 0 0; font-size: 0.78rem; color: #94a3b8; }
    .jt-actions, .jt-form { display: flex; gap: 0.45rem; flex-wrap: wrap; }
    input { flex: 1; min-width: 170px; padding: 0.5rem 0.7rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.12); background: #090b10; color: #f1f5f9; font-size: 0.8rem; }
    select { padding: 0.5rem 0.65rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.12); background: #090b10; color: #e2e8f0; font-size: 0.8rem; }
    .btn-solid { padding: 0.5rem 0.9rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.14); background: #2563eb; color: #fff; font-weight: 600; font-size: 0.8rem; cursor: pointer; }
    .btn-ghost { padding: 0.5rem 0.8rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.14); background: transparent; color: #e2e8f0; font-size: 0.78rem; cursor: pointer; }
    .btn-solid:disabled, .btn-ghost:disabled { opacity: 0.6; cursor: not-allowed; }
    .jt-kpis { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 0.5rem; }
    @media (max-width: 640px) { .jt-kpis { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    .jt-kpi { padding: 0.65rem; border-radius: 8px; background: #090b10; border: 1px solid rgba(255,255,255,0.06); display: flex; flex-direction: column; gap: 0.15rem; }
    .jt-kpi-label { font-size: 0.68rem; color: #94a3b8; text-transform: uppercase; letter-spacing: 0.04em; }
    .jt-kpi strong { font-size: 0.96rem; color: #f1f5f9; }
    .jt-warn { padding: 0.6rem 0.8rem; border-radius: 8px; background: rgba(201,162,75,0.1); border: 1px solid rgba(201,162,75,0.35); color: #e5c982; font-size: 0.78rem; }
    .jt-table-wrap { overflow-x: auto; }
    .jt-table { width: 100%; border-collapse: collapse; font-size: 0.78rem; }
    .jt-table th, .jt-table td { padding: 0.45rem 0.5rem; border-bottom: 1px solid rgba(255,255,255,0.06); text-align: left; color: #cbd5e1; }
    .jt-table th { color: #94a3b8; font-weight: 600; font-size: 0.72rem; text-transform: uppercase; }
    .jt-table .num { text-align: right; }
    .jt-badge { font-size: 0.7rem; font-weight: 700; padding: 0.12rem 0.45rem; border-radius: 5px; background: rgba(201,162,75,0.14); color: #c9a24b; border: 1px solid rgba(201,162,75,0.32); }
    .jt-method { margin: 0; font-size: 0.72rem; color: #64748b; line-height: 1.4; }
    .jt-tpu-list { display: flex; flex-direction: column; gap: 0.35rem; max-height: 290px; overflow-y: auto; }
    .jt-tpu-row { display: grid; grid-template-columns: 64px 1fr auto; align-items: center; gap: 0.6rem; padding: 0.48rem 0.65rem; border-radius: 7px; background: #090b10; border: 1px solid rgba(255,255,255,0.06); font-size: 0.79rem; }
    .jt-code { color: #c9a24b; font-weight: 700; }
    .jt-name { color: #e2e8f0; }
    .jt-kind { font-size: 0.68rem; color: #94a3b8; padding: 0.1rem 0.45rem; border-radius: 999px; border: 1px solid rgba(255,255,255,0.12); }
    .jt-empty { margin: 0; font-size: 0.78rem; color: #64748b; }
    .jt-subblock { display: flex; flex-direction: column; gap: 0.45rem; padding-top: 0.45rem; border-top: 1px solid rgba(255,255,255,0.06); }
    .jt-mini-title { margin: 0; font-size: 0.74rem; color: #cbd5e1; text-transform: uppercase; letter-spacing: 0.05em; }
    .jt-stalled-list { display: flex; flex-direction: column; gap: 0.35rem; }
    .jt-stalled-row { display: flex; align-items: center; gap: 0.55rem; flex-wrap: wrap; padding: 0.45rem 0.6rem; border-radius: 7px; background: rgba(239,68,68,0.06); border: 1px solid rgba(239,68,68,0.22); font-size: 0.76rem; color: #e2e8f0; }
    .jt-stalled-org { flex: 1; color: #94a3b8; min-width: 140px; }
    .jt-stalled-days { font-weight: 700; color: #fca5a5; }
  `]
})
export class JurimetriaTpuPanelComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly baseUrl =
    typeof window !== 'undefined' && window.location.hostname === 'localhost'
      ? 'http://localhost:5000/api'
      : 'https://legal-process-monitor-api.onrender.com/api';

  filtroTribunal = '';
  diasParado = 90;
  readonly carregandoJur = signal(false);
  readonly erroJur = signal<string | null>(null);
  readonly jurimetria = signal<RelatorioJurimetriaDuracao | null>(null);

  termoTpu = '';
  tipoTpu = '';
  readonly carregandoTpu = signal(false);
  readonly erroTpu = signal<string | null>(null);
  readonly resultadoTpu = signal<ResultadoBuscaTpu | null>(null);

  ngOnInit(): void {
    this.carregarJurimetria();
    this.buscarTpu();
  }

  carregarJurimetria(): void {
    this.carregandoJur.set(true);
    this.erroJur.set(null);

    const params = new URLSearchParams({ limite: '200', diasParado: String(this.diasParado) });
    if (this.filtroTribunal) params.set('tribunal', this.filtroTribunal);

    this.http.get<RelatorioJurimetriaDuracao>(`${this.baseUrl}/jurimetria/duracao?${params.toString()}`).subscribe({
      next: res => {
        this.jurimetria.set(res);
        this.carregandoJur.set(false);
      },
      error: err => {
        this.erroJur.set(err?.error?.detail || 'Não foi possível carregar métricas de duração.');
        this.carregandoJur.set(false);
      }
    });
  }

  buscarTpu(): void {
    this.carregandoTpu.set(true);
    this.erroTpu.set(null);

    const params = new URLSearchParams({ limite: '15' });
    if (this.termoTpu.trim()) params.set('termo', this.termoTpu.trim());
    if (this.tipoTpu) params.set('tipo', this.tipoTpu);

    this.http.get<ResultadoBuscaTpu>(`${this.baseUrl}/tpu/buscar?${params.toString()}`).subscribe({
      next: res => {
        this.resultadoTpu.set(res);
        this.carregandoTpu.set(false);
      },
      error: err => {
        this.erroTpu.set(err?.error?.detail || 'Não foi possível consultar o catálogo TPU/CNJ.');
        this.carregandoTpu.set(false);
      }
    });
  }
}
