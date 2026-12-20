namespace Winimize;

internal sealed record Choice(string Kind, string[] Selected, bool Restore = false)
{
    internal static readonly string[] Types = ["Conservador", "Personalizado", "Máximo"];
    public static bool Wants(Setting item, int mode, ISet<string> custom, bool restart) =>
        item.Separate ? restart : mode switch { 0 => item.Id == "edgeStart", 1 => custom.Contains(item.Id), 2 => !Profiles.Optional(item), _ => false };
}
internal sealed class History
{
    public string? Owner { get; set; }
    public Guid MaximumId { get; set; }
    public Dictionary<string, Entry> Changes { get; set; } = new();
    // Keep the original on-disk field so existing backups continue to work.
    [System.Text.Json.Serialization.JsonPropertyName("Profile")]
    public string? SavedType { get; set; }
    public string[]? Selected { get; set; }
    public string[]? Custom { get; set; }
    public bool Incomplete { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? TypeName => SavedType switch
    {
        "Personalizável" => "Personalizado",
        "Conservador" or "Personalizado" or "Máximo" => SavedType,
        _ => null
    };
    public bool Matches(Choice choice) => !choice.Restore && TypeName == choice.Kind && Selected != null &&
        Selected.ToHashSet().SetEquals(choice.Selected);
    public void Remember(Choice choice, bool incomplete)
    {
        Incomplete = incomplete;
        if (choice.Restore)
        {
            if (!incomplete) { SavedType = null; Selected = null; }
            return;
        }
        SavedType = choice.Kind;
        Selected = choice.Selected;
        if (choice.Kind == "Personalizado") Custom = choice.Selected.Where(id => id != "restart").ToArray();
    }
}
