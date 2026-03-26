using Microsoft.Win32;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;

namespace ElRacoonAI.Services;

/// <summary>
/// Génère des PDFs depuis les réponses AI via QuestPDF.
/// Supporte texte formaté, blocs de code fond sombre, listes, titres.
/// </summary>
public class PdfExportService
{
    public PdfExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>
    /// Exporte une réponse AI en PDF avec dialogue de sauvegarde Windows.
    /// </summary>
    public string? ExportResponse(
        string content,
        string title,
        string profileName,
        string modelId)
    {
        string? savedPath = null;

        // SaveFileDialog DOIT être sur le thread UI
        Application.Current.Dispatcher.Invoke(() =>
        {
            var dialog = new SaveFileDialog
            {
                FileName        = FileExportService.SanitizeFileName(title) + ".pdf",
                DefaultExt      = ".pdf",
                Filter          = "PDF Document|*.pdf|Tous les fichiers|*.*",
                Title           = "Exporter en PDF",
                OverwritePrompt = true
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                var doc = Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(40);
                        page.DefaultTextStyle(ts => ts
                            .FontFamily("Segoe UI")
                            .FontSize(11)
                            .LineHeight(1.5f));

                        page.Header().Element(c =>
                            BuildHeader(c, title, profileName, modelId));
                        page.Content().Element(c =>
                            BuildContent(c, content));
                        page.Footer().Element(BuildFooter);
                    });
                });

                doc.GeneratePdf(dialog.FileName);
                savedPath = dialog.FileName;

                System.Diagnostics.Debug.WriteLine(
                    $"[PdfExport] Sauvegardé : {dialog.FileName}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[PdfExport] Erreur : {ex.Message}");
                MessageBox.Show(
                    $"Erreur lors de la génération du PDF :\n{ex.Message}",
                    "Erreur PDF", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        });

        return savedPath;
    }

    // ── Header ─────────────────────────────────────────────────────────

    private static void BuildHeader(
        IContainer container, string title, string profile, string model)
    {
        container
            .BorderBottom(1)
            .BorderColor("#3C3C3C")
            .PaddingBottom(12)
            .Column(col =>
            {
                col.Item()
                    .Text(title)
                    .FontSize(18)
                    .FontColor("#1A1A1A")
                    .Bold();

                col.Item().PaddingTop(6).Row(row =>
                {
                    row.AutoItem()
                        .Background("#EEEDFE")
                        .Padding(4)
                        .Text(profile)
                        .FontSize(9)
                        .FontColor("#534AB7");

                    row.ConstantItem(8);

                    row.AutoItem()
                        .Background("#F1EFE8")
                        .Padding(4)
                        .Text(model)
                        .FontSize(9)
                        .FontColor("#5F5E5A")
                        .FontFamily("Consolas");

                    row.ConstantItem(8);

                    row.AutoItem()
                        .Text(DateTime.Now.ToString("dd MMMM yyyy, HH:mm"))
                        .FontSize(9)
                        .FontColor("#888780");
                });
            });
    }

    // ── Content ────────────────────────────────────────────────────────

    private static void BuildContent(IContainer container, string content)
    {
        container.PaddingTop(16).Column(col =>
        {
            var segments = ParseSegments(content);

            foreach (var seg in segments)
            {
                switch (seg.Type)
                {
                    case SegType.H1:
                        col.Item().PaddingTop(16).PaddingBottom(4)
                            .Text(seg.Text.TrimStart('#').Trim())
                            .FontSize(16).Bold().FontColor("#1A1A1A");
                        break;

                    case SegType.H2:
                        col.Item().PaddingTop(12).PaddingBottom(4)
                            .Text(seg.Text.TrimStart('#').Trim())
                            .FontSize(13).Bold().FontColor("#252526");
                        break;

                    case SegType.H3:
                        col.Item().PaddingTop(8).PaddingBottom(2)
                            .Text(seg.Text.TrimStart('#').Trim())
                            .FontSize(12).Bold().FontColor("#444441");
                        break;

                    case SegType.Code:
                        col.Item().PaddingVertical(8)
                            .Background("#1E1E1E")
                            .Padding(12)
                            .Column(c =>
                            {
                                if (!string.IsNullOrEmpty(seg.Lang))
                                    c.Item().PaddingBottom(4)
                                        .Text(seg.Lang.ToUpper())
                                        .FontSize(8)
                                        .FontColor("#7F77DD")
                                        .FontFamily("Consolas");

                                c.Item()
                                    .Text(seg.Text)
                                    .FontSize(9)
                                    .FontColor("#D4D4D4")
                                    .FontFamily("Consolas");
                            });
                        break;

                    case SegType.Bullet:
                        col.Item().PaddingLeft(12).PaddingBottom(2)
                            .Row(row =>
                            {
                                row.ConstantItem(12)
                                    .Text("•")
                                    .FontSize(11)
                                    .FontColor("#7F77DD");
                                row.RelativeItem()
                                    .Text(seg.Text
                                        .TrimStart('-', '*', '+', ' ')
                                        .Trim())
                                    .FontSize(11)
                                    .FontColor("#2C2C2A");
                            });
                        break;

                    case SegType.Sep:
                        col.Item().PaddingVertical(8)
                            .LineHorizontal(0.5f)
                            .LineColor("#D3D1C7");
                        break;

                    case SegType.Para:
                        if (!string.IsNullOrWhiteSpace(seg.Text))
                            col.Item().PaddingBottom(6)
                                .Text(txt => RenderInline(txt, seg.Text));
                        break;
                }
            }
        });
    }

    // ── Inline rendering (gras, italique, code inline) ─────────────────

    private static void RenderInline(TextDescriptor txt, string text)
    {
        var pattern = new Regex(@"(\*\*(.+?)\*\*|\*(.+?)\*|`(.+?)`)");
        var last    = 0;

        foreach (Match m in pattern.Matches(text))
        {
            if (m.Index > last)
                txt.Span(text[last..m.Index]).FontSize(11).FontColor("#2C2C2A");

            if (m.Value.StartsWith("**"))
                txt.Span(m.Groups[2].Value).Bold().FontSize(11).FontColor("#1A1A1A");
            else if (m.Value.StartsWith("*"))
                txt.Span(m.Groups[3].Value).Italic().FontSize(11).FontColor("#2C2C2A");
            else if (m.Value.StartsWith("`"))
                txt.Span(m.Groups[4].Value)
                    .FontFamily("Consolas").FontSize(10)
                    .FontColor("#7F77DD").BackgroundColor("#F1EFE8");

            last = m.Index + m.Length;
        }

        if (last < text.Length)
            txt.Span(text[last..]).FontSize(11).FontColor("#2C2C2A");
    }

    // ── Footer ─────────────────────────────────────────────────────────

    private static void BuildFooter(IContainer container)
    {
        container
            .BorderTop(0.5f)
            .BorderColor("#D3D1C7")
            .PaddingTop(8)
            .Row(row =>
            {
                row.RelativeItem()
                    .Text("Généré par ElRacoonAI")
                    .FontSize(8).FontColor("#888780");

                row.AutoItem().Text(txt =>
                {
                    txt.CurrentPageNumber().FontSize(8).FontColor("#888780");
                    txt.Span(" / ").FontSize(8).FontColor("#888780");
                    txt.TotalPages().FontSize(8).FontColor("#888780");
                });
            });
    }

    // ── Parser Markdown → segments ─────────────────────────────────────

    private static List<Seg> ParseSegments(string content)
    {
        var result = new List<Seg>();
        var lines  = content.Split('\n');
        var i      = 0;

        while (i < lines.Length)
        {
            var line = lines[i];

            // Bloc de code
            if (line.TrimStart().StartsWith("```"))
            {
                var lang      = line.TrimStart().TrimStart('`').Trim();
                var codeLines = new List<string>();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```"))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }
                result.Add(new Seg(SegType.Code, string.Join("\n", codeLines), lang));
            }
            else if (line.StartsWith("#### ") || line.StartsWith("### "))
                result.Add(new Seg(SegType.H3, line));
            else if (line.StartsWith("## "))
                result.Add(new Seg(SegType.H2, line));
            else if (line.StartsWith("# "))
                result.Add(new Seg(SegType.H1, line));
            else if (Regex.IsMatch(line, @"^[-*]{3,}$"))
                result.Add(new Seg(SegType.Sep, line));
            else if (Regex.IsMatch(line, @"^(\s*[-*+]|\s*\d+\.)\s+"))
                result.Add(new Seg(SegType.Bullet, line));
            else
                result.Add(new Seg(SegType.Para, line));

            i++;
        }

        return result;
    }
}

// ── DTOs internes ──────────────────────────────────────────────────────

internal enum SegType { H1, H2, H3, Para, Code, Bullet, Sep }
internal record Seg(SegType Type, string Text, string Lang = "");
