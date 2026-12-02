using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sada.Services;

public static class Json
{
    public static readonly JsonSerializerOptions Compact = Create(false);
    public static readonly JsonSerializerOptions Pretty = Create(true);

    private static JsonSerializerOptions Create(bool indented)
    {
        var o = new JsonSerializerOptions
        {
            WriteIndented = indented,
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep Arabic text readable in exports
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        o.Converters.Add(new JsonStringEnumConverter());
        return o;
    }

    public static string Serialize<T>(T value, bool pretty = false)
        => JsonSerializer.Serialize(value, pretty ? Pretty : Compact);

    public static T? Deserialize<T>(string json)
        => JsonSerializer.Deserialize<T>(json, Compact);

    /// <summary>Deep copy through JSON (used for "Cancel" in editors and for duplicating).</summary>
    public static T Clone<T>(T value) => Deserialize<T>(Serialize(value))!;
}
