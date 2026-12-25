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

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("LexFerreira • LegalProcess Monitor")
                                .FontSize(16).Bold().FontColor(Colors.Blue.Darken3);
                            c.Item().Text("Dossiê Forense & Memória de Cálculo de Prazo (CPC/2015)")
                                .FontSize(9).FontColor(Colors.Grey.Darken1);
                        });
                        row.ConstantItem(140).AlignRight().Text($"Emitido em\n{geradoEm} BRT")
                            .FontSize(8).FontColor(Colors.Grey.Darken1);
                    });
                    col.Item().PaddingTop(8).LineHorizontal(1).LineColor(Colors.Blue.Darken3);
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Background(Colors.Grey.Lighten4).Padding(10).Column(box =>
                    {
                        box.Spacing(4);
                        box.Item().Text("1. Identificação do Processo").Bold().FontSize(11).FontColor(Colors.Blue.Darken3);
                        box.Item().Text($"Número CNJ: {request.NumeroProcesso}").Bold();
                        box.Item().Text($"Tribunal: {request.Tribunal}");
                        box.Item().Text($"Classe Processual: {request.ClasseProcessual}");
                        box.Item().Text($"Órgão Julgador: {request.OrgaoJulgador}");
                        if (!string.IsNullOrWhiteSpace(request.Responsavel))
                            box.Item().Text($"Responsável: {request.Responsavel}");
                    });

                    if (request.CalculoPrazo is not null)
                    {
                        var p = request.CalculoPrazo;
                        col.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(box =>
                        {
                            box.Spacing(4);
                            box.Item().Text("2. Memória de Cálculo de Prazo Forense").Bold().FontSize(11).FontColor(Colors.Blue.Darken3);
                            box.Item().Text($"Data Disponibilização (DJEN): {p.DataDisponibilizacao:dd/MM/yyyy}");
                            box.Item().Text($"Data Publicação (DJEN): {p.DataPublicacao:dd/MM/yyyy}");
                            box.Item().Text($"Início da Contagem: {p.DataInicioPrazo:dd/MM/yyyy}");
                            box.Item().Text($"Dias Úteis Efetivos: {p.DiasUteisTotal} (base: {p.DiasPrazoBase})");
                            box.Item().Text($"Termo Fatal: {p.DataTermoFatal:dd/MM/yyyy}").Bold().FontColor(Colors.Red.Darken2);
                            box.Item().Text($"Base Legal: {p.BaseLegal}").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(request.UltimoAndamento))
                    {
                        col.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(box =>
                        {
                            box.Spacing(4);
                            box.Item().Text("3. Último Andamento Registrado").Bold().FontSize(11).FontColor(Colors.Blue.Darken3);
                            box.Item().Text(request.UltimoAndamento).LineHeight(1.35f);
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(request.AuditoriaHashSha256))
                    {
                        col.Item().Background(Colors.Blue.Lighten5).Border(1).BorderColor(Colors.Blue.Lighten2).Padding(8).Column(seal =>
                        {
                            seal.Spacing(2);
                            seal.Item().Text("Selo de Auditoria Imutável (SHA-256)").Bold().FontSize(9).FontColor(Colors.Blue.Darken3);
                            if (!string.IsNullOrWhiteSpace(request.ConferidoPor))
                                seal.Item().Text($"Conferido por: {request.ConferidoPor}").FontSize(8).FontColor(Colors.Grey.Darken3);
                            seal.Item().Text($"SHA-256: {request.AuditoriaHashSha256}").FontSize(7.5f).FontColor(Colors.Grey.Darken2);
                        });
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Gerado automaticamente pela API LegalProcess Monitor (.NET 9 / QuestPDF) — Página ")
                        .FontSize(8).FontColor(Colors.Grey.Darken1);
                    text.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
                    text.Span(" de ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    text.TotalPages().FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }
}
