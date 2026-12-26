import { Component, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { PerfilMagistrado } from '../models/processo.model';

@Component({
  selector: 'app-magistrado-modal',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="mag-backdrop animate-fade-in" (click)="fechar.emit()">
      <div class="mag-card animate-slide-up" (click)="$event.stopPropagation()">
        <div class="mag-head">
          <span class="mag-badge">{{ magistrado().tribunal }} • FICHA INSTITUCIONAL DO JUÍZO / RELATORIA</span>
          <button class="mag-close-x" (click)="fechar.emit()" type="button" aria-label="Fechar ficha">✕</button>
        </div>

        <div class="mag-hero">
          <div class="mag-avatar" aria-hidden="true">J</div>
          <div class="mag-title-group">
            <h3>{{ magistrado().tituloFormatado || magistrado().nome }}</h3>
            <span class="mag-cargo">{{ magistrado().cargo }} • {{ magistrado().varaOuCamara }}</span>
            <span class="mag-comarca">{{ magistrado().comarcaOuSecao }}</span>
          </div>
        </div>

        @if (magistrado().balcaoVirtualUrl) {
          <div class="mag-balcao">
            <div>
              <strong>Portal Oficial do Balcão Virtual ({{ magistrado().tribunal }})</strong>
              <p>{{ magistrado().horarioAtendimento || 'Atendimento telepresencial conforme expediente oficial do Tribunal' }}</p>
            </div>
            <a [href]="magistrado().balcaoVirtualUrl" target="_blank" rel="noopener" class="mag-balcao-btn">
              Acessar Balcão Virtual →
            </a>
          </div>
        }

        <div class="mag-contacts-grid">
          <div class="mag-contact-box">
            <span>Canal / Catálogo Oficial:</span>
            <strong>{{ magistrado().emailGabinete || 'Consultar Catálogo Oficial do Tribunal' }}</strong>
          </div>
          <div class="mag-contact-box">
            <span>Telefone / PABX da Unidade:</span>
            <strong>{{ magistrado().telefoneCartorio || 'Consultar Lista Telefônica Oficial' }}</strong>
          </div>
        </div>

        <div class="mag-section">
          <h5>Competência Regimental, Disciplina Legal & Precedente Verificado</h5>
          <div class="mag-info-item">
            <strong>Competência & Rito Aplicável:</strong>
            <p>{{ magistrado().tendenciaLiminares }}</p>
          </div>
          @if (magistrado().precedenteMarcante) {
            <div class="mag-info-item">
              <strong>Registro Verificado no DJEN/CNJ ou Autos:</strong>
              <p>{{ magistrado().precedenteMarcante }}</p>
            </div>
          }
          <div class="mag-info-item">
            <strong>Gratuidade & Honorários (CPC/2015):</strong>
            <p>{{ magistrado().tendenciaJusticaGratuita }} {{ magistrado().tendenciaHonorarios }}</p>
          </div>
        </div>

        @if (magistrado().julgamentosReaisRecentes && magistrado().julgamentosReaisRecentes!.length > 0) {
          <div class="mag-section mag-divider">
            <h5>Julgamentos e Comunicações Reais Recentes (DJEN/CNJ & CJSG)</h5>
            <div class="mag-julgados-list">
              @for (julg of magistrado().julgamentosReaisRecentes; track julg.numeroProcesso) {
                <div class="mag-julgado-card">
                  <div class="mag-julgado-head">
                    <strong>{{ julg.numeroProcesso }} ({{ julg.tribunal }})</strong>
                    <span>{{ julg.dataPublicacao }} • {{ julg.fonteOficial }}</span>
                  </div>
                  <p>{{ julg.ementaResumo }}</p>
                </div>
              }
            </div>
          </div>
        }

        <div class="mag-section mag-divider">
          <h5>Diretrizes Processuais e Regimentais da Unidade</h5>
          <ul class="mag-tips-list">
            @for (dica of magistrado().dicasPeticionamento; track dica) {
              <li>{{ dica }}</li>
            }
          </ul>
        </div>

        <div class="mag-section mag-divider">
          <h5>Notas Internas do Escritório para este Juízo / Câmara</h5>
          <p class="mag-note-help">
            Registre observações reais de despacho, link da sala do Teams/Zoom ou orientações da secretaria:
          </p>
          <textarea
            class="mag-textarea"
            [ngModel]="notaTexto()"
            (ngModelChange)="notaTextoChange.emit($event)"
            rows="3"
            placeholder="Ex: Despacho de tutela urgente pelo Balcão Virtual às 14h; escrevente responsável; preferência em memoriais..."
          ></textarea>
          <div class="mag-note-footer">
            @if (notaSalva()) {
              <span class="mag-note-ok">Nota salva</span>
            }
            <button type="button" class="mag-btn-primary" (click)="salvarNota.emit()">
              Salvar Nota do Escritório
            </button>
          </div>
        </div>

        <div class="mag-footer">
          <button type="button" class="mag-btn-ghost" (click)="fechar.emit()">Fechar Ficha</button>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .mag-backdrop {
      position: fixed;
      inset: 0;
      z-index: 950;
      background: rgba(2, 6, 23, 0.72);
      backdrop-filter: blur(4px);
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 1rem;
    }
    .mag-card {
      width: 100%;
      max-width: 760px;
      max-height: 90vh;
      overflow-y: auto;
      background: var(--bg-surface);
      border: 1px solid var(--border-strong);
      border-radius: 16px;
      padding: 1.4rem;
      display: grid;
      gap: 1rem;
      color: var(--text-primary);
    }
    .mag-head { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; }
    .mag-badge {
      font-size: 0.7rem;
      font-weight: 700;
      letter-spacing: 0.04em;
      padding: 0.25rem 0.65rem;
      border-radius: 999px;
      background: rgba(201, 162, 75, 0.14);
      border: 1px solid rgba(201, 162, 75, 0.35);
      color: var(--accent-gold);
    }
    .mag-close-x {
      background: transparent;
      border: 1px solid var(--border-default);
      color: var(--text-secondary);
      border-radius: 8px;
      width: 30px;
      height: 30px;
      cursor: pointer;
    }
    .mag-hero { display: flex; align-items: center; gap: 0.9rem; }
    .mag-avatar {
      width: 48px;
      height: 48px;
      border-radius: 12px;
      background: rgba(37, 99, 235, 0.16);
      border: 1px solid rgba(59, 130, 246, 0.35);
      color: var(--lex-primary);
      display: grid;
      place-items: center;
      font-weight: 800;
      font-size: 1.1rem;
      flex-shrink: 0;
    }
    .mag-title-group {
      display: flex;
      flex-direction: column;
      gap: 0.15rem;

      h3 { margin: 0; font-size: 1.08rem; color: var(--text-primary); }
    }
    .mag-cargo { font-size: 0.82rem; color: var(--text-secondary); }
    .mag-comarca { font-size: 0.76rem; color: var(--text-muted); }
    .mag-balcao {
      display: flex;
      justify-content: space-between;
      align-items: center;
      flex-wrap: wrap;
      gap: 0.75rem;
      padding: 0.85rem 1rem;
      border-radius: 10px;
      background: var(--bg-surface-elevated);
      border: 1px solid var(--border-default);

      strong { display: block; font-size: 0.84rem; color: var(--text-primary); }
      p { margin: 0.15rem 0 0; font-size: 0.76rem; color: var(--text-secondary); }
    }
    .mag-balcao-btn {
      padding: 0.45rem 0.85rem;
      border-radius: 8px;
      background: var(--lex-primary);
      color: #fff;
      font-size: 0.78rem;
      font-weight: 600;
      text-decoration: none;
      white-space: nowrap;
    }
    .mag-contacts-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
      gap: 0.65rem;
    }
    .mag-contact-box {
      padding: 0.7rem 0.85rem;
      border-radius: 10px;
      background: var(--bg-surface-elevated);
      border: 1px solid var(--border-default);
      display: flex;
      flex-direction: column;
      gap: 0.2rem;

      span { font-size: 0.72rem; color: var(--text-muted); }
      strong { font-size: 0.82rem; color: var(--text-primary); }
    }
    .mag-section {
      display: grid;
      gap: 0.5rem;

      h5 { margin: 0; font-size: 0.86rem; color: var(--text-primary); }
    }
    .mag-divider { padding-top: 0.85rem; border-top: 1px solid var(--border-subtle); }
    .mag-info-item {
      strong { font-size: 0.78rem; color: var(--text-primary); }
      p { margin: 0.15rem 0 0; font-size: 0.8rem; color: var(--text-secondary); line-height: 1.45; }
    }
    .mag-julgados-list { display: grid; gap: 0.55rem; }
    .mag-julgado-card {
      padding: 0.7rem 0.85rem;
      border-radius: 8px;
      background: var(--bg-surface-elevated);
      border: 1px solid var(--border-default);

      p { margin: 0.25rem 0 0; font-size: 0.78rem; color: var(--text-secondary); }
    }
    .mag-julgado-head {
      display: flex;
      justify-content: space-between;
      flex-wrap: wrap;
      gap: 0.4rem;
      font-size: 0.75rem;
      color: var(--lex-primary);
    }
    .mag-tips-list {
      margin: 0;
      padding-left: 1.2rem;
      display: grid;
      gap: 0.3rem;
      font-size: 0.8rem;
      color: var(--text-secondary);
    }
    .mag-note-help { margin: 0; font-size: 0.77rem; color: var(--text-secondary); }
    .mag-textarea {
      width: 100%;
      border-radius: 8px;
      padding: 0.65rem;
      background: var(--bg-app);
      border: 1px solid var(--border-strong);
      color: var(--text-primary);
      font-family: inherit;
      font-size: 0.82rem;
      resize: vertical;
    }
    .mag-note-footer { display: flex; justify-content: flex-end; align-items: center; gap: 0.65rem; }
    .mag-note-ok { color: var(--lex-success); font-size: 0.8rem; font-weight: 600; }
    .mag-btn-primary {
      padding: 0.45rem 0.9rem;
      border-radius: 8px;
      background: var(--lex-primary);
      color: #fff;
      border: none;
      font-size: 0.8rem;
      font-weight: 600;
      cursor: pointer;
    }
    .mag-footer { display: flex; justify-content: flex-end; padding-top: 0.5rem; border-top: 1px solid var(--border-subtle); }
    .mag-btn-ghost {
      padding: 0.45rem 0.9rem;
      border-radius: 8px;
      background: transparent;
      border: 1px solid var(--border-strong);
      color: var(--text-secondary);
      font-size: 0.8rem;
      font-weight: 600;
      cursor: pointer;
    }
  `]
})
export class MagistradoModalComponent {
  readonly magistrado = input.required<PerfilMagistrado>();
  readonly notaTexto = input<string>('');
  readonly notaSalva = input<boolean>(false);

  readonly notaTextoChange = output<string>();
  readonly salvarNota = output<void>();
  readonly fechar = output<void>();
}
