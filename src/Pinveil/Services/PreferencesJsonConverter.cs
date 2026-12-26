using System.Text.Json;
using System.Text.Json.Serialization;
using Pinveil.Models;

namespace Pinveil.Services;

internal sealed class PreferencesJsonConverter : JsonConverter<Preferences>
{
    private sealed record StoredPreferences(Hotkey Hotkey, bool StartWithWindows,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? DarkerOverlay = null,
        AnimationMode? AnimationMode = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Animations = null,
        bool SpecialAnimations = true, int? BackgroundTransparency = null);

    public override Preferences Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var data = JsonSerializer.Deserialize<StoredPreferences>(ref reader, options)
            ?? throw new JsonException("Missing preferences.");
        // Los documentos anteriores guardaban un booleano. Si ambos campos existen,
        // prevalece la selección explícita del archivo más reciente.
        var mode = data.AnimationMode ?? (data.Animations == false ? AnimationMode.Instant : AnimationMode.Balanced);
        // El modo oscuro anterior usaba un alfa de 227 sobre 255, cerca del 11 % de transparencia.
        var transparency = data.BackgroundTransparency ??
            (data.DarkerOverlay == true ? 11 : Preferences.DefaultBackgroundTransparency);
        return new Preferences(data.Hotkey, mode, data.StartWithWindows, Math.Clamp(transparency, 0, 100), data.SpecialAnimations);
    }

    public override void Write(Utf8JsonWriter writer, Preferences value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new StoredPreferences(value.Hotkey, value.StartWithWindows,
            AnimationMode: value.AnimationMode, SpecialAnimations: value.SpecialAnimations,
            BackgroundTransparency: value.BackgroundTransparency), options);
}
