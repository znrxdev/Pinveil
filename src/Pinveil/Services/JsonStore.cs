using System.Text.Json;
using System.Text.Json.Serialization;
using Pinveil.Models;

namespace Pinveil.Services;

public sealed class JsonStore
{
    private readonly string _path;
    private readonly string _backup;
    private bool _writeBlocked;
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        RespectRequiredConstructorParameters = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new PreferencesJsonConverter(), new JsonStringEnumConverter() }
    };

    public JsonStore(string directory)
    {
        _path = Path.Combine(directory, "pinveil.json");
        _backup = _path + ".bak";
    }

    public string? Warning { get; private set; }

    // La deserialización no garantiza que los valores requeridos sean válidos.
    // Se valida el esquema antes de permitir que una escritura reemplace datos.
    public AppData Load()
    {
        try
        {
            return Read(_path);
        }
        catch (UnsupportedSchemaException error)
        {
            BlockWrites(error.Message);
            return AppData.Empty;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            return Recover(error);
        }
    }

    private AppData Recover(Exception error)
    {
        AppData recovered;
        try
        {
            recovered = Read(_backup);
        }
        catch (Exception backupError) when (IsStorageError(backupError))
        {
            if (IsMissing(error) && IsMissing(backupError)) return AppData.Empty;
            BlockWrites($"Data could not be loaded. {error.Message} / {backupError.Message}");
            return AppData.Empty;
        }

        try
        {
            if (!IsMissing(error))
            {
                var preserved = _path + $".corrupt-{Guid.NewGuid():N}";
                File.Move(_path, preserved);
                Warning = $"Recovered the previous backup. Damaged data preserved at {preserved}.";
            }
            else Warning = "Recovered the previous backup. The main file was missing.";
            Write(recovered);
        }
        catch (Exception recoveryError) when (IsStorageError(recoveryError))
        {
            BlockWrites($"Loaded the backup, but could not restore the main file. {recoveryError.Message}");
        }
        return recovered;
    }

    private void BlockWrites(string message)
    {
        _writeBlocked = true;
        Warning = $"{message} Writes are disabled for this session. Check {_path}.";
    }

    private static bool IsMissing(Exception error) =>
        error is FileNotFoundException or DirectoryNotFoundException;

    private sealed class UnsupportedSchemaException(int version) :
        IOException($"Pinveil cannot open data with schema version {version}.");

    private static AppData Read(string path)
    {
        using var stream = File.OpenRead(path);
        var data = JsonSerializer.Deserialize<AppData>(stream, Options);
        if (data is not null && data.SchemaVersion != 1)
            throw new UnsupportedSchemaException(data.SchemaVersion);
        if (data is null || data.Notes is null ||
            data.Preferences?.Hotkey?.IsValid != true || !Enum.IsDefined(data.Preferences.AnimationMode) ||
            data.Notes.Any(n => n is null || n.Id == Guid.Empty || n.Title is null ||
                n.Content is null || !Enum.IsDefined(n.Kind) || !NoteColors.Palette.Contains(n.Color) ||
                n.Tasks is null || n.Tasks.Any(t => t is null || t.Id == Guid.Empty || t.Text is null) ||
                n.Tasks.Select(t => t.Id).Distinct().Count() != n.Tasks.Length) ||
            data.Notes.Select(n => n.Id).Distinct().Count() != data.Notes.Length)
            throw new JsonException("Invalid or unsupported Pinveil data.");
        return data;
    }

    public void Write(AppData data)
    {
        if (_writeBlocked) throw new IOException("Storage is read-only until the damaged data is recovered.");
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            // El temporal vive en el mismo volumen. Flush(true) y File.Replace
            // reducen la ventana de pérdida de datos y conservan la versión anterior.
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, data, Options);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(_path)) File.Replace(temp, _path, _backup);
            else File.Move(temp, _path);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public static bool IsStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException;
}
