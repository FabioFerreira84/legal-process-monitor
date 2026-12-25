using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LegalProcessMonitor.Api.Controllers;

[ApiController]
[Route("api/gestao")]
public sealed class GestaoController : ControllerBase
{
    private readonly IGestaoEscritorioRepository _repository;
    private readonly ILegalOpsNotifier _notifier;
    private readonly ITenantContext _tenantContext;

    public GestaoController(
        IGestaoEscritorioRepository repository,
        ILegalOpsNotifier notifier,
        ITenantContext tenantContext)
    {
        _repository = repository;
        _notifier = notifier;
        _tenantContext = tenantContext;
    }

    private string ResolverTenantId() => _tenantContext.ResolverTenantIdOuPadrao();

    public sealed record SalvarContatoRequest(
        string? Id,
        TipoContatoComercial Tipo,
        string Nome,
        string? Documento,
        string? Email,
        string? Telefone,
        string? Categoria,
        string? NumeroProcessoPrincipal,
        string? Observacoes);

    public sealed record SalvarLancamentoRequest(
        string? Id,
        TipoLancamentoFinanceiro Tipo,
        StatusLancamentoFinanceiro Status,
        string Descricao,
        decimal Valor,
        string DataVencimentoIso,
        string? Categoria,
        string? ContatoId,
        string? NumeroProcesso);

    [HttpGet("contatos")]
    public async Task<IActionResult> ListarContatos([FromQuery] TipoContatoComercial? tipo = null, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var contatos = await _repository.ListarContatosAsync(tenant, tipo, ct);
            return Ok(contatos);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    [HttpPost("contatos")]
    public async Task<IActionResult> SalvarContato([FromBody] SalvarContatoRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Nome))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Nome obrigatório", detail: "Informe o nome do cliente ou fornecedor.");
        }

        try
        {
            var tenant = ResolverTenantId();
            var contato = new ContatoComercial(
                Id: req.Id ?? string.Empty,
                TenantId: tenant,
                Tipo: req.Tipo,
                Nome: req.Nome.Trim(),
                Documento: string.IsNullOrWhiteSpace(req.Documento) ? null : req.Documento.Trim(),
                Email: string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(),
                Telefone: string.IsNullOrWhiteSpace(req.Telefone) ? null : req.Telefone.Trim(),
                Categoria: string.IsNullOrWhiteSpace(req.Categoria) ? null : req.Categoria.Trim(),
                NumeroProcessoPrincipal: string.IsNullOrWhiteSpace(req.NumeroProcessoPrincipal) ? null : req.NumeroProcessoPrincipal.Trim(),
                Observacoes: string.IsNullOrWhiteSpace(req.Observacoes) ? null : req.Observacoes.Trim(),
                CriadoEmUtc: default,
                AtualizadoEmUtc: default);

            var salvo = await _repository.SalvarContatoAsync(contato, ct);
            await _notifier.NotificarTenantAsync(tenant, new LegalOpsEvento(
                Tipo: "contato_salvo",
                TenantId: tenant,
                Titulo: salvo.Tipo == TipoContatoComercial.Cliente ? "Cliente salvo" : "Fornecedor salvo",
                Mensagem: salvo.Nome,
                TimestampUtc: DateTime.UtcNow,
                Dados: new { salvo.Id, salvo.Tipo }), ct);

            return Ok(salvo);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Dados inválidos", detail: ex.Message);
        }
    }

    [HttpDelete("contatos/{id}")]
    public async Task<IActionResult> RemoverContato(string id, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var removido = await _repository.RemoverContatoAsync(tenant, id, ct);
            if (!removido)
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "Contato não encontrado");

            await _notifier.NotificarTenantAsync(tenant, new LegalOpsEvento(
                Tipo: "contato_removido",
                TenantId: tenant,
                Titulo: "Contato removido",
                Mensagem: $"Contato {id} removido.",
                TimestampUtc: DateTime.UtcNow), ct);

            return Ok(new { removido = true });
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    [HttpGet("lancamentos")]
    public async Task<IActionResult> ListarLancamentos([FromQuery] TipoLancamentoFinanceiro? tipo = null, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var lancamentos = await _repository.ListarLancamentosAsync(tenant, tipo, ct);
            return Ok(lancamentos);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    [HttpPost("lancamentos")]
    public async Task<IActionResult> SalvarLancamento([FromBody] SalvarLancamentoRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Descricao))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Descrição obrigatória", detail: "Informe a descrição do lançamento.");

        if (req.Valor <= 0)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Valor inválido", detail: "O valor do lançamento deve ser maior que zero.");

        if (!DateOnly.TryParseExact(req.DataVencimentoIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dataVencimento))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Data de vencimento inválida", detail: "Utilize o formato YYYY-MM-DD.");

        try
        {
            var tenant = ResolverTenantId();
            string? contatoNome = null;
            if (!string.IsNullOrWhiteSpace(req.ContatoId))
            {
                var contato = await _repository.ObterContatoAsync(tenant, req.ContatoId.Trim(), ct);
                if (contato is null)
                    return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Contato não encontrado", detail: "O contato informado não existe neste workspace.");
                contatoNome = contato.Nome;
            }

            var lancamento = new LancamentoFinanceiro(
                Id: req.Id ?? string.Empty,
                TenantId: tenant,
                Tipo: req.Tipo,
                Status: req.Status,
                Descricao: req.Descricao.Trim(),
                Valor: req.Valor,
                DataVencimento: dataVencimento,
                Categoria: string.IsNullOrWhiteSpace(req.Categoria) ? null : req.Categoria.Trim(),
                ContatoId: string.IsNullOrWhiteSpace(req.ContatoId) ? null : req.ContatoId.Trim(),
                ContatoNome: contatoNome,
                NumeroProcesso: string.IsNullOrWhiteSpace(req.NumeroProcesso) ? null : req.NumeroProcesso.Trim(),
                CriadoEmUtc: default,
                AtualizadoEmUtc: default);

            var salvo = await _repository.SalvarLancamentoAsync(lancamento, ct);
            await _notifier.NotificarTenantAsync(tenant, new LegalOpsEvento(
                Tipo: "lancamento_salvo",
                TenantId: tenant,
                Titulo: "Lançamento financeiro salvo",
                Mensagem: $"{salvo.Descricao} (R$ {salvo.Valor:N2})",
                TimestampUtc: DateTime.UtcNow,
                Dados: new { salvo.Id, salvo.Tipo, salvo.Status }), ct);

            return Ok(salvo);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Dados inválidos", detail: ex.Message);
        }
    }

    [HttpDelete("lancamentos/{id}")]
    public async Task<IActionResult> RemoverLancamento(string id, CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var removido = await _repository.RemoverLancamentoAsync(tenant, id, ct);
            if (!removido)
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "Lançamento não encontrado");

            await _notifier.NotificarTenantAsync(tenant, new LegalOpsEvento(
                Tipo: "lancamento_removido",
                TenantId: tenant,
                Titulo: "Lançamento removido",
                Mensagem: $"Lançamento {id} removido.",
                TimestampUtc: DateTime.UtcNow), ct);

            return Ok(new { removido = true });
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    [HttpGet("resumo-financeiro")]
    public async Task<IActionResult> ObterResumoFinanceiro(CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var resumo = await _repository.ObterResumoFinanceiroAsync(tenant, ct);
            return Ok(resumo);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }

    [HttpGet("rentabilidade")]
    public async Task<IActionResult> ObterRentabilidadePorProcesso(CancellationToken ct = default)
    {
        try
        {
            var tenant = ResolverTenantId();
            var lista = await _repository.ObterRentabilidadePorProcessoAsync(tenant, ct);
            return Ok(lista);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "TenantId inválido", detail: ex.Message);
        }
    }
}
