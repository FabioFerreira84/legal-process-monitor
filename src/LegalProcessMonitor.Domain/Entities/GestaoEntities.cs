using System;

namespace LegalProcessMonitor.Domain.Entities;

public enum TipoContatoComercial
{
    Cliente = 0,
    Fornecedor = 1
}

public enum TipoLancamentoFinanceiro
{
    Receita = 0,
    Despesa = 1
}

public enum StatusLancamentoFinanceiro
{
    Pendente = 0,
    Pago = 1,
    Cancelado = 2
}

public sealed record ContatoComercial(
    string Id,
    string TenantId,
    TipoContatoComercial Tipo,
    string Nome,
    string? Documento,
    string? Email,
    string? Telefone,
    string? Categoria,
    string? NumeroProcessoPrincipal,
    string? Observacoes,
    DateTime CriadoEmUtc,
    DateTime AtualizadoEmUtc);

public sealed record LancamentoFinanceiro(
    string Id,
    string TenantId,
    TipoLancamentoFinanceiro Tipo,
    StatusLancamentoFinanceiro Status,
    string Descricao,
    decimal Valor,
    DateOnly DataVencimento,
    string? Categoria,
    string? ContatoId,
    string? ContatoNome,
    string? NumeroProcesso,
    DateTime CriadoEmUtc,
    DateTime AtualizadoEmUtc);

public sealed record ResumoFinanceiroEscritorio(
    decimal TotalReceitasPagas,
    decimal TotalReceitasPendentes,
    decimal TotalDespesasPagas,
    decimal TotalDespesasPendentes,
    decimal SaldoRealizado,
    decimal SaldoProjetado,
    int TotalClientes,
    int TotalFornecedores);

public sealed record RentabilidadeProcesso(
    string NumeroProcesso,
    decimal ReceitasPagas,
    decimal ReceitasPendentes,
    decimal DespesasPagas,
    decimal DespesasPendentes,
    decimal MargemRealizada,
    decimal MargemProjetada,
    decimal? PercentualMargemRealizada,
    int TotalLancamentos);
