using Pinveil.Models;

namespace Pinveil.Services;

// El repositorio contiene únicamente las versiones guardadas. Los ViewModels
// mantienen borradores independientes. Se publica un nuevo estado tras escribirlo.
public sealed class NoteRepository
{
    private readonly JsonStore _store;
    public AppData Data { get; private set; }
    public string? Warning => _store.Warning;

    public NoteRepository(JsonStore store)
    {
        _store = store;
        Data = store.Load();
    }

    public void Save(Note note) => Commit(Data with
    {
        Notes = [.. Data.Notes.Where(n => n.Id != note.Id), note]
    });

    public void SetVisibility(Guid id, bool hidden) => Commit(Data with
    {
        Notes = Data.Notes.Select(n => n.Id == id ? n with { IsHidden = hidden } : n).ToArray()
    });

    public void Delete(Guid id) => Commit(Data with
    {
        Notes = Data.Notes.Where(n => n.Id != id).ToArray()
    });

    public void SavePreferences(Preferences preferences) => Commit(Data with { Preferences = preferences });

    public void SaveAll(IEnumerable<Note> notes)
    {
        var updated = notes.ToDictionary(n => n.Id);
        Commit(Data with { Notes = [.. Data.Notes.Where(n => !updated.ContainsKey(n.Id)), .. updated.Values] });
    }

    private void Commit(AppData data)
    {
        _store.Write(data);
        Data = data;
    }
}
