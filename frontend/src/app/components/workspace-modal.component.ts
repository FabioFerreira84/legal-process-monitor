import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

export interface WorkspacePresetOption {
  id: string;
  nome: string;
  oab: string;
}

@Component({
  selector: 'app-workspace-modal',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="modal-backdrop animate-fade-in" (click)="fechar.emit()">
      <div class="magistrado-modal-card animate-slide-up ws-modal" (click)="$event.stopPropagation()">
        <div class="modal-close-header">
          <span class="modal-badge-court">MULTI-TENANT SaaS • ISOLAMENTO POR ESCRITÓRIO (SQLITE WAL)</span>
          <button class="close-btn" (click)="fechar.emit()" type="button" aria-label="Fechar modal">×</button>
        </div>

        <section class="ws-section">
          <h4 class="ws-title">1. Alternar Escritório Ativo (Tenant Isolation)</h4>
          <p class="ws-desc">
            Cada escritório possui Watchlist, Notas, Suspensões, Kanban e Radar DJEN isolados por <code>X-Tenant-Id</code>:
          </p>
          <div class="ws-presets">
            @for (ws of presets; track ws.id) {
              <button
                type="button"
                class="ws-preset-btn"
                [class.active]="tenantIdAtivo === ws.id"
                (click)="selecionarTenant.emit(ws.id)"
              >
                <strong>{{ ws.nome }}</strong>
                <span>Tenant: {{ ws.id }} • OAB: {{ ws.oab }}</span>
              </button>
            }
          </div>

          <div class="ws-new-row">
            <input
              type="text"
              class="ws-input"
              [ngModel]="novoTenantId"
              (ngModelChange)="novoTenantIdChange.emit($event)"
              placeholder="Novo Tenant ID (ex: silva-advogados)"
            />
            <input
              type="text"
              class="ws-input ws-input-wide"
              [ngModel]="novoTenantNome"
              (ngModelChange)="novoTenantNomeChange.emit($event)"
              placeholder="Nome do Escritório"
            />
            <button type="button" class="ws-btn-primary" (click)="criarTenant.emit()">
              + Criar / Acessar
            </button>
          </div>
        </section>

        <section class="ws-section ws-section-divider">
          <h4 class="ws-title">2. OABs Monitoradas & Alertas ({{ tenantIdAtivo }})</h4>
          <div class="ws-fields">
            <div>
              <label class="ws-label">Nome Institucional do Escritório</label>
              <input
                type="text"
                class="ws-input ws-input-full"
                [ngModel]="nomeEscritorio"
                (ngModelChange)="nomeEscritorioChange.emit($event)"
              />
            </div>
            <div>
              <label class="ws-label">Inscrições OAB para Radar DJEN (separadas por vírgula)</label>
              <input
                type="text"
                class="ws-input ws-input-full"
                [ngModel]="novoTenantOab"
                (ngModelChange)="novoTenantOabChange.emit($event)"
                placeholder="Ex: 238470/SP, 131627/SP"
              />
            </div>
            <div>
              <label class="ws-label">Webhook Corporativo HTTPS (Slack / Teams / Discord / N8N)</label>
              <input
                type="url"
                class="ws-input ws-input-full"
                [ngModel]="webhookUrl"
                (ngModelChange)="webhookUrlChange.emit($event)"
                placeholder="https://hooks.slack.com/services/..."
              />
            </div>
          </div>

          @if (feedback) {
            <div class="ws-feedback">{{ feedback }}</div>
          }

          <div class="ws-footer">
            <div class="ws-footer-group">
              <button type="button" class="ws-btn-secondary" (click)="exportarBackup.emit()">
                Exportar Backup (.JSON)
              </button>
              <label class="ws-btn-upload">
                Restaurar Backup (.JSON)
                <input type="file" accept=".json,application/json" (change)="importarBackup.emit($event)" hidden />
              </label>
            </div>
            <div class="ws-footer-group">
              <button type="button" class="ws-btn-save" (click)="salvar.emit()" [disabled]="salvando">
                {{ salvando ? 'Salvando...' : 'Salvar Configurações' }}
              </button>
              <button class="btn-close-modal" (click)="fechar.emit()" type="button">Fechar</button>
            </div>
          </div>
        </section>
      </div>
    </div>
  `,
  styles: [`
    .ws-section { margin-bottom: 16px; }
    .ws-section-divider { border-top: 1px solid rgba(255,255,255,0.1); padding-top: 14px; margin-bottom: 0; }
    .ws-title { color: #f8fafc; margin: 0 0 6px; font-size: 0.94rem; }
    .ws-desc { font-size: 0.8rem; color: #94a3b8; margin: 0 0 10px; }
    .ws-presets { display: flex; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
    .ws-preset-btn { padding: 8px 12px; border-radius: 8px; border: 1px solid rgba(255,255,255,0.14); background: rgba(15,23,42,0.8); color: #f8fafc; font-size: 0.8rem; cursor: pointer; text-align: left; }
    .ws-preset-btn.active { background: rgba(79,70,229,0.32); border-color: #6366f1; }
    .ws-preset-btn span { display: block; font-size: 0.72rem; color: #94a3b8; margin-top: 2px; }
    .ws-new-row { display: flex; flex-wrap: wrap; gap: 8px; padding: 10px; border-radius: 8px; background: rgba(15,23,42,0.6); border: 1px solid rgba(255,255,255,0.08); }
    .ws-fields { display: grid; gap: 10px; margin-bottom: 12px; }
    .ws-label { display: block; font-size: 0.76rem; color: #94a3b8; margin-bottom: 4px; }
    .ws-input { flex: 1; min-width: 160px; padding: 7px 10px; border-radius: 6px; background: #0f172a; border: 1px solid rgba(255,255,255,0.16); color: #f8fafc; font-size: 0.8rem; }
    .ws-input-wide { min-width: 180px; }
    .ws-input-full { width: 100%; box-sizing: border-box; padding: 8px 10px; font-size: 0.82rem; }
    .ws-btn-primary { padding: 7px 14px; border-radius: 6px; background: #2563eb; border: none; color: #fff; font-size: 0.8rem; font-weight: 600; cursor: pointer; }
    .ws-feedback { margin-bottom: 10px; padding: 8px 12px; border-radius: 6px; background: rgba(16,185,129,0.16); border: 1px solid rgba(16,185,129,0.4); color: #6ee7b7; font-size: 0.8rem; }
    .ws-footer { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px; }
    .ws-footer-group { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
    .ws-btn-secondary { padding: 8px 14px; border-radius: 8px; background: rgba(59,130,246,0.18); border: 1px solid rgba(59,130,246,0.45); color: #93c5fd; font-weight: 600; font-size: 0.78rem; cursor: pointer; }
    .ws-btn-upload { padding: 8px 14px; border-radius: 8px; background: rgba(139,92,246,0.18); border: 1px solid rgba(139,92,246,0.45); color: #ddd6fe; font-weight: 600; font-size: 0.78rem; cursor: pointer; display: inline-flex; align-items: center; }
    .ws-btn-save { padding: 8px 16px; border-radius: 8px; background: #10b981; border: none; color: #052e16; font-weight: 700; font-size: 0.82rem; cursor: pointer; }
    .ws-btn-save:disabled { opacity: 0.6; cursor: not-allowed; }
  `]
})
export class WorkspaceModalComponent {
  @Input({ required: true }) presets: WorkspacePresetOption[] = [];
  @Input({ required: true }) tenantIdAtivo = '';
  @Input() novoTenantId = '';
  @Input() novoTenantNome = '';
  @Input() nomeEscritorio = '';
  @Input() novoTenantOab = '';
  @Input() webhookUrl = '';
  @Input() feedback: string | null = null;
  @Input() salvando = false;

  @Output() fechar = new EventEmitter<void>();
  @Output() selecionarTenant = new EventEmitter<string>();
  @Output() novoTenantIdChange = new EventEmitter<string>();
  @Output() novoTenantNomeChange = new EventEmitter<string>();
  @Output() criarTenant = new EventEmitter<void>();
  @Output() nomeEscritorioChange = new EventEmitter<string>();
  @Output() novoTenantOabChange = new EventEmitter<string>();
  @Output() webhookUrlChange = new EventEmitter<string>();
  @Output() exportarBackup = new EventEmitter<void>();
  @Output() importarBackup = new EventEmitter<Event>();
  @Output() salvar = new EventEmitter<void>();
}
