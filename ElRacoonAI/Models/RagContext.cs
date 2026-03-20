using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ElRacoonAI.Models
{
    /// <summary>
    /// Résultat d'une recherche sémantique dans Qdrant.
    /// Passé au profil actif pour enrichir le system prompt.
    /// </summary>
    public record RagContext(
        string Collection,        // ex: "unity_knowledge"
        IReadOnlyList<RagChunk> Chunks
    );

    public record RagChunk(
        string Text,              // contenu du chunk
        float Score,              // score de similarité (0.0 → 1.0)
        string? Source = null     // nom du fichier source si disponible
    );
}
