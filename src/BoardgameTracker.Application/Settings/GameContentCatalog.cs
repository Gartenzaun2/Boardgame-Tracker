using System.Diagnostics;
using System.Text.Json;

namespace BoardgameTracker.Application.Settings;

/// <summary>Validates language metadata and resolves localized material names by type and stable key.</summary>
public abstract class GameContentCatalog {
    private readonly Dictionary<(string Type, string Id), Dictionary<string, string>> _namesByTypeAndId = [];
    public GameContentLanguages Languages { get; }

    protected GameContentCatalog(string gameKey, JsonDocument document) {
        JsonElement root = document.RootElement;
        string? defaultLanguage = root.GetProperty("defaultLanguage").GetString();
        string[] supportedLanguages = root.GetProperty("supportedLanguages").EnumerateArray()
            .Select(language => language.GetString() ?? throw new InvalidDataException("Missing language code.")).ToArray();
        if (string.IsNullOrWhiteSpace(defaultLanguage) || !supportedLanguages.Contains(defaultLanguage)
            || supportedLanguages.Any(language => language.Length != 2 || language.Any(character => character is < 'a' or > 'z'))
            || supportedLanguages.Distinct(StringComparer.Ordinal).Count() != supportedLanguages.Length)
            throw new InvalidDataException("Invalid content languages.");
        Languages = new(gameKey, defaultLanguage, Array.AsReadOnly(supportedLanguages));
    }

    protected void ReadNames(JsonElement objects, string type) {
        foreach (JsonProperty item in objects.EnumerateObject()) {
            Dictionary<string, string> namesByLanguage = [];
            foreach (JsonProperty name in item.Value.GetProperty("name").EnumerateObject()) {
                string? translation = name.Value.GetString();
                if (!Languages.SupportedLanguages.Contains(name.Name) || string.IsNullOrWhiteSpace(translation))
                    throw new InvalidDataException("Invalid content name.");
                namesByLanguage.Add(name.Name, translation);
            }
            _namesByTypeAndId.Add((type, item.Name), namesByLanguage);
        }
    }

    public string ResolveName(string resourceType, string objectId, string? userName, string selectedLanguage, string appLanguage) {
        if (userName != null)
            return userName;
        if (_namesByTypeAndId.TryGetValue((resourceType, objectId), out Dictionary<string, string>? namesByLanguage)) {
            foreach (string language in new[] { selectedLanguage, appLanguage, Languages.DefaultContentLanguage }.Distinct(StringComparer.Ordinal)) {
                if (Languages.SupportedLanguages.Contains(language) && namesByLanguage.TryGetValue(language, out string? name))
                    return name;
            }
        }
        // Stable diagnostics make missing shipped resources visible during development.
        string missing = $"[missing:{Languages.GameKey}/{resourceType}/{objectId}/name]";
        Debug.WriteLine(missing);
        return missing;
    }
}
