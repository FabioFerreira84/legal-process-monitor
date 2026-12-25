export type TipoContatoComercial = 0 | 1; // 0 = Cliente, 1 = Fornecedor
export type TipoLancamentoFinanceiro = 0 | 1; // 0 = Receita, 1 = Despesa
export type StatusLancamentoFinanceiro = 0 | 1 | 2; // 0 = Pendente, 1 = Pago, 2 = Cancelado

export interface ContatoComercial {
  id: string;
  tenantId: string;
  tipo: TipoContatoComercial;
  nome: string;
  documento?: string | null;
  email?: string | null;
  telefone?: string | null;
  categoria?: string | null;
  numeroProcessoPrincipal?: string | null;
  observacoes?: string | null;
  criadoEmUtc: string;
  atualizadoEmUtc: string;
}

export interface LancamentoFinanceiro {
  id: string;
  tenantId: string;
  tipo: TipoLancamentoFinanceiro;
  status: StatusLancamentoFinanceiro;
  descricao: string;
  valor: number;
  dataVencimento: string;
  categoria?: string | null;
  contatoId?: string | null;
  contatoNome?: string | null;
  numeroProcesso?: string | null;
  criadoEmUtc: string;
  atualizadoEmUtc: string;
}

export interface ResumoFinanceiroEscritorio {
  totalReceitasPagas: number;
  totalReceitasPendentes: number;
  totalDespesasPagas: number;
  totalDespesasPendentes: number;
  saldoRealizado: number;
  saldoProjetado: number;
  totalClientes: number;
  totalFornecedores: number;
}

export interface LegalOpsEvento {
  tipo: string;
  tenantId: string;
  titulo: string;
  mensagem: string;
  timestampUtc: string;
  dados?: unknown;
}

export interface RentabilidadeProcesso {
  numeroProcesso: string;
  receitasPagas: number;
  receitasPendentes: number;
  despesasPagas: number;
  despesasPendentes: number;
  margemRealizada: number;
  margemProjetada: number;
  percentualMargemRealizada?: number | null;
  totalLancamentos: number;
}
