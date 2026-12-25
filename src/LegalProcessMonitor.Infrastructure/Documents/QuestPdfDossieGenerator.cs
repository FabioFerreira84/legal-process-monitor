using System;
using System.Globalization;
using LegalProcessMonitor.Domain.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LegalProcessMonitor.Infrastructure.Documents;

public sealed class QuestPdfDossieGenerator : IDossiePdfGenerator
{
    static QuestPdfDossieGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GerarDossiePdf(DossiePdfRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var geradoEm = DateTime.UtcNow.AddHours(-3).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        const string obsidian = "#090B10";
        const string brass = "#C9A24B";
        const string steel = "#1E3A5F";
        const string softBg = "#F8FAFC";
        const string borderSubtle = "#E2E8F0";

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(34);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Background(obsidian).PaddingVertical(14).PaddingHorizontal(16).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("LEXFERREIRA  •  LEGALOPS")
                                .FontSize(13).Bold().FontColor(Colors.White).LetterSpacing(0.06f);
                            c.Item().PaddingTop(2).Text("Dossiê Forense & Memória de Cálculo de Prazo (CPC/2015)")
                                .FontSize(8.5f).FontColor("#CBD5E1");
                        });
                        row.ConstantItem(140).AlignRight().AlignMiddle().Text($"EMITIDO EM\n{geradoEm} BRT")
                            .FontSize(7.5f).FontColor(brass).Bold();
                    });
                    col.Item().Height(2.5f).Background(brass);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(11);

                    col.Item().Background(softBg).Border(1).BorderColor(borderSubtle).Padding(12).Column(box =>
                    {
                        box.Spacing(4);
                        box.Item().Text("1. IDENTIFICAÇÃO DO PROCESSO").Bold().FontSize(9).FontColor(steel).LetterSpacing(0.04f);
                        box.Item().PaddingTop(2).Text($"Número CNJ: {request.NumeroProcesso}").Bold().FontSize(10.5f).FontColor(obsidian);
                        box.Item().Text($"Tribunal: {request.Tribunal}");
                        box.Item().Text($"Classe Processual: {request.ClasseProcessual}");
                        box.Item().Text($"Órgão Julgador: {request.OrgaoJulgador}");
                        if (!string.IsNullOrWhiteSpace(request.Responsavel))
                            box.Item().Text($"Responsável: {request.Responsavel}");
                    });

                    if (request.CalculoPrazo is not null)
                    {
                        var p = request.CalculoPrazo;
                        col.Item().Border(1).BorderColor(borderSubtle).Padding(12).Column(box =>
                        {
                            box.Spacing(4);
                            box.Item().Text("2. MEMÓRIA DE CÁLCULO DE PRAZO FORENSE").Bold().FontSize(9).FontColor(steel).LetterSpacing(0.04f);
                            box.Item().PaddingTop(2).Text($"Data Disponibilização (DJEN): {p.DataDisponibilizacao:dd/MM/yyyy}");
                            box.Item().Text($"Data Publicação (DJEN): {p.DataPublicacao:dd/MM/yyyy}");
                            box.Item().Text($"Início da Contagem: {p.DataInicioPrazo:dd/MM/yyyy}");
                            box.Item().Text($"Dias Úteis Efetivos: {p.DiasUteisTotal} (base: {p.DiasPrazoBase})");
                            box.Item().PaddingTop(2).Text($"Termo Fatal: {p.DataTermoFatal:dd/MM/yyyy}").Bold().FontColor("#991B1B");
                            box.Item().Text($"Base Legal: {p.BaseLegal}").FontSize(8).FontColor("#64748B");
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(request.UltimoAndamento))
                    {
                        col.Item().Border(1).BorderColor(borderSubtle).Padding(12).Column(box =>
                        {
                            box.Spacing(4);
                            box.Item().Text("3. ÚLTIMO ANDAMENTO REGISTRADO").Bold().FontSize(9).FontColor(steel).LetterSpacing(0.04f);
                            box.Item().PaddingTop(2).Text(request.UltimoAndamento).LineHeight(1.4f);
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(request.AuditoriaHashSha256))
                    {
                        col.Item().Background("#FDFBF4").Border(1).BorderColor(brass).Padding(10).Column(seal =>
                        {
                            seal.Spacing(2);
                            seal.Item().Text("SELO DE AUDITORIA IMUTÁVEL (SHA-256)").Bold().FontSize(8.5f).FontColor("#7C5E18").LetterSpacing(0.04f);
                            if (!string.IsNullOrWhiteSpace(request.ConferidoPor))
                                seal.Item().Text($"Conferido por: {request.ConferidoPor}").FontSize(8).FontColor("#334155");
                            seal.Item().Text($"SHA-256: {request.AuditoriaHashSha256}").FontSize(7.5f).FontColor("#475569");
                        });
                    }
                });

                page.Footer().Column(fcol =>
                {
                    fcol.Item().LineHorizontal(0.5f).LineColor(borderSubtle);
                    fcol.Item().PaddingTop(6).Row(row =>
                    {
                        row.RelativeItem().Text("LexFerreira • LegalProcess Monitor (.NET 9 / QuestPDF)")
                            .FontSize(7.5f).FontColor("#64748B");
                        row.ConstantItem(120).AlignRight().Text(text =>
                        {
                            text.Span("Página ").FontSize(7.5f).FontColor("#64748B");
                            text.CurrentPageNumber().FontSize(7.5f).FontColor("#64748B");
                            text.Span(" de ").FontSize(7.5f).FontColor("#64748B");
                            text.TotalPages().FontSize(7.5f).FontColor("#64748B");
                        });
                    });
                });
            });
        }).GeneratePdf();
    }
}
