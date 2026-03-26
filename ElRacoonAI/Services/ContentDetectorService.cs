using System.Text.RegularExpressions;

namespace ElRacoonAI.Services;

/// <summary>
/// Analyse le contenu d'une réponse AI et détecte les actions d'export disponibles.
/// </summary>
public class ContentDetectorService
{
    private static readonly Dictionary<string, string> LanguageExtensions = new(
        StringComparer.OrdinalIgnoreCase)
    {
        ["csharp"]    = ".cs",
        ["cs"]        = ".cs",
        ["cpp"]       = ".cpp",
        ["c++"]       = ".cpp",
        ["python"]    = ".py",
        ["py"]        = ".py",
        ["hlsl"]      = ".shader",
        ["shader"]    = ".shader",
        ["shaderlab"] = ".shader",
        ["glsl"]      = ".shader",
        ["json"]      = ".json",
        ["yaml"]      = ".yaml",
        ["yml"]       = ".yaml",
        ["markdown"]  = ".md",
        ["md"]        = ".md",
    };

    public static readonly Dictionary<string, string> FileFilters = new()
    {
        [".cs"]     = "C# Script|*.cs|Tous les fichiers|*.*",
        [".cpp"]    = "C++ File|*.cpp|Tous les fichiers|*.*",
        [".py"]     = "Python Script|*.py|Tous les fichiers|*.*",
        [".shader"] = "Shader File|*.shader|Tous les fichiers|*.*",
        [".json"]   = "JSON File|*.json|Tous les fichiers|*.*",
        [".yaml"]   = "YAML File|*.yaml|Tous les fichiers|*.*",
        [".md"]     = "Markdown File|*.md|Tous les fichiers|*.*",
    };

    public DetectionResult Detect(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return new DetectionResult([], false, false);

        var codeBlocks  = ExtractCodeBlocks(content);
        var hasMarkdown = HasStructuredMarkdown(content);
        var hasDocument = HasRichDocument(content);

        return new DetectionResult(codeBlocks, hasMarkdown, hasDocument);
    }

    // ── Extraction blocs de code ───────────────────────────────────────

    private static List<CodeBlock> ExtractCodeBlocks(string content)
    {
        var blocks  = new List<CodeBlock>();

        // Regex corrigé : évite les doubles matches
        // Matche ```lang\n...code...``` sans être greedy sur le langage
        var pattern = new Regex(
            @"```(?<lang>[a-zA-Z0-9+#_-]*)[ \t]*\r?\n(?<code>[\s\S]*?)```",
            RegexOptions.Multiline);

        foreach (Match match in pattern.Matches(content))
        {
            var lang = match.Groups["lang"].Value.Trim().ToLower();
            var code = match.Groups["code"].Value.Trim();

            if (string.IsNullOrWhiteSpace(code)) continue;

            if (string.IsNullOrEmpty(lang))
                lang = DetectLanguage(code);

            var ext = LanguageExtensions.TryGetValue(lang, out var e) ? e : ".txt";

            blocks.Add(new CodeBlock(
                Language:  lang,
                Extension: ext,
                Code:      code,
                Preview:   code.Length > 80 ? code[..80] + "…" : code));
        }

        return blocks;
    }

    private static string DetectLanguage(string code)
    {
        if (Regex.IsMatch(code,
            @"\b(namespace|using\s+\w+;|public\s+class|private\s+readonly|async\s+Task|IEnumerable)\b"))
            return "cs";

        if (Regex.IsMatch(code,
            @"\b(Shader\s+""|SubShader|CGPROGRAM|HLSLPROGRAM|float4|sampler2D|SV_Target)\b"))
            return "shader";

        if (Regex.IsMatch(code,
            @"\b(def\s+\w+|import\s+\w+|from\s+\w+\s+import|print\(|__init__)\b"))
            return "py";

        if (Regex.IsMatch(code,
            @"^\s*[\[{]") && Regex.IsMatch(code,
            @""":\s*(""|\d|true|false|null|\[|\{)"))
            return "json";

        if (Regex.IsMatch(code, @"\b(#include\s*<|std::|cout\s*<<|nullptr|->)\b"))
            return "cpp";

        return "txt";
    }

    // ── Détection Markdown ─────────────────────────────────────────────

    private static bool HasStructuredMarkdown(string content)
    {
        var headings = Regex.Matches(content, @"^#{1,4}\s+.+$", RegexOptions.Multiline);
        return headings.Count >= 2 && content.Length > 200;
    }

    // ── Détection document riche ───────────────────────────────────────

    private static bool HasRichDocument(string content)
    {
        if (Regex.IsMatch(content, @"\|.+\|.+\|")) return true;
        return content.Length > 800 &&
               Regex.IsMatch(content, @"^#{1,4}\s+.+$", RegexOptions.Multiline);
    }
}

// ── DTOs ───────────────────────────────────────────────────────────────

public record DetectionResult(
    IReadOnlyList<CodeBlock> CodeBlocks,
    bool HasMarkdown,
    bool HasDocument
)
{
    public bool HasAnyExport =>
        CodeBlocks.Count > 0 || HasMarkdown || HasDocument;
}

public record CodeBlock(
    string Language,
    string Extension,
    string Code,
    string Preview
);
