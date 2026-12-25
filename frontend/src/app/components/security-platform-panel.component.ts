import { Component, Input, OnInit, OnChanges, SimpleChanges, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { API_BASE_URL } from '../tokens/api-base-url.token';
import { AuthService } from '../services/auth.service';

interface ApiKeyMeta {
  id: string;
  nome: string;
  prefixo: string;
  escopo: string;
  criadoEmUtc: string;
  revogadoEmUtc?: string | null;
  ultimoUsoEmUtc?: string | null;
}

interface StatusLinkMeta {
  id: string;
  numeroProcesso: string;
  tribunal: string;
  statusAtual: string;
  expiraEmUtc: string;
  revogadoEmUtc?: string | null;
}

interface RespostaAssistida {
  pergunta: string;
  encontrouFontes: boolean;
  resposta: string;
  citacoes: Array<{ tipoFonte: string; fonteId: string; titulo: string; trecho: string }>;
  avisoCompliance: string;
}

interface EventoAtividadeWorkspace {
  id: string;
  ator: string;
  acao: string;
  entidadeTipo: string;
  entidadeId?: string | null;
  detalhes?: string | null;
  criadoEmUtc: string;
}

interface ResultadoBackupSqlite {
  arquivo: string;
  tamanhoBytes: number;
  sha256: string;
  executadoEmUtc: string;
}

interface RegraAlertaDjen {
  id: string;
  palavraChave: string;
  tribunalFiltro?: string | null;
  prioridade: string;
  ativa: boolean;
}

@Component({
  selector: 'app-security-platform-panel',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="sec-shell">
      @if (modo === 'assistente') {
        <div class="sec-header">
          <div>
            <h2>Assistente com Fonte Obrigatória</h2>
            <p class="sec-sub">Consulta restrita aos dados deste workspace (LGPD). Sem fonte verificada, zero resposta inventada.</p>
          </div>
        </div>

        <form class="ask-form" (ngSubmit)="consultarAssistente()">
          <input type="text" [(ngModel)]="pergunta" name="pergunta" placeholder="Ex.: Alpha Logística, prescrição, agravo..." required />
          <button type="submit" class="btn-solid" [disabled]="carregando()">{{ carregando() ? 'Buscando...' : 'Consultar' }}</button>
        </form>

        @if (resposta(); as r) {
          <div class="answer-box" [class.miss]="!r.encontrouFontes">
            <p class="answer-text">{{ r.resposta }}</p>
            @if (r.citacoes.length > 0) {
              <div class="citations">
                @for (c of r.citacoes; track c.fonteId) {
                  <div class="cit-item">
                    <span class="cit-tag">{{ c.tipoFonte }}</span>
                    <strong>{{ c.titulo }}</strong>
                    <small>{{ c.trecho }}</small>
                  </div>
                }
              </div>
            }
            <p class="compliance-note">{{ r.avisoCompliance }}</p>
          </div>
        }
      }

      @if (modo === 'seguranca') {
        <div class="sec-header">
          <div>
            <h2>API & Segurança</h2>
            <p class="sec-sub">Gerencie chaves de integração (hash SHA-256) e Status Links revogáveis sem senha.</p>
          </div>
          <button class="btn-ghost" (click)="carregarTudo()">Atualizar</button>
        </div>

        @if (erro()) {
          <div class="sec-error">{{ erro() }}</div>
        }

        <div class="sec-section">
          <h3>API Keys do Workspace</h3>
          <form class="inline-form" (ngSubmit)="criarApiKey()">
            <input type="text" [(ngModel)]="novaKeyNome" name="keyNome" placeholder="Nome da integração (ex.: ERP Interno)" required />
            <button type="submit" class="btn-solid">Gerar API Key</button>
          </form>

          @if (chaveRecemCriada()) {
            <div class="secret-banner">
              <div>
                <small>Copie agora — exibida apenas uma vez</small>
                <code class="lex-tabular">{{ chaveRecemCriada() }}</code>
              </div>
              <button class="btn-ghost" (click)="copiar(chaveRecemCriada()!)">Copiar</button>
            </div>
          }

          <div class="list-rows">
            @for (k of apiKeys(); track k.id) {
              <div class="row-item">
                <div>
                  <strong>{{ k.nome }}</strong>
                  <small class="lex-tabular">{{ k.prefixo }}... · {{ k.escopo }}</small>
                </div>
                <span class="pill" [class.rev]="k.revogadoEmUtc">{{ k.revogadoEmUtc ? 'Revogada' : 'Ativa' }}</span>
                @if (!k.revogadoEmUtc) {
                  <button class="btn-del" (click)="revogarApiKey(k.id)">Revogar</button>
                }
              </div>
            } @empty {
              <p class="muted">Nenhuma API Key criada neste workspace.</p>
            }
          </div>
        </div>

        <div class="sec-section">
          <h3>Links de Acompanhamento (Cliente)</h3>
          <form class="grid-form" (ngSubmit)="criarStatusLink()">
            <input type="text" [(ngModel)]="slProcesso" name="slProc" placeholder="Número CNJ *" required />
            <input type="text" [(ngModel)]="slStatus" name="slStatus" placeholder="Situação atual *" required />
            <input type="text" [(ngModel)]="slResumo" name="slResumo" placeholder="Resumo em linguagem simples *" required />
            <button type="submit" class="btn-solid">Gerar Link</button>
          </form>

          @if (ultimoLinkMsg()) {
            <div class="secret-banner">
              <div>
                <small>Link gerado e pronto para WhatsApp</small>
                <code class="lex-tabular">{{ ultimoLinkUrl() }}</code>
              </div>
              <button class="btn-ghost" (click)="copiar(ultimoLinkMsg()!)">Copiar WhatsApp</button>
            </div>
          }

          <div class="list-rows">
            @for (s of statusLinks(); track s.id) {
              <div class="row-item">
                <div>
                  <strong class="lex-tabular">{{ s.numeroProcesso }}</strong>
                  <small>{{ s.statusAtual }} · expira {{ s.expiraEmUtc | date:'dd/MM/yyyy' }}</small>
                </div>
                <span class="pill" [class.rev]="s.revogadoEmUtc">{{ s.revogadoEmUtc ? 'Revogado' : 'Ativo' }}</span>
                @if (!s.revogadoEmUtc) {
                  <button class="btn-del" (click)="revogarStatusLink(s.id)">Revogar</button>
                }
              </div>
            } @empty {
              <p class="muted">Nenhum Status Link ativo neste workspace.</p>
            }
          </div>
        </div>
        <div class="sec-section">
          <div class="sec-row-head">
            <h3>Backup do Escritório (Cópia de Segurança)</h3>
            <button
              class="btn-solid"
              type="button"
              (click)="executarBackupSqlite()"
              [disabled]="gerandoBackup() || !ehAdmin()"
              [title]="ehAdmin() ? 'Gerar backup consistente com SHA-256' : 'Entre com uma conta Administrador para executar backups'"
            >
              {{ !ehAdmin() ? 'Requer login Administrador' : (gerandoBackup() ? 'Gerando backup...' : 'Executar Backup agora') }}
            </button>
          </div>
          @if (ultimoBackup(); as b) {
            <div class="secret-banner">
              <div>
                <small>{{ b.arquivo }} · {{ b.tamanhoBytes }} bytes · {{ b.executadoEmUtc | date:'dd/MM/yyyy HH:mm' }}</small>
                <code class="lex-tabular">SHA-256: {{ b.sha256 }}</code>
              </div>
              <button class="btn-ghost" (click)="copiar(b.sha256)">Copiar hash</button>
            </div>
          }
        </div>

        <div class="sec-section">
          <h3>Alertas de Publicações (Palavras-chave DJEN)</h3>
          <form class="grid-form" (ngSubmit)="criarRegraAlerta()">
            <input type="text" [(ngModel)]="novaRegraPalavra" name="regraPalavra" placeholder="Ex.: liminar, bloqueio, penhora..." required />
            <input type="text" [(ngModel)]="novaRegraTribunal" name="regraTrib" placeholder="Tribunal (opcional, ex.: TJSP)" />
            <button type="submit" class="btn-solid">Adicionar Regra</button>
          </form>
          <div class="list-rows">
            @for (r of regrasAlerta(); track r.id) {
              <div class="row-item">
                <div>
                  <strong>{{ r.palavraChave }}</strong>
                  <small>{{ r.tribunalFiltro || 'Todos os tribunais' }} · Prioridade {{ r.prioridade }}</small>
                </div>
                <button class="btn-del" (click)="removerRegraAlerta(r.id)">Remover</button>
              </div>
            } @empty {
              <p class="muted">Nenhuma regra de alerta DJEN configurada.</p>
            }
          </div>
        </div>

        <div class="sec-section">
          <h3>Histórico de Ações do Escritório</h3>
          <div class="list-rows">
            @for (ev of atividades(); track ev.id) {
              <div class="row-item">
                <div>
                  <strong>{{ ev.acao }} · {{ ev.entidadeTipo }}</strong>
                  <small>{{ ev.ator }}{{ ev.entidadeId ? ' · ' + ev.entidadeId : '' }}{{ ev.detalhes ? ' — ' + ev.detalhes : '' }}</small>
                </div>
                <span class="pill rev lex-tabular">{{ ev.criadoEmUtc | date:'dd/MM HH:mm' }}</span>
              </div>
            } @empty {
              <p class="muted">Nenhuma atividade registrada neste workspace ainda.</p>
            }
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .sec-shell { display: flex; flex-direction: column; gap: 1rem; padding: 1.25rem; background: #0f131c; border: 1px solid rgba(255,255,255,0.08); border-radius: 12px; }
    .sec-header { display: flex; justify-content: space-between; align-items: flex-start; gap: 0.75rem; flex-wrap: wrap; }
    .sec-header h2 { margin: 0; font-size: 1.15rem; color: #f1f5f9; }
    .sec-sub { margin: 0.2rem 0 0; font-size: 0.8rem; color: #94a3b8; }
    .sec-section { display: flex; flex-direction: column; gap: 0.65rem; padding: 1rem; border-radius: 10px; background: #0c0f16; border: 1px solid rgba(255,255,255,0.07); }
    .sec-section h3 { margin: 0; font-size: 0.9rem; color: #e2e8f0; }
    .sec-row-head { display: flex; justify-content: space-between; align-items: center; gap: 0.75rem; flex-wrap: wrap; }
    .ask-form, .inline-form { display: flex; gap: 0.5rem; flex-wrap: wrap; }
    .grid-form { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 0.5rem; }
    input { flex: 1; min-width: 180px; padding: 0.52rem 0.7rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.12); background: #090b10; color: #f1f5f9; font-size: 0.82rem; }
    .btn-solid { padding: 0.52rem 0.95rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.14); background: #2563eb; color: #fff; font-weight: 600; font-size: 0.8rem; cursor: pointer; white-space: nowrap; }
    .btn-ghost { padding: 0.42rem 0.8rem; border-radius: 8px; border: 1px solid rgba(255,255,255,0.14); background: rgba(255,255,255,0.04); color: #e2e8f0; font-size: 0.78rem; cursor: pointer; white-space: nowrap; }
    .btn-del { padding: 0.25rem 0.6rem; border-radius: 6px; border: 1px solid rgba(239,68,68,0.35); background: transparent; color: #fca5a5; font-size: 0.74rem; cursor: pointer; }
    .secret-banner { display: flex; justify-content: space-between; align-items: center; gap: 0.75rem; flex-wrap: wrap; padding: 0.7rem 0.85rem; border-radius: 8px; background: rgba(201,162,75,0.08); border: 1px solid rgba(201,162,75,0.35); }
    .secret-banner small { display: block; font-size: 0.7rem; color: #c9a24b; margin-bottom: 0.15rem; }
    .secret-banner code { font-size: 0.78rem; color: #f8fafc; word-break: break-all; }
    .list-rows { display: flex; flex-direction: column; gap: 0.45rem; }
    .row-item { display: flex; align-items: center; gap: 0.75rem; flex-wrap: wrap; padding: 0.6rem 0.75rem; border-radius: 8px; background: #090b10; border: 1px solid rgba(255,255,255,0.06); }
    .row-item > div { flex: 1; min-width: 180px; display: flex; flex-direction: column; gap: 0.12rem; }
    .row-item strong { font-size: 0.82rem; color: #f1f5f9; }
    .row-item small { font-size: 0.72rem; color: #94a3b8; }
    .pill { font-size: 0.7rem; padding: 0.16rem 0.5rem; border-radius: 6px; background: rgba(16,185,129,0.12); color: #34d399; }
    .pill.rev { background: rgba(255,255,255,0.06); color: #94a3b8; }
    .answer-box { padding: 0.85rem; border-radius: 9px; background: #0c0f16; border: 1px solid rgba(255,255,255,0.1); display: flex; flex-direction: column; gap: 0.65rem; }
    .answer-box.miss { border-color: rgba(201,162,75,0.3); }
    .answer-text { margin: 0; font-size: 0.86rem; color: #f1f5f9; }
    .citations { display: flex; flex-direction: column; gap: 0.45rem; }
    .cit-item { padding: 0.55rem 0.7rem; border-radius: 7px; background: #090b10; border: 1px solid rgba(255,255,255,0.07); display: flex; flex-direction: column; gap: 0.15rem; }
    .cit-tag { align-self: flex-start; font-size: 0.66rem; text-transform: uppercase; letter-spacing: 0.04em; color: #c9a24b; }
    .cit-item small { font-size: 0.75rem; color: #94a3b8; }
    .compliance-note, .muted { margin: 0; font-size: 0.75rem; color: #64748b; }
    .sec-error { padding: 0.6rem 0.8rem; border-radius: 8px; background: rgba(239,68,68,0.12); color: #fca5a5; border: 1px solid rgba(239,68,68,0.3); font-size: 0.8rem; }
  `]
})
export class SecurityPlatformPanelComponent implements OnInit, OnChanges {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly baseUrl = inject(API_BASE_URL);
  readonly ehAdmin = computed(() => this.auth.usuario()?.role === 'Admin');

  @Input({ required: true }) modo: 'seguranca' | 'assistente' = 'seguranca';
  @Input({ required: true }) tenantId = 'escritorio-ferreira';
  @Input() processoCnjSugerido = '';

  readonly apiKeys = signal<ApiKeyMeta[]>([]);
  readonly statusLinks = signal<StatusLinkMeta[]>([]);
  readonly atividades = signal<EventoAtividadeWorkspace[]>([]);
  readonly regrasAlerta = signal<RegraAlertaDjen[]>([]);
  readonly ultimoBackup = signal<ResultadoBackupSqlite | null>(null);
  readonly gerandoBackup = signal(false);
  novaRegraPalavra = '';
  novaRegraTribunal = '';
  readonly chaveRecemCriada = signal<string | null>(null);
  readonly ultimoLinkUrl = signal<string | null>(null);
  readonly ultimoLinkMsg = signal<string | null>(null);
  readonly resposta = signal<RespostaAssistida | null>(null);
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);

  novaKeyNome = '';
  slProcesso = '';
  slStatus = 'Em andamento';
  slResumo = '';
  pergunta = '';

  private headers(): { headers: HttpHeaders } {
    return { headers: new HttpHeaders({ 'X-Tenant-Id': (this.tenantId || 'escritorio-ferreira').trim().toLowerCase() }) };
  }

  ngOnInit(): void {
    this.slProcesso = this.processoCnjSugerido || '2101760-84.2025.8.26.0000';
    if (this.modo === 'seguranca') this.carregarTudo();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['tenantId'] && !changes['tenantId'].firstChange && this.modo === 'seguranca') {
      this.carregarTudo();
    }
    if (changes['processoCnjSugerido'] && this.processoCnjSugerido && !this.slProcesso) {
      this.slProcesso = this.processoCnjSugerido;
    }
  }

  carregarTudo(): void {
    this.erro.set(null);
    this.http.get<ApiKeyMeta[]>(`${this.baseUrl}/api-keys`, this.headers()).subscribe({
      next: data => this.apiKeys.set(data),
      error: () => this.erro.set('Erro ao carregar API Keys.')
    });
    this.http.get<StatusLinkMeta[]>(`${this.baseUrl}/status-links`, this.headers()).subscribe({
      next: data => this.statusLinks.set(data),
      error: () => this.erro.set('Erro ao carregar Status Links.')
    });
    this.http.get<EventoAtividadeWorkspace[]>(`${this.baseUrl}/governanca/atividades?limite=25`, this.headers()).subscribe({
      next: data => this.atividades.set(data),
      error: () => undefined
    });
    this.http.get<RegraAlertaDjen[]>(`${this.baseUrl}/alertas-djen`, this.headers()).subscribe({
      next: data => this.regrasAlerta.set(data),
      error: () => undefined
    });
  }

  criarRegraAlerta(): void {
    if (!this.novaRegraPalavra.trim()) return;
    this.http.post<RegraAlertaDjen>(
      `${this.baseUrl}/alertas-djen`,
      { palavraChave: this.novaRegraPalavra.trim(), tribunalFiltro: this.novaRegraTribunal.trim() || null },
      this.headers()
    ).subscribe({
      next: () => {
        this.novaRegraPalavra = '';
        this.novaRegraTribunal = '';
        this.carregarTudo();
      },
      error: () => this.erro.set('Não foi possível criar a regra de alerta.')
    });
  }

  removerRegraAlerta(id: string): void {
    this.http.delete(`${this.baseUrl}/alertas-djen/${encodeURIComponent(id)}`, this.headers()).subscribe({
      next: () => this.carregarTudo(),
      error: () => this.erro.set('Erro ao remover regra de alerta.')
    });
  }

  executarBackupSqlite(): void {
    if (this.gerandoBackup()) return;
    this.gerandoBackup.set(true);
    this.erro.set(null);
    this.http.post<ResultadoBackupSqlite>(`${this.baseUrl}/governanca/backup-sqlite`, {}, this.headers()).subscribe({
      next: res => {
        this.ultimoBackup.set(res);
        this.gerandoBackup.set(false);
        this.carregarTudo();
      },
      error: err => {
        this.erro.set(err?.error?.detail || 'Falha ao executar backup do SQLite.');
        this.gerandoBackup.set(false);
      }
    });
  }

  criarApiKey(): void {
    if (!this.novaKeyNome.trim()) return;
    this.http.post<{ chaveUnica: string }>(`${this.baseUrl}/api-keys`, { nome: this.novaKeyNome.trim() }, this.headers()).subscribe({
      next: res => {
        this.chaveRecemCriada.set(res.chaveUnica);
        this.novaKeyNome = '';
        this.carregarTudo();
      },
      error: () => this.erro.set('Não foi possível criar a API Key.')
    });
  }

  revogarApiKey(id: string): void {
    this.http.delete(`${this.baseUrl}/api-keys/${encodeURIComponent(id)}`, this.headers()).subscribe({
      next: () => this.carregarTudo(),
      error: () => this.erro.set('Erro ao revogar API Key.')
    });
  }

  criarStatusLink(): void {
    if (!this.slProcesso.trim() || !this.slResumo.trim()) return;
    this.http.post<{ tokenUnico: string; mensagemWhatsApp: string }>(
      `${this.baseUrl}/status-links`,
      {
        numeroProcesso: this.slProcesso.trim(),
        tribunal: 'TJSP',
        classe: 'Processo Judicial',
        statusAtual: this.slStatus.trim() || 'Em andamento',
        resumoSimples: this.slResumo.trim(),
        validadeDias: 30
      },
      this.headers()
    ).subscribe({
      next: res => {
        const origin = typeof window !== 'undefined' ? window.location.origin : '';
        this.ultimoLinkUrl.set(`${origin}/status/${res.tokenUnico}`);
        this.ultimoLinkMsg.set(`${res.mensagemWhatsApp}\n${origin}/status/${res.tokenUnico}`);
        this.slResumo = '';
        this.carregarTudo();
      },
      error: () => this.erro.set('Erro ao gerar Status Link.')
    });
  }

  revogarStatusLink(id: string): void {
    this.http.delete(`${this.baseUrl}/status-links/${encodeURIComponent(id)}`, this.headers()).subscribe({
      next: () => this.carregarTudo(),
      error: () => this.erro.set('Erro ao revogar Status Link.')
    });
  }

  consultarAssistente(): void {
    if (!this.pergunta.trim()) return;
    this.carregando.set(true);
    this.http.post<RespostaAssistida>(`${this.baseUrl}/assistente/consultar`, { pergunta: this.pergunta.trim() }, this.headers()).subscribe({
      next: res => {
        this.resposta.set(res);
        this.carregando.set(false);
      },
      error: () => {
        this.erro.set('Erro ao consultar o assistente.');
        this.carregando.set(false);
      }
    });
  }

  copiar(texto: string): void {
    void navigator.clipboard?.writeText(texto);
  }
}
