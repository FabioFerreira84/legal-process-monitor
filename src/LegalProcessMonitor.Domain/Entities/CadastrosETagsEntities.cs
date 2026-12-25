using System;

namespace LegalProcessMonitor.Domain.Entities;

public sealed record DadosCnpjOficial(
    string Cnpj,
    string RazaoSocial,
    string? NomeFantasia,
    string? SituacaoCadastral,
    string? Logradouro,
    string? Numero,
    string? Bairro,
    string? Municipio,
    string? Uf,
    string? Cep,
    string? Email,
    string? Telefone,
    string FonteOficial = "BrasilAPI / Receita Federal");

public sealed record DadosCepOficial(
    string Cep,
    string? Logradouro,
    string? Bairro,
    string? Cidade,
    string? Uf,
    string FonteOficial = "BrasilAPI / Correios");

public sealed record ProcessoTag(
    string Id,
    string TenantId,
    string NumeroCnjLimpo,
    string Nome,
    string CorHex,
    DateTime CriadoEmUtc);

public sealed record CriarTagRequest(string Nome, string? CorHex = null);
