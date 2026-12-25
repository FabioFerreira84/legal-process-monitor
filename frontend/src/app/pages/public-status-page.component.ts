import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { HttpClient } from '@angular/common/http';

interface StatusPublico {
  numeroProcesso: string;
  tribunal: string;
  classe: string;
  statusAtual: string;
  resumoSimples: string;
  atualizadoEmUtc: string;
  expiraEmUtc: string;
  mensagemWhatsApp: string;
}

@Component({
  selector: 'app-public-status-page',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="pub-shell">
      <div class="pub-card">
        <div class="pub-top">
          <span class="pub-badge">Consulta segura • Somente leitura</span>
          <h1>Acompanhamento do Processo</h1>
        </div>

        @if (carregando()) {
          <p class="pub-muted">Carregando atualização oficial...</p>
        } @else if (erro()) {
          <div class="pub-error">{{ erro() }}</div>
        } @else if (status(); as s) {
          <div class="pub-grid">
            <div><small>Processo CNJ</small><strong class="lex-tabular">{{ s.numeroProcesso }}</strong></div>
            <div><small>Tribunal</small><strong>{{ s.tribunal }}</strong></div>
            <div><small>Classe</small><strong>{{ s.classe }}</strong></div>
            <div><small>Situação atual</small><strong class="ok">{{ s.statusAtual }}</strong></div>
          </div>
          <div class="pub-summary">
            <small>Resumo em linguagem simples</small>
            <p>{{ s.resumoSimples }}</p>
          </div>
          <button class="pub-btn" (click)="copiarResumo(s.mensagemWhatsApp)">
            {{ copiado() ? 'Resumo copiado!' : 'Copiar mensagem para WhatsApp' }}
          </button>
          <p class="pub-exp">Link válido até {{ s.expiraEmUtc | date:"dd/MM/yyyy 'às' HH:mm" }}</p>
        }
      </div>
    </div>
  `,
  styles: [`
    .pub-shell { min-height: 100vh; display: grid; place-items: center; padding: 1.25rem; background: var(--lex-bg-canvas, #090b10); }
    .pub-card { width: 100%; max-width: 560px; padding: 1.75rem; border-radius: 14px; background: var(--lex-bg-surface, #111520); border: 1px solid var(--lex-border, #1f2637); color: #f1f5f9; display: flex; flex-direction: column; gap: 1rem; }
    .pub-badge { display: inline-block; padding: 0.2rem 0.55rem; border-radius: 999px; font-size: 0.72rem; background: rgba(201, 162, 75, 0.14); color: #c9a24b; border: 1px solid rgba(201, 162, 75, 0.35); }
    .pub-top h1 { margin: 0.6rem 0 0; font-size: 1.3rem; }
    .pub-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: 0.75rem; }
    .pub-grid > div { padding: 0.7rem; border-radius: 9px; background: #090b10; border: 1px solid var(--lex-border, #1f2637); display: flex; flex-direction: column; gap: 0.2rem; }
    small { font-size: 0.7rem; color: #94a3b8; text-transform: uppercase; letter-spacing: 0.04em; }
    .ok { color: #34d399; }
    .pub-summary { padding: 0.85rem; border-radius: 9px; background: rgba(37, 99, 235, 0.1); border: 1px solid rgba(37, 99, 235, 0.3); }
    .pub-summary p { margin: 0.35rem 0 0; line-height: 1.45; }
    .pub-btn { padding: 0.7rem; border-radius: 9px; border: none; background: #10b981; color: #052e16; font-weight: 700; cursor: pointer; }
    .pub-exp, .pub-muted { font-size: 0.76rem; color: #94a3b8; text-align: center; margin: 0; }
    .pub-error { padding: 0.8rem; border-radius: 9px; background: rgba(239, 68, 68, 0.15); color: #fca5a5; border: 1px solid rgba(239, 68, 68, 0.35); }
  `]
})
export class PublicStatusPageComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly http = inject(HttpClient);
  private readonly baseUrl =
    typeof window !== 'undefined' && window.location.hostname === 'localhost'
      ? 'http://localhost:5000/api'
      : 'https://legal-process-monitor-api.onrender.com/api';

  readonly carregando = signal(true);
  readonly erro = signal<string | null>(null);
  readonly status = signal<StatusPublico | null>(null);
  readonly copiado = signal(false);

  ngOnInit(): void {
    const token = this.route.snapshot.paramMap.get('token') ?? '';
    this.http.get<StatusPublico>(`${this.baseUrl}/publico/status/${encodeURIComponent(token)}`).subscribe({
      next: data => {
        this.status.set(data);
        this.carregando.set(false);
      },
      error: () => {
        this.erro.set('Este link de consulta é inválido, expirou ou foi revogado pelo escritório.');
        this.carregando.set(false);
      }
    });
  }

  copiarResumo(texto: string): void {
    void navigator.clipboard?.writeText(texto);
    this.copiado.set(true);
    setTimeout(() => this.copiado.set(false), 2000);
  }
}
