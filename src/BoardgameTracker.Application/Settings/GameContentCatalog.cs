using System.Diagnostics;
using System.Text.Json;

namespace BoardgameTracker.Application.Settings;

/// <summary>Validates language metadata and resolves localized material names by type and stable key.</summary>
public abstract class GameContentCatalog {
    private readonly Dictionary<(string Type, string Id), Dictionary<string, string>> _names = [];
    public GameContentLanguages Languages { get; }

    protected GameContentCatalog(string gameKey, JsonDocument document) {
        JsonElement root = document.RootElement;
        string defaultLanguage = root.GetProperty("defaultLanguage").GetString()!;
        string[] supportedLanguages = root.GetProperty("supportedLanguages").EnumerateArray()
            .Select(language => language.GetString()!).ToArray();
        if (string.IsNullOrWhiteSpace(defaultLanguage) || !supportedLanguages.Contains(defaultLanguage)
            || supportedLanguages.Any(language => language.Length != 2 || language.Any(character => character is < 'a' or > 'z'))
            || supportedLanguages.Distinct(StringComparer.Ordinal).Count() != supportedLanguages.Length)
            throw new InvalidDataException("Invalid content languages.");
        Languages = new(gameKey, defaultLanguage, Array.AsReadOnly(supportedLanguages));
    }

    protected void ReadNames(JsonElement objects, string type) {
        foreach (JsonProperty item in objects.EnumerateObject()) {
            Dictionary<string, string> translations = [];
            foreach (JsonProperty name in item.Value.GetProperty("name").EnumerateObject()) {
                if (!Languages.SupportedLanguages.Contains(name.Name) || string.IsNullOrWhiteSpace(name.Value.GetString()))
                    throw new InvalidDataException("Invalid content name.");
                translations.Add(name.Name, name.Value.GetString()!);
            }
            _names.Add((type, item.Name), translations);
        }
    }

    public string ResolveName(string resourceType, string objectId, string? userName, string selectedLanguage, string appLanguage) {
        if (userName is not null)
            return userName;
        if (_names.TryGetValue((resourceType, objectId), out Dictionary<string, string>? translations)) {
            foreach (string language in new[] { selectedLanguage, appLanguage, Languages.DefaultContentLanguage }.Distinct(StringComparer.Ordinal)) {
                if (Languages.SupportedLanguages.Contains(language) && translations.TryGetValue(language, out string? name))
                    return name;
            }
        }
        // Stable diagnostics make missing shipped resources visible during development.
        string missing = $"[missing:{Languages.GameKey}/{resourceType}/{objectId}/name]";
        Debug.WriteLine(missing);
        return missing;
    }
}
