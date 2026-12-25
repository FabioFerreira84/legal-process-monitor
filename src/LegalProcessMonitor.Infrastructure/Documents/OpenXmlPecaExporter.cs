using System;
using System.IO;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using LegalProcessMonitor.Domain.Entities;

namespace LegalProcessMonitor.Infrastructure.Documents;

public static class OpenXmlPecaExporter
{
    public static byte[] GerarDocx(PecaGeradaResult peca)
    {
        using var ms = new MemoryStream();
        using (var wordDoc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, true))
        {
            var mainPart = wordDoc.AddMainDocumentPart();
            mainPart.Document = new Document(new Body());
            var body = mainPart.Document.Body!;

            // Cabeçalho de revisão / conformidade
            body.Append(CriarParagrafo(
                $"MINUTA ESTRUTURADA — {peca.Titulo.ToUpperInvariant()} ({peca.BaseLegal})",
                bold: true,
                fontSizeHalfPt: "22",
                colorHex: "090B10"));

            body.Append(CriarParagrafo(
                $"Polo do Escritório: {peca.Polo} | Campos preenchidos automaticamente: {peca.CamposPreenchidos.Count} | Pendentes: {peca.CamposPendentes.Count}",
                bold: false,
                fontSizeHalfPt: "18",
                colorHex: "64748B"));

            body.Append(CriarParagrafo(string.Empty, false, "20", "000000"));

            foreach (var rawLine in peca.TextoFinal.Replace("\r\n", "\n").Split('\n'))
            {
                var line = rawLine.TrimEnd();
                var isHeading = line.Length > 0 && line == line.ToUpperInvariant() && !line.StartsWith("_") && line.Length < 100;
                body.Append(CriarParagrafo(line, isHeading, "22", "111827"));
            }

            body.Append(CriarParagrafo(string.Empty, false, "20", "000000"));
            body.Append(CriarParagrafo(
                "AVISO DE CONFORMIDADE: Minuta gerada deterministicamente com dados cadastrados no LexFerreira. Revise fatos, provas, tempestividade e mérito antes do protocolo.",
                bold: true,
                fontSizeHalfPt: "16",
                colorHex: "92400E"));

            mainPart.Document.Save();
        }
        return ms.ToArray();
    }

    private static Paragraph CriarParagrafo(string texto, bool bold, string fontSizeHalfPt, string colorHex)
    {
        var runProps = new RunProperties(
            new RunFonts { Ascii = "Georgia", HighAnsi = "Georgia" },
            new FontSize { Val = fontSizeHalfPt },
            new Color { Val = colorHex });
        if (bold) runProps.Append(new Bold());

        var run = new Run(runProps, new Text(texto) { Space = SpaceProcessingModeValues.Preserve });
        return new Paragraph(
            new ParagraphProperties(new SpacingBetweenLines { After = "120", Line = "276", LineRule = LineSpacingRuleValues.Auto }),
            run);
    }
}
