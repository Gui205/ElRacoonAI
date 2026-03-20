using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ElRacoonAI.Models
{
    /// <summary>
    /// Résultats d'une recherche SearXNG.
    /// Passé au profil actif pour enrichir le system prompt.
    /// </summary>
    public record WebContext(
        string Query,
        IReadOnlyList<WebResult> Results
    );

    public record WebResult(
        string Title,
        string Url,
        string Snippet             // résumé court du résultat
    );
}
