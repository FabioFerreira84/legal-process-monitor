import { Component, Input, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { API_BASE_URL } from '../tokens/api-base-url.token';

interface ChecklistClasseTpu {
  codigoClasseTpu: number;
  nomeClasse: string;
  itens: Array<{ codigo: string; titulo: string; baseLegal: string; obrigatorio: boolean }>;
}

interface NotaInternaProcesso {
  id: string;
  autor: string;
  conteudo: string;
  versao: number;
  atualizadoEmUtc: string;
}

@Component({
  selector: 'app-produtividade-panel',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="prod-grid">
      <section class="prod-card">
        <div class="prod-head">
          <h3>Checklist Processual TPU/CNJ</h3>
          <select [(ngModel)]="classeSelecionada" (ngModelChange)="carregarChecklist()">
            <option [ngValue]="202">202 — Agravo de Instrumento</option>
            <option [ngValue]="7">7 — Procedimento Comum Cível</option>
            <option [ngValue]="120">120 — Mandado de Segurança</option>
            <option [ngValue]="159">159 — Execução de Título Extrajudicial</option>
            <option [ngValue]="198">198 — Apelação Cível</option>
            <option [ngValue]="985">985 — Reclamação Trabalhista</option>
            <option [ngValue]="1116">1116 — Execução Fiscal</option>
          </select>
        </div>
        @if (checklist(); as cl) {
          <ul class="prod-list">
            @for (item of cl.itens; track item.codigo) {
              <li class="prod-item">
                <span class="prod-tag" [class.req]="item.obrigatorio">{{ item.obrigatorio ? 'Obrigatório' : 'Opcional' }}</span>
                <div>
                  <strong>{{ item.titulo }}</strong>
                  <small>{{ item.baseLegal }}</small>
                </div>
              </li>
            }
          </ul>
        }
      </section>

      <section class="prod-card">
        <div class="prod-head">
          <h3>Notas Internas Versionadas</h3>
          <span class="prod-cnj">{{ cnj || 'Selecione um processo' }}</span>
        </div>
        <form class="prod-form" (ngSubmit)="salvarNota()">
          <input type="text" [(ngModel)]="novaNota" name="novaNota" placeholder="Registrar análise interna..." required />
          <button type="submit" class="prod-btn" [disabled]="!cnj">Salvar Nota</button>
        </form>
        <ul class="prod-list">
          @for (n of notas(); track n.id) {
            <li class="prod-item">
              <span class="prod-ver">v{{ n.versao }}</span>
              <div>
                <strong>{{ n.conteudo }}</strong>
                <small>{{ n.autor }} · {{ n.atualizadoEmUtc | date:'dd/MM/yyyy HH:mm' }}</small>
              </div>
            </li>
          } @empty {
            <p class="prod-empty">Nenhuma nota interna registrada para este processo.</p>
          }
        </ul>
      </section>
    </div>
  `,
  styles: [`
    .prod-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(320px, 1fr)); gap: 1rem; margin-top: 1rem; }
    .prod-card { display: flex; flex-direction: column; gap: 0.75rem; padding: 1.1rem; border-radius: 12px; background: #0f131c; border: 1px solid rgba(255,255,255,0.08); }
    .prod-head { display: flex; justify-content: space-between; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
    .prod-head h3 { margin: 0; font-size: 0.94rem; color: #f1f5f9; }
    .prod-cnj { font-size: 0.74rem; color: #c9a24b; }
    select, input { padding: 0.45rem 0.6rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.12); background: #090b10; color: #f1f5f9; font-size: 0.78rem; }
    .prod-form { display: flex; gap: 0.45rem; }
    .prod-form input { flex: 1; }
    .prod-btn { padding: 0.45rem 0.85rem; border-radius: 8px; border: 1px solid rgba(201,162,75,0.45); background: rgba(201,162,75,0.12); color: #e5c982; font-size: 0.78rem; font-weight: 600; cursor: pointer; }
    .prod-btn:disabled { opacity: 0.5; cursor: not-allowed; }
    .prod-list { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 0.45rem; }
    .prod-item { display: flex; gap: 0.55rem; align-items: flex-start; padding: 0.5rem 0.65rem; border-radius: 8px; background: #090b10; border: 1px solid rgba(255,255,255,0.06); }
    .prod-item strong { display: block; font-size: 0.8rem; color: #e2e8f0; }
    .prod-item small { font-size: 0.72rem; color: #94a3b8; }
    .prod-tag { font-size: 0.66rem; padding: 0.14rem 0.45rem; border-radius: 5px; background: rgba(148,163,184,0.16); color: #cbd5e1; white-space: nowrap; }
    .prod-tag.req { background: rgba(201,162,75,0.16); color: #e5c982; }
    .prod-ver { font-size: 0.68rem; font-weight: 700; color: #c9a24b; padding: 0.12rem 0.4rem; border-radius: 5px; border: 1px solid rgba(201,162,75,0.35); }
    .prod-empty { margin: 0; font-size: 0.76rem; color: #64748b; }
  `]
})
export class ProdutividadePanelComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  @Input({ required: true }) tenantId = 'escritorio-ferreira';
  @Input() cnj = '';

  classeSelecionada = 202;
  novaNota = '';
  readonly checklist = signal<ChecklistClasseTpu | null>(null);
  readonly notas = signal<NotaInternaProcesso[]>([]);

  private headers(): { headers: HttpHeaders } {
    return { headers: new HttpHeaders({ 'X-Tenant-Id': (this.tenantId || 'escritorio-ferreira').trim().toLowerCase() }) };
  }

  ngOnInit(): void {
    this.carregarChecklist();
    this.carregarNotas();
  }

  carregarChecklist(): void {
    this.http.get<ChecklistClasseTpu>(`${this.baseUrl}/produtividade/checklists-tpu/${this.classeSelecionada}`).subscribe({
      next: res => this.checklist.set(res),
      error: () => this.checklist.set(null)
    });
  }

  carregarNotas(): void {
    if (!this.cnj) {
      this.notas.set([]);
      return;
    }
    this.http.get<NotaInternaProcesso[]>(`${this.baseUrl}/produtividade/processos/${encodeURIComponent(this.cnj)}/notas`, this.headers()).subscribe({
      next: res => this.notas.set(res),
      error: () => this.notas.set([])
    });
  }

  salvarNota(): void {
    if (!this.cnj || !this.novaNota.trim()) return;
    this.http.post<NotaInternaProcesso>(
      `${this.baseUrl}/produtividade/processos/${encodeURIComponent(this.cnj)}/notas`,
      { conteudo: this.novaNota.trim() },
      this.headers()
    ).subscribe({
      next: () => {
        this.novaNota = '';
        this.carregarNotas();
      },
      error: () => undefined
    });
  }
}
