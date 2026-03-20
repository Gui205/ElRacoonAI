using ElRacoonAI.Models;

namespace ElRacoonAI.Models;

/// <summary>
/// Représente une conversation complète sauvegardée en JSON local.
/// </summary>
public class Conversation
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = "Nouvelle conversation";
    public string ProfileName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public List<Message> Messages { get; set; } = [];

    /// <summary>Nombre de messages (affiché dans la liste)</summary>
    public int MessageCount => Messages.Count;

    /// <summary>Badge court du profil (GC / FC / Di / BO)</summary>
    public string ProfileBadge => ProfileName switch
    {
        "Game Concept" => "GC",
        "Fast Coding"  => "FC",
        "Discussion"   => "Di",
        "The Big One"  => "BO",
        _              => "?"
    };

    /// <summary>Groupe de date pour l'affichage dans la liste</summary>
    public string DateGroup
    {
        get
        {
            var today = DateTime.Today;
            var diff = (today - UpdatedAt.Date).Days;
            return diff switch
            {
                0 => "Aujourd'hui",
                1 => "Hier",
                <= 7 => "Cette semaine",
                <= 30 => "Ce mois",
                _ => UpdatedAt.ToString("MMMM yyyy")
            };
        }
    }
}
