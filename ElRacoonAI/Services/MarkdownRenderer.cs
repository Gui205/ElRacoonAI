using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;

namespace ElRacoonAI.Services;

/// <summary>
/// Convertit du texte Markdown en FlowDocument WPF stylisé.
/// Gère : titres, gras, italique, code inline, blocs de code (AvalonEdit),
/// listes à puces, listes numérotées, séparateurs horizontaux, paragraphes.
/// </summary>
public static class MarkdownRenderer
{
    // ── Couleurs ───────────────────────────────────────────────────────

    private static readonly Color TextColor        = Color.FromRgb(0xD4, 0xD4, 0xD4);
    private static readonly Color HeadingColor     = Color.FromRgb(0xFF, 0xFF, 0xFF);
    private static readonly Color CodeBgColor      = Color.FromRgb(0x1A, 0x1A, 0x1A);
    private static readonly Color CodeTextColor    = Color.FromRgb(0xD4, 0xD4, 0xD4);
    private static readonly Color InlineCodeBg     = Color.FromRgb(0x2D, 0x2D, 0x30);
    private static readonly Color InlineCodeColor  = Color.FromRgb(0x9C, 0xDC, 0xFE);
    private static readonly Color BulletColor      = Color.FromRgb(0x7F, 0x77, 0xDD);
    private static readonly Color SeparatorColor   = Color.FromRgb(0x3C, 0x3C, 0x3C);
    private static readonly Color H1Color          = Color.FromRgb(0xFF, 0xFF, 0xFF);
    private static readonly Color H2Color          = Color.FromRgb(0xE8, 0xE8, 0xE8);
    private static readonly Color H3Color          = Color.FromRgb(0xD0, 0xD0, 0xD0);

    // ── Point d'entrée ─────────────────────────────────────────────────

    public static FlowDocument Render(string markdown)
    {
        var doc = new FlowDocument
        {
            Background       = Brushes.Transparent,
            Foreground       = new SolidColorBrush(TextColor),
            FontFamily       = new FontFamily("Segoe UI"),
            FontSize         = 13,
            PagePadding      = new Thickness(0),
            LineHeight       = double.NaN,
            TextAlignment    = TextAlignment.Left,
            IsOptimalParagraphEnabled = false,
            IsHyphenationEnabled      = false
        };

        if (string.IsNullOrWhiteSpace(markdown))
            return doc;

        var blocks = ParseBlocks(markdown);
        foreach (var block in blocks)
            doc.Blocks.Add(block);

        return doc;
    }

    // ── Parser de blocs ────────────────────────────────────────────────

    private static List<Block> ParseBlocks(string markdown)
    {
        var result = new List<Block>();
        var lines  = markdown.Split('\n');
        var i      = 0;

        while (i < lines.Length)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();

            // ── Bloc de code ──────────────────────────────────────────
            if (trimmed.StartsWith("```"))
            {
                var lang      = trimmed[3..].Trim().ToLower();
                var codeLines = new List<string>();
                i++;

                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```"))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }

                result.Add(BuildCodeBlock(string.Join("\n", codeLines), lang));
                i++;
                continue;
            }

            // ── Séparateur ---/***  ───────────────────────────────────
            if (Regex.IsMatch(trimmed, @"^[-*]{3,}$"))
            {
                result.Add(BuildSeparator());
                i++;
                continue;
            }

            // ── Titre H1 ──────────────────────────────────────────────
            if (trimmed.StartsWith("# ") && !trimmed.StartsWith("## "))
            {
                result.Add(BuildHeading(trimmed[2..].Trim(), 1));
                i++;
                continue;
            }

            // ── Titre H2 ──────────────────────────────────────────────
            if (trimmed.StartsWith("## ") && !trimmed.StartsWith("### "))
            {
                result.Add(BuildHeading(trimmed[3..].Trim(), 2));
                i++;
                continue;
            }

            // ── Titre H3/H4 ───────────────────────────────────────────
            if (trimmed.StartsWith("### ") || trimmed.StartsWith("#### "))
            {
                var text = trimmed.TrimStart('#').Trim();
                result.Add(BuildHeading(text, 3));
                i++;
                continue;
            }

            // ── Liste à puces ─────────────────────────────────────────
            if (Regex.IsMatch(trimmed, @"^[-*+]\s+"))
            {
                var listBlock = new List();
                listBlock.MarkerStyle = TextMarkerStyle.None;
                listBlock.Margin      = new Thickness(0, 4, 0, 4);

                while (i < lines.Length &&
                       Regex.IsMatch(lines[i].TrimStart(), @"^[-*+]\s+"))
                {
                    var itemText = Regex.Replace(lines[i].TrimStart(), @"^[-*+]\s+", "");
                    var item = new ListItem();
                    var para = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };

                    // Puce colorée
                    para.Inlines.Add(new Run("• ")
                    {
                        Foreground = new SolidColorBrush(BulletColor),
                        FontWeight = FontWeights.Bold
                    });
                    AddInlines(para.Inlines, itemText);
                    item.Blocks.Add(para);
                    listBlock.ListItems.Add(item);
                    i++;
                }
                result.Add(listBlock);
                continue;
            }

            // ── Liste numérotée ───────────────────────────────────────
            if (Regex.IsMatch(trimmed, @"^\d+\.\s+"))
            {
                var listBlock = new List();
                listBlock.MarkerStyle = TextMarkerStyle.None;
                listBlock.Margin      = new Thickness(0, 4, 0, 4);
                var num = 1;

                while (i < lines.Length &&
                       Regex.IsMatch(lines[i].TrimStart(), @"^\d+\.\s+"))
                {
                    var itemText = Regex.Replace(lines[i].TrimStart(), @"^\d+\.\s+", "");
                    var item = new ListItem();
                    var para = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };

                    para.Inlines.Add(new Run($"{num}. ")
                    {
                        Foreground = new SolidColorBrush(BulletColor),
                        FontWeight = FontWeights.Bold
                    });
                    AddInlines(para.Inlines, itemText);
                    item.Blocks.Add(para);
                    listBlock.ListItems.Add(item);
                    num++;
                    i++;
                }
                result.Add(listBlock);
                continue;
            }

            // ── Ligne vide ────────────────────────────────────────────
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                i++;
                continue;
            }

            // ── Paragraphe normal ─────────────────────────────────────
            var paragraph = new Paragraph
            {
                Margin = new Thickness(0, 2, 0, 6),
            };
            AddInlines(paragraph.Inlines, line);
            result.Add(paragraph);
            i++;
        }

        return result;
    }

    // ── Inline parser (gras, italique, code inline) ────────────────────

    private static void AddInlines(InlineCollection inlines, string text)
    {
        // Pattern : **gras** | *italique* | `code` | ***gras+italique***
        var pattern = new Regex(
            @"(\*\*\*(.+?)\*\*\*|\*\*(.+?)\*\*|\*(.+?)\*|`(.+?)`)",
            RegexOptions.Singleline);

        var last = 0;
        foreach (Match m in pattern.Matches(text))
        {
            // Texte avant
            if (m.Index > last)
                inlines.Add(new Run(text[last..m.Index])
                {
                    Foreground = new SolidColorBrush(TextColor)
                });

            if (m.Groups[1].Value.StartsWith("***"))
            {
                // Gras + italique
                inlines.Add(new Run(m.Groups[2].Value)
                {
                    FontWeight = FontWeights.Bold,
                    FontStyle  = FontStyles.Italic,
                    Foreground = new SolidColorBrush(HeadingColor)
                });
            }
            else if (m.Groups[1].Value.StartsWith("**"))
            {
                // Gras
                inlines.Add(new Run(m.Groups[3].Value)
                {
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(HeadingColor)
                });
            }
            else if (m.Groups[1].Value.StartsWith("*"))
            {
                // Italique
                inlines.Add(new Run(m.Groups[4].Value)
                {
                    FontStyle  = FontStyles.Italic,
                    Foreground = new SolidColorBrush(TextColor)
                });
            }
            else if (m.Groups[1].Value.StartsWith("`"))
            {
                // Code inline — fond sombre arrondi simulé via Border dans InlineUIContainer
                var codeBorder = new Border
                {
                    Background    = new SolidColorBrush(InlineCodeBg),
                    CornerRadius  = new CornerRadius(3),
                    Padding       = new Thickness(4, 1, 4, 1),
                    Child         = new TextBlock
                    {
                        Text       = m.Groups[5].Value,
                        Foreground = new SolidColorBrush(InlineCodeColor),
                        FontFamily = new FontFamily("Consolas, Courier New"),
                        FontSize   = 12,
                    }
                };
                inlines.Add(new InlineUIContainer(codeBorder)
                {
                    BaselineAlignment = BaselineAlignment.Center
                });
            }

            last = m.Index + m.Length;
        }

        // Reste
        if (last < text.Length)
            inlines.Add(new Run(text[last..])
            {
                Foreground = new SolidColorBrush(TextColor)
            });
    }

    // ── Builders de blocs ──────────────────────────────────────────────

    private static Paragraph BuildHeading(string text, int level)
    {
        var para = new Paragraph
        {
            Margin = level == 1
                ? new Thickness(0, 14, 0, 6)
                : level == 2
                    ? new Thickness(0, 10, 0, 4)
                    : new Thickness(0, 8, 0, 3)
        };

        var (fontSize, color, weight) = level switch
        {
            1 => (19.0, H1Color, FontWeights.Bold),
            2 => (16.0, H2Color, FontWeights.SemiBold),
            _ => (14.0, H3Color, FontWeights.SemiBold)
        };

        // Barre colorée devant H2/H3
        if (level >= 2)
        {
            para.BorderBrush     = new SolidColorBrush(BulletColor);
            para.BorderThickness = new Thickness(2, 0, 0, 0);
            para.Padding         = new Thickness(8, 0, 0, 0);
        }

        para.Inlines.Add(new Run(text)
        {
            FontSize   = fontSize,
            FontWeight = weight,
            Foreground = new SolidColorBrush(color)
        });

        return para;
    }

    private static Block BuildCodeBlock(string code, string lang)
    {
        // Conteneur du bloc de code
        var border = new Border
        {
            Background    = new SolidColorBrush(CodeBgColor),
            CornerRadius  = new CornerRadius(6),
            Padding       = new Thickness(0),
            Margin        = new Thickness(0, 6, 0, 6),
        };

        var stack = new StackPanel();

        // Header avec le langage
        if (!string.IsNullOrEmpty(lang))
        {
            var header = new Border
            {
                Background    = new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30)),
                CornerRadius  = new CornerRadius(6, 6, 0, 0),
                Padding       = new Thickness(12, 5, 12, 5),
            };
            header.Child = new TextBlock
            {
                Text       = lang.ToUpper(),
                Foreground = new SolidColorBrush(BulletColor),
                FontFamily = new FontFamily("Consolas, Courier New"),
                FontSize   = 10,
                FontWeight = FontWeights.SemiBold
            };
            stack.Children.Add(header);
        }

        // Code avec AvalonEdit
        var editor = new TextEditor
        {
            Text            = code,
            IsReadOnly      = true,
            Background      = new SolidColorBrush(CodeBgColor),
            Foreground      = new SolidColorBrush(CodeTextColor),
            FontFamily      = new FontFamily("Consolas, Courier New"),
            FontSize        = 12,
            Padding         = new Thickness(12, 8, 12, 8),
            BorderThickness = new Thickness(0),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility   = ScrollBarVisibility.Disabled,
            WordWrap        = false,
        };

        // Syntax highlighting selon le langage
        var highlightingName = lang switch
        {
            "cs" or "csharp"          => "C#",
            "cpp" or "c++"            => "C++",
            "py" or "python"          => "Python",
            "js" or "javascript"      => "JavaScript",
            "json"                    => "JavaScript",
            "xml" or "xaml"           => "XML",
            "html"                    => "HTML",
            "shader" or "hlsl"        => "C",
            _                         => null
        };

        if (highlightingName is not null)
        {
            try
            {
                editor.SyntaxHighlighting =
                    HighlightingManager.Instance.GetDefinition(highlightingName);
            }
            catch { /* pas de highlighting si non trouvé */ }
        }

        // Calcule la hauteur en fonction du nombre de lignes
        var lineCount = code.Split('\n').Length;
        editor.MinHeight = Math.Min(lineCount * 18 + 20, 400);

        stack.Children.Add(editor);
        border.Child = stack;

        return new BlockUIContainer(border)
        {
            Margin = new Thickness(0, 4, 0, 4)
        };
    }

    private static Block BuildSeparator()
    {
        var sep = new Border
        {
            Height      = 1,
            Background  = new SolidColorBrush(SeparatorColor),
            Margin      = new Thickness(0, 8, 0, 8),
        };
        return new BlockUIContainer(sep);
    }
}
