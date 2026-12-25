using System;
using System.Collections.Generic;
using System.IO;
using ClosedXML.Excel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LegalProcessMonitor.Domain.Entities;
using LegalProcessMonitor.Domain.Interfaces;

namespace LegalProcessMonitor.Infrastructure.Documents;

/// <summary>
/// Exportador real de planilhas Excel (.xlsx via ClosedXML) e documentos Word editáveis (.docx via OpenXML).
/// Word é aplicado exclusivamente a dossiês/minutas editáveis; dados tabulares usam Excel.
/// </summary>
public sealed class OfficeRelatorioExportador : IRelatorioExportador
{
    private static readonly XLColor HeaderBg = XLColor.FromHtml("#090B10");
    private static readonly XLColor HeaderFg = XLColor.White;

    public byte[] ExportarContatosExcel(IReadOnlyList<ContatoComercial> contatos, string tenantId)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Contatos");

        string[] headers = ["Tipo", "Nome", "Documento", "E-mail", "Telefone", "Categoria", "Processo Principal", "Observações"];
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = HeaderBg;
            cell.Style.Font.FontColor = HeaderFg;
            cell.Style.Font.Bold = true;
        }

        for (var row = 0; row < contatos.Count; row++)
        {
            var c = contatos[row];
            var r = row + 2;
            ws.Cell(r, 1).Value = c.Tipo.ToString();
            ws.Cell(r, 2).Value = c.Nome;
            ws.Cell(r, 3).Value = c.Documento ?? string.Empty;
            ws.Cell(r, 4).Value = c.Email ?? string.Empty;
            ws.Cell(r, 5).Value = c.Telefone ?? string.Empty;
            ws.Cell(r, 6).Value = c.Categoria ?? string.Empty;
            ws.Cell(r, 7).Value = c.NumeroProcessoPrincipal ?? string.Empty;
            ws.Cell(r, 8).Value = c.Observacoes ?? string.Empty;
        }

        ws.RangeUsed()?.SetAutoFilter();
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportarFinanceiroExcel(
        IReadOnlyList<LancamentoFinanceiro> lancamentos,
        IReadOnlyList<RentabilidadeProcesso> rentabilidade,
        string tenantId)
    {
        using var wb = new XLWorkbook();

        var wsLanc = wb.Worksheets.Add("Lançamentos");
        string[] hLanc = ["Tipo", "Status", "Descrição", "Valor (R$)", "Vencimento", "Categoria", "Contato", "Processo"];
        for (var i = 0; i < hLanc.Length; i++)
        {
            var cell = wsLanc.Cell(1, i + 1);
            cell.Value = hLanc[i];
            cell.Style.Fill.BackgroundColor = HeaderBg;
            cell.Style.Font.FontColor = HeaderFg;
            cell.Style.Font.Bold = true;
        }

        for (var row = 0; row < lancamentos.Count; row++)
        {
            var l = lancamentos[row];
            var r = row + 2;
            wsLanc.Cell(r, 1).Value = l.Tipo.ToString();
            wsLanc.Cell(r, 2).Value = l.Status.ToString();
            wsLanc.Cell(r, 3).Value = l.Descricao;
            wsLanc.Cell(r, 4).Value = l.Valor;
            wsLanc.Cell(r, 4).Style.NumberFormat.Format = "#,##0.00";
            wsLanc.Cell(r, 5).Value = l.DataVencimento.ToString("dd/MM/yyyy");
            wsLanc.Cell(r, 6).Value = l.Categoria ?? string.Empty;
            wsLanc.Cell(r, 7).Value = l.ContatoNome ?? string.Empty;
            wsLanc.Cell(r, 8).Value = l.NumeroProcesso ?? string.Empty;
        }
        wsLanc.RangeUsed()?.SetAutoFilter();
        wsLanc.Columns().AdjustToContents();

        var wsRent = wb.Worksheets.Add("Rentabilidade");
        string[] hRent = ["Processo", "Receitas Pagas", "Receitas Pendentes", "Despesas Pagas", "Despesas Pendentes", "Margem Realizada", "Margem %", "Lançamentos"];
        for (var i = 0; i < hRent.Length; i++)
        {
            var cell = wsRent.Cell(1, i + 1);
            cell.Value = hRent[i];
            cell.Style.Fill.BackgroundColor = HeaderBg;
            cell.Style.Font.FontColor = HeaderFg;
            cell.Style.Font.Bold = true;
        }

        for (var row = 0; row < rentabilidade.Count; row++)
        {
            var p = rentabilidade[row];
            var r = row + 2;
            wsRent.Cell(r, 1).Value = p.NumeroProcesso;
            wsRent.Cell(r, 2).Value = p.ReceitasPagas;
            wsRent.Cell(r, 3).Value = p.ReceitasPendentes;
            wsRent.Cell(r, 4).Value = p.DespesasPagas;
            wsRent.Cell(r, 5).Value = p.DespesasPendentes;
            wsRent.Cell(r, 6).Value = p.MargemRealizada;
            wsRent.Cell(r, 7).Value = p.PercentualMargemRealizada.HasValue ? p.PercentualMargemRealizada.Value / 100m : 0m;
            wsRent.Cell(r, 7).Style.NumberFormat.Format = "0.0%";
            wsRent.Cell(r, 8).Value = p.TotalLancamentos;
            wsRent.Range(r, 2, r, 6).Style.NumberFormat.Format = "#,##0.00";
        }
        wsRent.RangeUsed()?.SetAutoFilter();
        wsRent.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportarDossieWord(DossiePdfRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, true))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            body.AppendChild(CriarParagrafo("LEXFERREIRA • DOSSIÊ FORENSE", true, "28"));
            body.AppendChild(CriarParagrafo($"Emitido em {DateTime.UtcNow.AddHours(-3):dd/MM/yyyy HH:mm} BRT", false, "18", "64748B"));

            body.AppendChild(CriarParagrafo("1. Identificação do Processo", true, "22", "1E3A5F"));
            body.AppendChild(CriarParagrafo($"Número CNJ: {request.NumeroProcesso}", true, "20"));
            body.AppendChild(CriarParagrafo($"Tribunal: {request.Tribunal}", false, "20"));
            body.AppendChild(CriarParagrafo($"Classe Processual: {request.ClasseProcessual}", false, "20"));
            body.AppendChild(CriarParagrafo($"Órgão Julgador: {request.OrgaoJulgador}", false, "20"));
            if (!string.IsNullOrWhiteSpace(request.Responsavel))
            {
                body.AppendChild(CriarParagrafo($"Responsável: {request.Responsavel}", false, "20"));
            }

            if (!string.IsNullOrWhiteSpace(request.UltimoAndamento))
            {
                body.AppendChild(CriarParagrafo("2. Último Andamento Registrado", true, "22", "1E3A5F"));
                body.AppendChild(CriarParagrafo(request.UltimoAndamento, false, "20"));
            }

            if (!string.IsNullOrWhiteSpace(request.AuditoriaHashSha256))
            {
                body.AppendChild(CriarParagrafo("3. Selo de Auditoria Imutável (SHA-256)", true, "22", "7C5E18"));
                body.AppendChild(CriarParagrafo($"SHA-256: {request.AuditoriaHashSha256}", false, "18", "475569"));
            }

            mainPart.Document.Save();
        }

        return ms.ToArray();
    }

    private static Paragraph CriarParagrafo(string texto, bool negrito, string fontSizeHalfPoints, string colorHex = "0F172A")
    {
        var runProps = new RunProperties(
            new Color { Val = colorHex },
            new FontSize { Val = fontSizeHalfPoints });
        if (negrito) runProps.AppendChild(new Bold());

        var run = new Run(runProps, new Text(texto) { Space = SpaceProcessingModeValues.Preserve });
        return new Paragraph(
            new ParagraphProperties(new SpacingBetweenLines { After = "120" }),
            run);
    }
}
