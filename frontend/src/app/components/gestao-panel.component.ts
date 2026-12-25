import { Component, Input, OnInit, OnChanges, SimpleChanges, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ProcessoService } from '../services/processo.service';
import { LegalOpsRealtimeService } from '../services/legalops-realtime.service';
import {
  ContatoComercial,
  LancamentoFinanceiro,
  RentabilidadeProcesso,
  ResumoFinanceiroEscritorio,
  StatusLancamentoFinanceiro,
  TipoContatoComercial,
  TipoLancamentoFinanceiro
} from '../models/gestao.model';

@Component({
  selector: 'app-gestao-panel',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="gestao-shell">
      @if (modo === 'contatos') {
        <div class="gestao-header">
          <div>
            <h2>Clientes & Fornecedores</h2>
            <p class="gestao-sub">Cadastre clientes, peritos, correspondentes e cartórios vinculados aos processos do escritório.</p>
          </div>
          <div class="filtro-pills">
            <button [class.active]="filtroTipo() === 'todos'" (click)="filtroTipo.set('todos')">Todos ({{ contatos().length }})</button>
            <button [class.active]="filtroTipo() === 'clientes'" (click)="filtroTipo.set('clientes')">Clientes ({{ totalClientes() }})</button>
            <button [class.active]="filtroTipo() === 'fornecedores'" (click)="filtroTipo.set('fornecedores')">Fornecedores ({{ totalFornecedores() }})</button>
          </div>
        </div>

        <form class="gestao-form" (ngSubmit)="salvarContato()">
          <select [(ngModel)]="novoContatoTipo" name="tipo">
            <option [ngValue]="0">Cliente</option>
            <option [ngValue]="1">Fornecedor</option>
          </select>
          <input type="text" [(ngModel)]="novoContatoNome" name="nome" placeholder="Nome / Razão Social *" required />
          <input type="text" [(ngModel)]="novoContatoDoc" name="doc" placeholder="CPF / CNPJ" />
          <input type="email" [(ngModel)]="novoContatoEmail" name="email" placeholder="E-mail" />
          <input type="text" [(ngModel)]="novoContatoTel" name="tel" placeholder="Telefone" />
          <input type="text" [(ngModel)]="novoContatoProc" name="proc" placeholder="Nº CNJ vinculado" />
          <button type="submit" class="btn-primary" [disabled]="salvando()">+ Salvar</button>
        </form>

        @if (erro()) {
          <div class="gestao-error">{{ erro() }}</div>
        }

        @if (rentabilidade().length > 0) {
          <div class="rent-block">
            <h3 class="rent-title">Rentabilidade por Processo (Margem Real)</h3>
            <div class="gestao-table-wrap">
              <table class="gestao-table">
                <thead>
                  <tr>
                    <th>Processo CNJ</th>
                    <th>Receitas</th>
                    <th>Custas / Desp.</th>
                    <th>Margem Real</th>
                    <th>Margem %</th>
                    <th>Projetada</th>
                  </tr>
                </thead>
                <tbody>
                  @for (p of rentabilidade(); track p.numeroProcesso) {
                    <tr>
                      <td data-label="Processo CNJ" class="mono"><strong>{{ p.numeroProcesso }}</strong></td>
                      <td data-label="Receitas" class="mono">{{ p.receitasPagas | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                      <td data-label="Custas / Desp." class="mono">{{ p.despesasPagas | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                      <td data-label="Margem Real" class="mono">
                        <strong [style.color]="p.margemRealizada >= 0 ? '#34d399' : '#f87171'">
                          {{ p.margemRealizada | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}
                        </strong>
                      </td>
                      <td data-label="Margem %">
                        <span class="badge" [class.cli]="(p.percentualMargemRealizada ?? 0) >= 0" [class.forn]="(p.percentualMargemRealizada ?? 0) < 0">
                          {{ p.percentualMargemRealizada !== null && p.percentualMargemRealizada !== undefined ? (p.percentualMargemRealizada + '%') : '—' }}
                        </span>
                      </td>
                      <td data-label="Projetada" class="mono">{{ p.margemProjetada | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        }

        <div class="gestao-table-wrap">
          <table class="gestao-table">
            <thead>
              <tr>
                <th>Tipo</th>
                <th>Nome</th>
                <th>Documento</th>
                <th>Contato</th>
                <th>Processo CNJ</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (c of contatosFiltrados(); track c.id) {
                <tr>
                  <td data-label="Tipo">
                    <span class="badge" [class.cli]="c.tipo === 0" [class.forn]="c.tipo === 1">
                      {{ c.tipo === 0 ? 'Cliente' : 'Fornecedor' }}
                    </span>
                  </td>
                  <td data-label="Nome"><strong>{{ c.nome }}</strong></td>
                  <td data-label="Documento" class="mono">{{ c.documento || '—' }}</td>
                  <td data-label="Contato">{{ c.email || c.telefone || '—' }}</td>
                  <td data-label="Processo CNJ" class="mono">{{ c.numeroProcessoPrincipal || '—' }}</td>
                  <td class="actions-cell" data-label="Ação">
                    <button class="btn-del" (click)="removerContato(c.id)" title="Remover">Remover</button>
                  </td>
                </tr>
              } @empty {
                <tr><td colspan="6" class="empty">Nenhum contato cadastrado neste workspace.</td></tr>
              }
            </tbody>
          </table>
        </div>
      }

      @if (modo === 'financeiro') {
        <div class="gestao-header">
          <div>
            <h2>Financeiro Jurídico</h2>
            <p class="gestao-sub">Honorários, custas e despesas vinculadas a Clientes, Fornecedores e Processos CNJ.</p>
          </div>
          <button class="btn-refresh" (click)="carregarTudo()">Atualizar</button>
        </div>

        @if (resumo(); as r) {
          <div class="kpi-grid">
            <div class="kpi-card green">
              <span class="kpi-label">Receitas Pagas</span>
              <strong class="kpi-val">{{ r.totalReceitasPagas | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
            </div>
            <div class="kpi-card amber">
              <span class="kpi-label">A Receber</span>
              <strong class="kpi-val">{{ r.totalReceitasPendentes | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
            </div>
            <div class="kpi-card red">
              <span class="kpi-label">Despesas / Custas</span>
              <strong class="kpi-val">{{ r.totalDespesasPagas | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
            </div>
            <div class="kpi-card blue">
              <span class="kpi-label">Saldo Realizado</span>
              <strong class="kpi-val">{{ r.saldoRealizado | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong>
            </div>
          </div>
        }

        <form class="gestao-form" (ngSubmit)="salvarLancamento()">
          <select [(ngModel)]="novoLancTipo" name="ltipo">
            <option [ngValue]="0">Receita</option>
            <option [ngValue]="1">Despesa</option>
          </select>
          <select [(ngModel)]="novoLancStatus" name="lstatus">
            <option [ngValue]="0">Pendente</option>
            <option [ngValue]="1">Pago</option>
          </select>
          <input type="text" [(ngModel)]="novoLancDesc" name="ldesc" placeholder="Descrição *" required />
          <input type="number" step="0.01" min="0.01" [(ngModel)]="novoLancValor" name="lvalor" placeholder="Valor (R$) *" required />
          <input type="date" [(ngModel)]="novoLancVenc" name="lvenc" required />
          <select [(ngModel)]="novoLancContatoId" name="lcontato">
            <option value="">Sem vínculo de contato</option>
            @for (c of contatos(); track c.id) {
              <option [value]="c.id">{{ c.tipo === 0 ? '[C]' : '[F]' }} {{ c.nome }}</option>
            }
          </select>
          <input type="text" [(ngModel)]="novoLancProc" name="lproc" placeholder="Nº CNJ" />
          <button type="submit" class="btn-primary" [disabled]="salvando()">+ Lançar</button>
        </form>

        @if (erro()) {
          <div class="gestao-error">{{ erro() }}</div>
        }

        @if (rentabilidade().length > 0) {
          <div class="rent-block">
            <h3 class="rent-title">Rentabilidade por Processo (Margem Real)</h3>
            <div class="gestao-table-wrap">
              <table class="gestao-table">
                <thead>
                  <tr>
                    <th>Processo CNJ</th>
                    <th>Receitas</th>
                    <th>Custas / Desp.</th>
                    <th>Margem Real</th>
                    <th>Margem %</th>
                    <th>Projetada</th>
                  </tr>
                </thead>
                <tbody>
                  @for (p of rentabilidade(); track p.numeroProcesso) {
                    <tr>
                      <td data-label="Processo CNJ" class="mono"><strong>{{ p.numeroProcesso }}</strong></td>
                      <td data-label="Receitas" class="mono">{{ p.receitasPagas | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                      <td data-label="Custas / Desp." class="mono">{{ p.despesasPagas | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                      <td data-label="Margem Real" class="mono">
                        <strong [style.color]="p.margemRealizada >= 0 ? '#34d399' : '#f87171'">
                          {{ p.margemRealizada | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}
                        </strong>
                      </td>
                      <td data-label="Margem %">
                        <span class="badge" [class.cli]="(p.percentualMargemRealizada ?? 0) >= 0" [class.forn]="(p.percentualMargemRealizada ?? 0) < 0">
                          {{ p.percentualMargemRealizada !== null && p.percentualMargemRealizada !== undefined ? (p.percentualMargemRealizada + '%') : '—' }}
                        </span>
                      </td>
                      <td data-label="Projetada" class="mono">{{ p.margemProjetada | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        }

        <div class="gestao-table-wrap">
          <table class="gestao-table">
            <thead>
              <tr>
                <th>Tipo</th>
                <th>Descrição</th>
                <th>Vínculo</th>
                <th>Vencimento</th>
                <th>Status</th>
                <th>Valor</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (l of lancamentos(); track l.id) {
                <tr>
                  <td data-label="Tipo">
                    <span class="badge" [class.cli]="l.tipo === 0" [class.forn]="l.tipo === 1">
                      {{ l.tipo === 0 ? 'Receita' : 'Despesa' }}
                    </span>
                  </td>
                  <td data-label="Descrição"><strong>{{ l.descricao }}</strong></td>
                  <td data-label="Vínculo">{{ l.contatoNome || l.numeroProcesso || '—' }}</td>
                  <td data-label="Vencimento" class="mono">{{ l.dataVencimento }}</td>
                  <td data-label="Status">
                    <span class="status-pill" [class.pago]="l.status === 1" [class.pend]="l.status === 0">
                      {{ l.status === 1 ? 'Pago' : l.status === 0 ? 'Pendente' : 'Cancelado' }}
                    </span>
                  </td>
                  <td data-label="Valor" class="mono"><strong>{{ l.valor | currency:'BRL':'symbol':'1.2-2':'pt-BR' }}</strong></td>
                  <td class="actions-cell" data-label="Ação">
                    <button class="btn-del" (click)="removerLancamento(l.id)">Remover</button>
                  </td>
                </tr>
              } @empty {
                <tr><td colspan="7" class="empty">Nenhum lançamento financeiro registrado.</td></tr>
              }
            </tbody>
          </table>
        </div>
      }
    </div>
  `,
  styles: [`
    .gestao-shell { display: flex; flex-direction: column; gap: 1rem; padding: 1.25rem; background: rgba(15, 23, 42, 0.72); border: 1px solid rgba(148, 163, 184, 0.16); border-radius: 14px; }
    .gestao-header { display: flex; justify-content: space-between; align-items: flex-start; flex-wrap: wrap; gap: 0.75rem; }
    .gestao-header h2 { margin: 0; font-size: 1.2rem; color: #f8fafc; }
    .gestao-sub { margin: 0.25rem 0 0; font-size: 0.82rem; color: #94a3b8; }
    .filtro-pills { display: flex; gap: 0.4rem; }
    .filtro-pills button, .btn-refresh { padding: 0.4rem 0.75rem; border-radius: 8px; border: 1px solid rgba(148, 163, 184, 0.25); background: rgba(30, 41, 59, 0.7); color: #cbd5e1; font-size: 0.78rem; cursor: pointer; }
    .filtro-pills button.active { background: #4f46e5; border-color: #6366f1; color: #fff; }
    .gestao-form { display: grid; grid-template-columns: repeat(auto-fit, minmax(150px, 1fr)); gap: 0.55rem; background: rgba(2, 6, 23, 0.45); padding: 0.85rem; border-radius: 10px; border: 1px solid rgba(148, 163, 184, 0.12); }
    .gestao-form input, .gestao-form select { padding: 0.5rem 0.65rem; border-radius: 8px; border: 1px solid rgba(148, 163, 184, 0.25); background: #0f172a; color: #f8fafc; font-size: 0.82rem; }
    .btn-primary { padding: 0.5rem 0.9rem; border-radius: 8px; border: none; background: linear-gradient(135deg, #4f46e5, #6366f1); color: #fff; font-weight: 600; cursor: pointer; font-size: 0.82rem; }
    .btn-primary:disabled { opacity: 0.6; cursor: not-allowed; }
    .gestao-error { padding: 0.6rem 0.85rem; border-radius: 8px; background: rgba(239, 68, 68, 0.15); border: 1px solid rgba(239, 68, 68, 0.35); color: #fca5a5; font-size: 0.82rem; }
    .kpi-grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 0.75rem; }
    .kpi-card { padding: 0.85rem 1rem; border-radius: 10px; background: rgba(2, 6, 23, 0.5); border: 1px solid rgba(148, 163, 184, 0.16); display: flex; flex-direction: column; gap: 0.25rem; min-width: 0; }
    .kpi-label { font-size: 0.72rem; color: #94a3b8; text-transform: uppercase; letter-spacing: 0.04em; }
    .kpi-val { font-size: 1.05rem; color: #f8fafc; font-family: 'JetBrains Mono', monospace; white-space: nowrap; }
    .kpi-card.green .kpi-val { color: #34d399; }
    .kpi-card.amber .kpi-val { color: #fbbf24; }
    .kpi-card.red .kpi-val { color: #f87171; }
    .kpi-card.blue .kpi-val { color: #60a5fa; }
    .gestao-table-wrap { width: 100%; overflow-x: auto; }
    .gestao-table { width: 100%; border-collapse: collapse; font-size: 0.8rem; table-layout: auto; }
    .gestao-table th, .gestao-table td { text-align: left; padding: 0.55rem 0.5rem; border-bottom: 1px solid rgba(148, 163, 184, 0.12); color: #e2e8f0; word-break: break-word; }
    .gestao-table th { color: #94a3b8; font-weight: 600; font-size: 0.72rem; text-transform: uppercase; white-space: nowrap; }
    .mono { font-family: 'JetBrains Mono', monospace; font-size: 0.75rem; }
    .badge { display: inline-block; padding: 0.2rem 0.5rem; border-radius: 999px; font-size: 0.72rem; font-weight: 600; }
    .badge.cli { background: rgba(16, 185, 129, 0.15); color: #34d399; }
    .badge.forn { background: rgba(245, 158, 11, 0.15); color: #fbbf24; }
    .status-pill { padding: 0.18rem 0.5rem; border-radius: 999px; font-size: 0.72rem; }
    .status-pill.pago { background: rgba(16, 185, 129, 0.15); color: #34d399; }
    .status-pill.pend { background: rgba(245, 158, 11, 0.15); color: #fbbf24; }
    .btn-del { padding: 0.25rem 0.55rem; border-radius: 6px; border: 1px solid rgba(239, 68, 68, 0.35); background: transparent; color: #fca5a5; font-size: 0.74rem; cursor: pointer; white-space: nowrap; }
    .actions-cell { text-align: right; white-space: nowrap; }
    .empty { text-align: center; color: #64748b; padding: 1.5rem !important; }
    .rent-block { padding: 0.9rem; border-radius: 10px; background: rgba(2, 6, 23, 0.38); border: 1px solid rgba(52, 211, 153, 0.22); }
    .rent-title { margin: 0 0 0.65rem; font-size: 0.88rem; color: #34d399; letter-spacing: 0.02em; }

    @media (max-width: 1120px) {
      .kpi-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
      .gestao-shell { padding: 1rem; }
      .gestao-table th, .gestao-table td { padding: 0.48rem 0.35rem; font-size: 0.75rem; }
      .mono { font-size: 0.7rem; }
    }

    @media (max-width: 767px) {
      .kpi-grid { grid-template-columns: 1fr; }
      .gestao-form { grid-template-columns: 1fr; }
      .gestao-table thead { display: none; }
      .gestao-table, .gestao-table tbody, .gestao-table tr, .gestao-table td { display: block; width: 100%; }
      .gestao-table tr { margin-bottom: 0.75rem; padding: 0.65rem; border: 1px solid rgba(148, 163, 184, 0.2); border-radius: 10px; background: rgba(2, 6, 23, 0.45); }
      .gestao-table td { display: flex; justify-content: space-between; align-items: center; gap: 0.75rem; border-bottom: 1px dashed rgba(148, 163, 184, 0.12); padding: 0.4rem 0.25rem; text-align: right; }
      .gestao-table td:last-child { border-bottom: none; }
      .gestao-table td::before { content: attr(data-label); font-size: 0.7rem; font-weight: 600; color: #94a3b8; text-transform: uppercase; text-align: left; }
      .gestao-table td.empty::before { content: none; }
      .actions-cell { justify-content: flex-end; }
    }
  `]
})
export class GestaoPanelComponent implements OnInit, OnChanges {
  private readonly processoService = inject(ProcessoService);
  private readonly realtime = inject(LegalOpsRealtimeService);

  @Input({ required: true }) modo: 'contatos' | 'financeiro' = 'contatos';
  @Input({ required: true }) tenantId = 'escritorio-ferreira';
  @Input() processoCnjSugerido = '';

  readonly contatos = signal<ContatoComercial[]>([]);
  readonly lancamentos = signal<LancamentoFinanceiro[]>([]);
  readonly resumo = signal<ResumoFinanceiroEscritorio | null>(null);
  readonly rentabilidade = signal<RentabilidadeProcesso[]>([]);
  readonly filtroTipo = signal<'todos' | 'clientes' | 'fornecedores'>('todos');
  readonly salvando = signal(false);
  readonly erro = signal<string | null>(null);

  readonly totalClientes = computed(() => this.contatos().filter(c => c.tipo === 0).length);
  readonly totalFornecedores = computed(() => this.contatos().filter(c => c.tipo === 1).length);
  readonly contatosFiltrados = computed(() => {
    const f = this.filtroTipo();
    if (f === 'clientes') return this.contatos().filter(c => c.tipo === 0);
    if (f === 'fornecedores') return this.contatos().filter(c => c.tipo === 1);
    return this.contatos();
  });

  // Form contato
  novoContatoTipo: TipoContatoComercial = 0;
  novoContatoNome = '';
  novoContatoDoc = '';
  novoContatoEmail = '';
  novoContatoTel = '';
  novoContatoProc = '';

  // Form lancamento
  novoLancTipo: TipoLancamentoFinanceiro = 0;
  novoLancStatus: StatusLancamentoFinanceiro = 0;
  novoLancDesc = '';
  novoLancValor: number | null = null;
  novoLancVenc = new Date().toISOString().slice(0, 10);
  novoLancContatoId = '';
  novoLancProc = '';

  ngOnInit(): void {
    this.novoContatoProc = this.processoCnjSugerido || '';
    this.novoLancProc = this.processoCnjSugerido || '';
    this.carregarTudo();
    void this.realtime.conectar(this.tenantId);
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['tenantId'] && !changes['tenantId'].firstChange) {
      this.carregarTudo();
      void this.realtime.conectar(this.tenantId);
    }
    if (changes['processoCnjSugerido'] && this.processoCnjSugerido) {
      if (!this.novoContatoProc) this.novoContatoProc = this.processoCnjSugerido;
      if (!this.novoLancProc) this.novoLancProc = this.processoCnjSugerido;
    }
  }

  carregarTudo(): void {
    this.erro.set(null);
    this.processoService.listarContatos(this.tenantId).subscribe({
      next: data => this.contatos.set(data),
      error: () => this.erro.set('Não foi possível carregar clientes e fornecedores da API.')
    });
    this.processoService.listarLancamentos(this.tenantId).subscribe({
      next: data => this.lancamentos.set(data),
      error: () => this.erro.set('Não foi possível carregar lançamentos financeiros.')
    });
    this.processoService.obterResumoFinanceiro(this.tenantId).subscribe({
      next: data => this.resumo.set(data),
      error: () => undefined
    });
    this.processoService.obterRentabilidadePorProcesso(this.tenantId).subscribe({
      next: data => this.rentabilidade.set(data),
      error: () => undefined
    });
  }

  salvarContato(): void {
    if (!this.novoContatoNome.trim()) return;
    this.salvando.set(true);
    this.erro.set(null);

    this.processoService.salvarContato(this.tenantId, {
      tipo: this.novoContatoTipo,
      nome: this.novoContatoNome.trim(),
      documento: this.novoContatoDoc.trim() || null,
      email: this.novoContatoEmail.trim() || null,
      telefone: this.novoContatoTel.trim() || null,
      numeroProcessoPrincipal: this.novoContatoProc.trim() || null
    }).subscribe({
      next: () => {
        this.novoContatoNome = '';
        this.novoContatoDoc = '';
        this.novoContatoEmail = '';
        this.novoContatoTel = '';
        this.salvando.set(false);
        this.carregarTudo();
      },
      error: err => {
        this.erro.set(err?.error?.detail || 'Erro ao salvar contato.');
        this.salvando.set(false);
      }
    });
  }

  removerContato(id: string): void {
    this.processoService.removerContato(this.tenantId, id).subscribe({
      next: () => this.carregarTudo(),
      error: () => this.erro.set('Erro ao remover contato.')
    });
  }

  salvarLancamento(): void {
    if (!this.novoLancDesc.trim() || !this.novoLancValor || this.novoLancValor <= 0) return;
    this.salvando.set(true);
    this.erro.set(null);

    this.processoService.salvarLancamento(this.tenantId, {
      tipo: this.novoLancTipo,
      status: this.novoLancStatus,
      descricao: this.novoLancDesc.trim(),
      valor: Number(this.novoLancValor),
      dataVencimentoIso: this.novoLancVenc,
      contatoId: this.novoLancContatoId || null,
      numeroProcesso: this.novoLancProc.trim() || null
    }).subscribe({
      next: () => {
        this.novoLancDesc = '';
        this.novoLancValor = null;
        this.salvando.set(false);
        this.carregarTudo();
      },
      error: err => {
        this.erro.set(err?.error?.detail || 'Erro ao salvar lançamento.');
        this.salvando.set(false);
      }
    });
  }

  removerLancamento(id: string): void {
    this.processoService.removerLancamento(this.tenantId, id).subscribe({
      next: () => this.carregarTudo(),
      error: () => this.erro.set('Erro ao remover lançamento.')
    });
  }
}
