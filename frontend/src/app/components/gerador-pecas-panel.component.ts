import { Component, Input, OnChanges, OnInit, SimpleChanges, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { API_BASE_URL } from '../tokens/api-base-url.token';
import { ContatoComercial } from '../models/gestao.model';

export type PoloEscritorioNum = 0 | 1 | 2; // 0 Indefinido, 1 Autor, 2 Réu

interface ModeloPecaJuridica {
  id: string;
  titulo: string;
  baseLegal: string;
  resumo: string;
  poloRestrito?: number | null;
}

interface DiagnosticoPoloProcesso {
  polo: PoloEscritorioNum;
  titulo: string;
  focoPrincipal: string;
  pontosDeAtencao: string[];
  pecasRecomendadasIds: string[];
}

interface PecaGeradaResult {
  modeloId: string;
  titulo: string;
  baseLegal: string;
  polo: PoloEscritorioNum;
  textoFinal: string;
  camposPreenchidos: string[];
  camposPendentes: string[];
  diagnostico: DiagnosticoPoloProcesso;
}

@Component({
  selector: 'app-gerador-pecas-panel',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="gp-shell">
      <div class="gp-head">
        <div>
          <h2>Gerador de Peças & Diagnóstico por Polo</h2>
          <p class="gp-sub">
            Informe se o escritório atua pelo <strong>Autor</strong> ou <strong>Réu</strong>: o diagnóstico se adapta na hora e o Word (.docx) já sai preenchido com os dados reais do cliente e do processo.
          </p>
        </div>
        <div class="gp-polo-switch" role="group" aria-label="Polo do Escritório">
          <button type="button" [class.active]="polo() === 1" (click)="definirPolo(1)">Autor (Ativo)</button>
          <button type="button" [class.active]="polo() === 2" (click)="definirPolo(2)">Réu (Passivo)</button>
        </div>
      </div>

      @if (diagnostico(); as diag) {
        <div class="gp-diag" [class.reu]="polo() === 2" [class.autor]="polo() === 1">
          <strong>{{ diag.titulo }}</strong>
          <p>{{ diag.focoPrincipal }}</p>
          <ul>
            @for (pt of diag.pontosDeAtencao; track pt) {
              <li>{{ pt }}</li>
            }
          </ul>
        </div>
      }

      <div class="gp-controls">
        <div class="gp-field">
          <label>Cliente salvo (Contatos)</label>
          <select [(ngModel)]="contatoId" (ngModelChange)="atualizarPreview()">
            <option value="">Sem cliente selecionado</option>
            @for (c of contatos(); track c.id) {
              <option [value]="c.id">{{ c.nome }}{{ c.documento ? ' — ' + c.documento : '' }}</option>
            }
          </select>
        </div>

        <div class="gp-field">
          <label>Modelo de Peça (filtrado pelo polo)</label>
          <select [(ngModel)]="modeloId" (ngModelChange)="atualizarPreview()">
            @for (m of modelos(); track m.id) {
              <option [value]="m.id">{{ m.titulo }} ({{ m.baseLegal }})</option>
            }
          </select>
        </div>

        <div class="gp-field gp-field-wide">
          <label>Resumo dos fatos / complemento (opcional)</label>
          <textarea
            [(ngModel)]="complemento"
            rows="2"
            placeholder="Descreva brevemente o ponto principal dos fatos ou mérito para entrar no corpo da minuta..."
          ></textarea>
        </div>
      </div>

      <div class="gp-actions">
        <button type="button" class="gp-btn-ghost" (click)="atualizarPreview()" [disabled]="carregando()">
          {{ carregando() ? 'Atualizando...' : 'Atualizar Prévia' }}
        </button>
        <button type="button" class="gp-btn-solid" (click)="baixarDocx()" [disabled]="baixando() || !modeloId">
          {{ baixando() ? 'Gerando .docx...' : 'Baixar Word (.docx)' }}
        </button>
      </div>

      @if (erro()) {
        <div class="gp-err">{{ erro() }}</div>
      }

      @if (preview(); as pv) {
        <div class="gp-preview-card">
          <div class="gp-chips">
            <span class="gp-chip ok">Preenchidos automaticamente: {{ pv.camposPreenchidos.length }}</span>
            <span class="gp-chip warn">Pendentes de revisão: {{ pv.camposPendentes.length }}</span>
            @for (p of pv.camposPendentes; track p) {
              <span class="gp-chip-sm">{{ p }}</span>
            }
          </div>
          <pre class="gp-pre">{{ pv.textoFinal }}</pre>
        </div>
      }
    </section>
  `,
  styles: [`
    .gp-shell { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.2rem; background: var(--bg-surface); border: 1px solid var(--border-default); border-radius: 12px; }
    .gp-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
    .gp-head h2 { margin: 0; font-size: 1.08rem; color: var(--text-primary); }
    .gp-sub { margin: 0.25rem 0 0; font-size: 0.79rem; color: var(--text-secondary); max-width: 680px; }
    .gp-polo-switch { display: inline-flex; padding: 3px; border-radius: 9px; background: var(--bg-surface-elevated); border: 1px solid var(--border-strong); }
    .gp-polo-switch button { padding: 0.4rem 0.95rem; border-radius: 7px; border: none; background: transparent; color: var(--text-secondary); font-size: 0.8rem; font-weight: 600; cursor: pointer; }
    .gp-polo-switch button.active { background: rgba(201,162,75,0.2); color: var(--accent-gold); }
    .gp-diag { padding: 0.85rem 1rem; border-radius: 10px; border: 1px solid var(--border-default); background: var(--bg-surface-elevated); font-size: 0.8rem; color: var(--text-primary); }
    .gp-diag.autor { border-color: rgba(37,99,235,0.45); background: rgba(37,99,235,0.08); }
    .gp-diag.reu { border-color: rgba(201,162,75,0.45); background: rgba(201,162,75,0.1); }
    .gp-diag strong { display: block; color: var(--text-primary); margin-bottom: 0.25rem; }
    .gp-diag p { margin: 0 0 0.4rem; color: var(--text-secondary); }
    .gp-diag ul { margin: 0; padding-left: 1.15rem; display: grid; gap: 0.2rem; color: var(--text-primary); }
    .gp-controls { display: grid; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); gap: 0.7rem; }
    .gp-field { display: flex; flex-direction: column; gap: 0.3rem; }
    .gp-field-wide { grid-column: 1 / -1; }
    .gp-field label { font-size: 0.74rem; color: var(--text-secondary); }
    select, textarea { padding: 0.5rem 0.65rem; border-radius: 8px; border: 1px solid var(--border-strong); background: var(--bg-surface-elevated); color: var(--text-primary); font-size: 0.8rem; font-family: inherit; }
    .gp-actions { display: flex; gap: 0.55rem; flex-wrap: wrap; }
    .gp-btn-solid { padding: 0.52rem 1.05rem; border-radius: 8px; border: 1px solid transparent; background: var(--lex-primary); color: #fff; font-weight: 600; font-size: 0.8rem; cursor: pointer; }
    .gp-btn-ghost { padding: 0.52rem 0.95rem; border-radius: 8px; border: 1px solid var(--border-strong); background: var(--bg-surface-elevated); color: var(--text-primary); font-size: 0.8rem; cursor: pointer; }
    .gp-btn-solid:disabled, .gp-btn-ghost:disabled { opacity: 0.55; cursor: not-allowed; }
    .gp-err { padding: 0.55rem 0.8rem; border-radius: 8px; background: rgba(239,68,68,0.12); border: 1px solid rgba(239,68,68,0.3); color: var(--lex-danger); font-size: 0.8rem; }
    .gp-preview-card { padding: 0.9rem; border-radius: 10px; background: var(--bg-surface-elevated); border: 1px solid var(--border-default); display: flex; flex-direction: column; gap: 0.65rem; }
    .gp-chips { display: flex; flex-wrap: wrap; gap: 0.35rem; align-items: center; }
    .gp-chip { font-size: 0.72rem; font-weight: 600; padding: 0.16rem 0.55rem; border-radius: 999px; }
    .gp-chip.ok { background: rgba(16,185,129,0.15); color: var(--lex-success); }
    .gp-chip.warn { background: rgba(201,162,75,0.15); color: var(--accent-gold); }
    .gp-chip-sm { font-size: 0.68rem; padding: 0.12rem 0.42rem; border-radius: 5px; border: 1px solid var(--border-default); color: var(--text-secondary); }
    .gp-pre { margin: 0; white-space: pre-wrap; font-family: Georgia, 'Times New Roman', serif; font-size: 0.82rem; line-height: 1.5; color: var(--text-primary); max-height: 360px; overflow-y: auto; }
  `]
})
export class GeradorPecasPanelComponent implements OnInit, OnChanges {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  @Input({ required: true }) tenantId = 'escritorio-ferreira';
  @Input() cnj = '';
  @Input() tribunal = '';
  @Input() classe = '';
  @Input() orgaoJulgador = '';

  readonly polo = signal<PoloEscritorioNum>(1);
  readonly modelos = signal<ModeloPecaJuridica[]>([]);
  readonly contatos = signal<ContatoComercial[]>([]);
  readonly diagnostico = signal<DiagnosticoPoloProcesso | null>(null);
  readonly preview = signal<PecaGeradaResult | null>(null);
  readonly carregando = signal(false);
  readonly baixando = signal(false);
  readonly erro = signal<string | null>(null);

  contatoId = '';
  modeloId = 'procuracao';
  complemento = '';

  private headers(): { headers: HttpHeaders } {
    return { headers: new HttpHeaders({ 'X-Tenant-Id': (this.tenantId || 'escritorio-ferreira').trim().toLowerCase() }) };
  }

  ngOnInit(): void {
    this.carregarContatos();
    this.carregarPoloESeguir();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['tenantId'] && !changes['tenantId'].firstChange) {
      this.carregarContatos();
    }
    if (changes['cnj'] && !changes['cnj'].firstChange) {
      this.carregarPoloESeguir();
    }
  }

  private carregarContatos(): void {
    this.http.get<ContatoComercial[]>(`${this.baseUrl}/gestao/contatos`, this.headers()).subscribe({
      next: list => {
        this.contatos.set(list);
        if (!this.contatoId && list.length > 0) this.contatoId = list[0].id;
      },
      error: () => undefined
    });
  }

  private carregarPoloESeguir(): void {
    const digitos = (this.cnj || '').replace(/\D/g, '');
    if (digitos.length === 20) {
      this.http.get<{ polo: PoloEscritorioNum; diagnostico: DiagnosticoPoloProcesso }>(`${this.baseUrl}/pecas/polo/${encodeURIComponent(this.cnj)}`, this.headers()).subscribe({
        next: res => {
          const p: PoloEscritorioNum = res.polo === 2 ? 2 : 1;
          this.polo.set(p);
          this.carregarModelos(p);
        },
        error: () => this.carregarModelos(this.polo())
      });
    } else {
      this.carregarModelos(this.polo());
    }
  }

  definirPolo(novo: PoloEscritorioNum): void {
    this.polo.set(novo);
    const digitos = (this.cnj || '').replace(/\D/g, '');
    if (digitos.length === 20) {
      this.http.put(`${this.baseUrl}/pecas/polo/${encodeURIComponent(this.cnj)}`, { polo: novo }, this.headers()).subscribe({
        error: () => undefined
      });
    }
    this.carregarModelos(novo);
  }

  private carregarModelos(polo: PoloEscritorioNum): void {
    this.http.get<ModeloPecaJuridica[]>(`${this.baseUrl}/pecas/modelos?polo=${polo}`).subscribe({
      next: list => {
        this.modelos.set(list);
        if (!list.some(m => m.id === this.modeloId) && list.length > 0) {
          this.modeloId = list[0].id;
        }
        this.atualizarPreview();
      },
      error: () => this.erro.set('Não foi possível carregar os modelos de peças.')
    });
  }

  private payload() {
    return {
      modeloId: this.modeloId,
      polo: this.polo(),
      contatoId: this.contatoId || null,
      numeroProcesso: this.cnj || null,
      tribunal: this.tribunal || null,
      classe: this.classe || null,
      orgaoJulgador: this.orgaoJulgador || null,
      fatosOuComplemento: this.complemento.trim() || null
    };
  }

  atualizarPreview(): void {
    if (!this.modeloId) return;
    this.carregando.set(true);
    this.erro.set(null);
    this.http.post<PecaGeradaResult>(`${this.baseUrl}/pecas/preview`, this.payload(), this.headers()).subscribe({
      next: res => {
        this.preview.set(res);
        this.diagnostico.set(res.diagnostico);
        this.carregando.set(false);
      },
      error: () => {
        this.erro.set('Erro ao gerar a prévia da peça.');
        this.carregando.set(false);
      }
    });
  }

  baixarDocx(): void {
    if (!this.modeloId || this.baixando()) return;
    this.baixando.set(true);
    this.erro.set(null);
    this.http.post(`${this.baseUrl}/pecas/gerar-docx`, this.payload(), {
      ...this.headers(),
      responseType: 'blob'
    }).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `peca-${this.modeloId}.docx`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.baixando.set(false);
      },
      error: () => {
        this.erro.set('Falha ao gerar o arquivo Word (.docx).');
        this.baixando.set(false);
      }
    });
  }
}
