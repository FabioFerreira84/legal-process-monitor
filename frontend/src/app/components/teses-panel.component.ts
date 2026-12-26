import { Component, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  AplicacaoTeseProcesso,
  RecomendacaoTeseResult,
  TeseJuridicaTenant
} from '../models/processo.model';

@Component({
  selector: 'app-teses-panel',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="teses-shell animate-fade-in">
      <div class="teses-card">
        <div class="teses-header">
          <div>
            <h4>Correspondência de Teses • {{ cnj() }}</h4>
            <p class="teses-subtitle">
              Cruzamento heurístico por palavras-chave entre andamento ("{{ ultimoAndamento() }}"),
              Classe ({{ classe() }}), Assunto ({{ assunto() }}) e o acervo de {{ nomeEscritorio() }}.
              @if (tenantId() === 'escritorio-ferreira') {
                <strong class="teses-demo-note"> (Contém registros iniciais de demonstração)</strong>
              }
            </p>
          </div>
          <button type="button" class="teses-btn-primary" (click)="toggleFormNova.emit()">
            {{ formAberto() ? 'Fechar Formulário' : '+ Nova Tese' }}
          </button>
        </div>

        @if (feedbackAplicacao()) {
          <div class="teses-feedback">{{ feedbackAplicacao() }}</div>
        }

        @if (formAberto()) {
          <div class="teses-form-box">
            <h5>Adicionar Tese Jurídica ao Banco do Escritório ({{ tenantId() }})</h5>
            <div class="teses-form-grid">
              <input
                type="text"
                [ngModel]="novoTitulo()"
                (ngModelChange)="novoTituloChange.emit($event)"
                placeholder="Título da Tese (ex: Impenhorabilidade da Pequena Propriedade Rural - Tema 961 STF)"
                class="teses-input"
              />
              <input
                type="text"
                [ngModel]="novaArea()"
                (ngModelChange)="novaAreaChange.emit($event)"
                placeholder="Área do Direito (ex: Execução Civil / Tribunais Superiores)"
                class="teses-input"
              />
              <input
                type="text"
                [ngModel]="novosGatilhos()"
                (ngModelChange)="novosGatilhosChange.emit($event)"
                placeholder="Eventos Gatilho separados por vírgula (ex: Penhora, SISBAJUD, Agravo)"
                class="teses-input"
              />
            </div>
            <div class="teses-form-grid">
              <input
                type="text"
                [ngModel]="novaFundamentacao()"
                (ngModelChange)="novaFundamentacaoChange.emit($event)"
                placeholder="Fundamentação Legal (ex: Art. 833, VIII, do CPC/2015 e Art. 5º, XXVI, CF/88)"
                class="teses-input"
              />
              <input
                type="text"
                [ngModel]="novoPrecedente()"
                (ngModelChange)="novoPrecedenteChange.emit($event)"
                placeholder="Precedente-Chave / Tema / Súmula (ex: STF Tema 961 / Súmula 182 STJ)"
                class="teses-input"
              />
            </div>
            <textarea
              [ngModel]="novoModelo()"
              (ngModelChange)="novoModeloChange.emit($event)"
              rows="3"
              placeholder="Modelo de Argumentação / Parágrafo Padrão para Petição..."
              class="teses-textarea"
            ></textarea>
            <button type="button" class="teses-btn-save" (click)="salvarTese.emit()">
              Salvar Tese no Banco do Escritório
            </button>
          </div>
        }

        @if (recomendacoes().length === 0) {
          <p class="teses-empty">
            Nenhuma tese cadastrada neste workspace ainda. Clique em <strong>+ Nova Tese</strong> acima.
          </p>
        } @else {
          <div class="teses-list">
            @for (rec of recomendacoes(); track rec.tese.id) {
              <article
                class="teses-item"
                [class.score-high]="rec.scoreAderencia >= 75"
                [class.score-mid]="rec.scoreAderencia >= 45 && rec.scoreAderencia < 75"
              >
                <div class="teses-item-top">
                  <div class="teses-badges">
                    <span class="teses-score-pill">
                      Score {{ rec.scoreAderencia }} (palavras-chave) • {{ rec.nivelAderencia }}
                    </span>
                    <span class="teses-area">{{ rec.tese.areaDireito }}</span>
                    @if (rec.jaUtilizadaNesteProcesso) {
                      <span class="teses-applied-pill">Aplicada neste processo</span>
                    }
                  </div>
                  <div class="teses-meta">
                    <span class="teses-usage">
                      {{ rec.tese.totalUsos }} registro(s) no acervo
                      @if (rec.tese.ultimoProcessoAplicado) {
                        • Último: {{ rec.tese.ultimoProcessoAplicado }}
                      }
                    </span>
                    <button
                      type="button"
                      class="teses-remove-btn"
                      (click)="removerTese.emit(rec.tese.id)"
                      title="Remover tese do acervo"
                    >✕</button>
                  </div>
                </div>

                <h5 class="teses-title">{{ rec.tese.titulo }}</h5>

                <div class="teses-criterion">
                  <strong>Critério de correspondência:</strong> {{ rec.motivoEnquadramento }}
                </div>

                <div class="teses-refs-grid">
                  <div>
                    <strong>Fundamentação Legal:</strong><br />
                    {{ rec.tese.fundamentacaoLegal }}
                  </div>
                  <div>
                    <strong class="teses-precedent-label">Precedente / Súmula de referência:</strong><br />
                    {{ rec.tese.precedenteChave }}
                  </div>
                </div>

                <div class="teses-model">{{ rec.tese.modeloArgumentacao }}</div>

                <div class="teses-actions">
                  <button type="button" class="teses-btn-primary" (click)="aplicarTese.emit(rec.tese)">
                    Aplicar Tese + Criar Tarefa
                  </button>
                  <button type="button" class="teses-btn-secondary" (click)="gerarMinuta.emit(rec.tese)">
                    Gerar Minuta (.DOC)
                  </button>
                  <button type="button" class="teses-btn-ghost" (click)="copiarModelo.emit(rec.tese)">
                    {{ teseCopiadaId() === rec.tese.id ? 'Argumentação copiada' : 'Copiar Esqueleto' }}
                  </button>
                </div>
              </article>
            }
          </div>
        }
      </div>

      <div class="teses-card">
        <div class="teses-header">
          <div>
            <h4>Memória Institucional • Histórico de Teses Utilizadas nos Processos</h4>
            <p class="teses-subtitle">
              Registro permanente de qual tese foi invocada em cada processo, em qual momento processual e com qual desfecho
            </p>
          </div>
          <span class="teses-count-tag">{{ historico().length }} registro(s)</span>
        </div>

        @if (historico().length === 0) {
          <p class="teses-empty">Nenhuma aplicação de tese registrada ainda neste escritório.</p>
        } @else {
          <div class="teses-history-list">
            @for (ap of historico(); track ap.id) {
              <div class="teses-history-row">
                <div>
                  <span class="teses-history-proc">Processo: {{ ap.numeroProcesso }}</span>
                  <strong class="teses-history-title">{{ ap.tituloTese }}</strong>
                  <span class="teses-history-ctx">Momento/Ato: {{ ap.eventoContexto }}</span>
                </div>
                <div class="teses-history-right">
                  <span class="teses-outcome-pill">{{ ap.resultadoEsperadoOuObtido }}</span>
                  <div class="teses-history-meta">
                    {{ ap.responsavel }} • {{ ap.aplicadaEmUtc | date: 'dd/MM/yyyy' }}
                  </div>
                </div>
              </div>
            }
          </div>
        }
      </div>
    </div>
  `,
  styles: [`
    .teses-shell { display: grid; gap: 1rem; margin-top: 1rem; }
    .teses-card {
      background: var(--bg-surface);
      border: 1px solid var(--border-default);
      border-radius: 14px;
      padding: 1.25rem;
    }
    .teses-header {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      flex-wrap: wrap;
      gap: 0.75rem;
      margin-bottom: 1rem;

      h4 { color: var(--text-primary); font-size: 0.98rem; margin: 0 0 0.25rem; }
    }
    .teses-subtitle { color: var(--text-secondary); font-size: 0.8rem; margin: 0; line-height: 1.45; }
    .teses-demo-note { color: var(--accent-gold); }
    .teses-feedback {
      margin-bottom: 0.9rem;
      padding: 0.65rem 0.9rem;
      border-radius: 8px;
      background: rgba(16, 185, 129, 0.14);
      border: 1px solid rgba(16, 185, 129, 0.35);
      color: var(--lex-success);
      font-size: 0.82rem;
      font-weight: 600;
    }
    .teses-form-box {
      margin-bottom: 1.1rem;
      padding: 1rem;
      border-radius: 12px;
      background: var(--bg-surface-elevated);
      border: 1px solid var(--border-strong);

      h5 { color: var(--text-primary); font-size: 0.88rem; margin: 0 0 0.75rem; }
    }
    .teses-form-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
      gap: 0.65rem;
      margin-bottom: 0.65rem;
    }
    .teses-input, .teses-textarea {
      padding: 0.5rem 0.7rem;
      border-radius: 6px;
      background: var(--bg-app);
      border: 1px solid var(--border-strong);
      color: var(--text-primary);
      font-family: inherit;
      font-size: 0.82rem;
    }
    .teses-textarea { width: 100%; margin-bottom: 0.65rem; resize: vertical; }
    .teses-list { display: grid; gap: 0.9rem; }
    .teses-item {
      padding: 1rem;
      border-radius: 12px;
      background: var(--bg-surface-elevated);
      border: 1px solid var(--border-default);

      &.score-high { border-color: rgba(16, 185, 129, 0.5); }
      &.score-mid { border-color: rgba(59, 130, 246, 0.45); }
    }
    .teses-item-top {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      flex-wrap: wrap;
      gap: 0.65rem;
      margin-bottom: 0.5rem;
    }
    .teses-badges, .teses-meta, .teses-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.45rem; }
    .teses-score-pill {
      padding: 0.2rem 0.55rem;
      border-radius: 6px;
      font-size: 0.72rem;
      font-weight: 600;
      font-family: var(--font-mono);
      background: var(--bg-app);
      border: 1px solid var(--border-default);
      color: var(--text-primary);
    }
    .teses-area, .teses-usage, .teses-history-meta { font-size: 0.74rem; color: var(--text-secondary); }
    .teses-applied-pill {
      padding: 0.14rem 0.5rem;
      border-radius: 6px;
      background: rgba(201, 162, 75, 0.12);
      border: 1px solid rgba(201, 162, 75, 0.35);
      color: var(--accent-gold);
      font-size: 0.7rem;
      font-weight: 600;
    }
    .teses-remove-btn {
      background: none;
      border: none;
      color: var(--text-muted);
      cursor: pointer;
      padding: 0 0.25rem;

      &:hover { color: var(--lex-danger); }
    }
    .teses-title { color: var(--text-primary); font-size: 0.96rem; margin: 0.25rem 0 0.55rem; }
    .teses-criterion {
      padding: 0.6rem 0.75rem;
      border-radius: 8px;
      background: var(--bg-app);
      border-left: 2px solid var(--accent-gold);
      font-size: 0.8rem;
      color: var(--text-secondary);
      margin-bottom: 0.65rem;

      strong { color: var(--text-primary); }
    }
    .teses-refs-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
      gap: 0.65rem;
      font-size: 0.8rem;
      color: var(--text-secondary);
      margin-bottom: 0.65rem;

      strong { color: var(--text-primary); }
    }
    .teses-refs-grid strong.teses-precedent-label { color: var(--accent-gold); }
    .teses-model {
      padding: 0.65rem 0.8rem;
      border-radius: 8px;
      background: var(--bg-app);
      border: 1px solid var(--border-subtle);
      font-size: 0.8rem;
      color: var(--text-secondary);
      white-space: pre-line;
      margin-bottom: 0.75rem;
    }
    .teses-btn-primary, .teses-btn-secondary, .teses-btn-ghost, .teses-btn-save {
      padding: 0.45rem 0.85rem;
      border-radius: 8px;
      font-size: 0.78rem;
      font-weight: 600;
      cursor: pointer;
      white-space: nowrap;
    }
    .teses-btn-primary {
      background: var(--lex-primary);
      border: 1px solid transparent;
      color: #ffffff;
    }
    .teses-btn-secondary {
      background: var(--bg-surface);
      border: 1px solid var(--border-strong);
      color: var(--text-primary);
    }
    .teses-btn-ghost {
      background: transparent;
      border: 1px solid var(--border-default);
      color: var(--text-secondary);
    }
    .teses-btn-save {
      background: var(--lex-success);
      border: none;
      color: #052e16;
    }
    .teses-empty { color: var(--text-secondary); font-size: 0.86rem; margin: 0.25rem 0; }
    .teses-count-tag {
      font-size: 0.74rem;
      color: var(--text-secondary);
      padding: 0.25rem 0.6rem;
      border-radius: 999px;
      border: 1px solid var(--border-default);
    }
    .teses-history-list { display: grid; gap: 0.6rem; }
    .teses-history-row {
      padding: 0.75rem;
      border-radius: 10px;
      background: var(--bg-surface-elevated);
      border: 1px solid var(--border-default);
      display: flex;
      justify-content: space-between;
      flex-wrap: wrap;
      gap: 0.65rem;
    }
    .teses-history-proc { display: block; font-size: 0.74rem; color: var(--lex-primary); font-weight: 600; }
    .teses-history-title { display: block; color: var(--text-primary); font-size: 0.88rem; margin: 0.12rem 0; }
    .teses-history-ctx { font-size: 0.76rem; color: var(--text-secondary); }
    .teses-history-right { text-align: right; }
    .teses-outcome-pill {
      display: inline-block;
      padding: 0.2rem 0.55rem;
      border-radius: 6px;
      background: rgba(16, 185, 129, 0.14);
      color: var(--lex-success);
      font-size: 0.74rem;
      font-weight: 600;
    }
  `]
})
export class TesesPanelComponent {
  readonly tenantId = input.required<string>();
  readonly nomeEscritorio = input.required<string>();
  readonly cnj = input.required<string>();
  readonly ultimoAndamento = input<string>('');
  readonly classe = input<string>('');
  readonly assunto = input<string>('');
  readonly recomendacoes = input<RecomendacaoTeseResult[]>([]);
  readonly historico = input<AplicacaoTeseProcesso[]>([]);
  readonly formAberto = input<boolean>(false);
  readonly feedbackAplicacao = input<string | null>(null);
  readonly teseCopiadaId = input<string | null>(null);

  readonly novoTitulo = input<string>('');
  readonly novaArea = input<string>('');
  readonly novosGatilhos = input<string>('');
  readonly novaFundamentacao = input<string>('');
  readonly novoPrecedente = input<string>('');
  readonly novoModelo = input<string>('');

  readonly toggleFormNova = output<void>();
  readonly novoTituloChange = output<string>();
  readonly novaAreaChange = output<string>();
  readonly novosGatilhosChange = output<string>();
  readonly novaFundamentacaoChange = output<string>();
  readonly novoPrecedenteChange = output<string>();
  readonly novoModeloChange = output<string>();
  readonly salvarTese = output<void>();
  readonly removerTese = output<string>();
  readonly aplicarTese = output<TeseJuridicaTenant>();
  readonly gerarMinuta = output<TeseJuridicaTenant>();
  readonly copiarModelo = output<TeseJuridicaTenant>();
}
