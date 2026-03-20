using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ElRacoonAI.Models
{
    /// <summary>
    /// Représente un message dans une conversation Ollama.
    /// Role : "system" | "user" | "assistant"
    /// </summary>
    public record Message(string Role, string Content)
    {
        /// <summary>Message système (system prompt construit par le profil actif)</summary>
        public static Message System(string content) => new("system", content);

        /// <summary>Message de l'utilisateur</summary>
        public static Message User(string content) => new("user", content);

        /// <summary>Message de l'IA</summary>
        public static Message Assistant(string content) => new("assistant", content);
    }
}
