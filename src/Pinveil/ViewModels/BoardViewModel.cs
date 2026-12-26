using System.Collections.ObjectModel;
using Pinveil.Models;
using Pinveil.Services;

namespace Pinveil.ViewModels;

public enum CardRemovalReason { Visibility, Deletion }
public readonly record struct CardRemoval(NoteViewModel Note, CardRemovalReason Reason);

public sealed class BoardViewModel : ObservableObject
{
    private readonly NoteRepository _repository;
    private readonly List<NoteViewModel> _notes = [];
    private bool _showHidden;
    private string _message = "";
    public ObservableCollection<NoteViewModel> DisplayedNotes { get; } = [];
    public RelayCommand NewTextCommand { get; }
    public RelayCommand NewTasksCommand { get; }
    public RelayCommand VisibleCommand { get; }
    public RelayCommand HiddenCommand { get; }
    public event Action<NoteViewModel>? DeleteRequested;
    public event Action<CardRemoval?>? DisplayChanged;

    public BoardViewModel(NoteRepository repository)
    {
        _repository = repository;
        foreach (var note in repository.Data.Notes.OrderBy(n => n.CreatedAt))
            _notes.Add(CreateViewModel(note, false));
        NewTextCommand = new(_ => Create(NoteKind.Text));
        NewTasksCommand = new(_ => Create(NoteKind.Tasks));
        VisibleCommand = new(_ => ShowHidden = false);
        HiddenCommand = new(_ => ShowHidden = true);
        Message = repository.Warning ?? "";
        UpdateDisplay();
    }

    public Preferences Preferences => _repository.Data.Preferences;
    public string ShortcutLabel => Preferences.Hotkey.ToString();
    public bool HasDirtyNotes => _notes.Any(n => n.IsDirty);
    public bool ShowHidden { get => _showHidden; set { if (Set(ref _showHidden, value)) UpdateDisplay(); } }
    public string Message { get => _message; set { if (Set(ref _message, value)) Notify(nameof(HasMessage)); } }
    public bool HasMessage => !string.IsNullOrWhiteSpace(Message);
    public string BoardLabel => ShowHidden ? "Hidden notes" : "Your notes";
    public string VisibleLabel => $"Board  ·  {_notes.Count(n => !n.IsHidden)}";
    public string HiddenLabel => $"Hidden  ·  {_notes.Count(n => n.IsHidden)}";
    public string EmptyHeading => ShowHidden ? "Nothing tucked away" : "A little room for thought";
    public string EmptyDetail => ShowHidden ? "Hidden notes will appear here. Restore any note to your board." :
        "Add a note for a thought, or a checklist for the next small thing.";

    public void Create(NoteKind kind)
    {
        var now = DateTimeOffset.UtcNow;
        var note = new Note(Guid.NewGuid(), kind == NoteKind.Text ? "Untitled" : "Checklist", "",
            kind, NoteColors.Palette[_notes.Count % NoteColors.Palette.Length], now, now, false, []);
        _notes.Add(CreateViewModel(note, true));
        ShowHidden = false;
        UpdateDisplay();
    }

    private NoteViewModel CreateViewModel(Note note, bool draft) =>
        new(note, draft, Save, ToggleVisibility, n => DeleteRequested?.Invoke(n));

    private void Save(NoteViewModel note) => TryOperation(() =>
    {
        var snapshot = note.Snapshot();
        _repository.Save(snapshot);
        note.MarkSaved(snapshot);
        Message = "";
    });

    private void ToggleVisibility(NoteViewModel note) => TryOperation(() =>
    {
        if (!note.IsDraft) _repository.SetVisibility(note.Id, !note.IsHidden);
        note.SetHidden(!note.IsHidden);
        UpdateDisplay(new(note, CardRemovalReason.Visibility));
    });

    public void Delete(NoteViewModel note) => TryOperation(() =>
    {
        if (!_notes.Contains(note)) return;
        if (!note.IsDraft) _repository.Delete(note.Id);
        _notes.Remove(note);
        UpdateDisplay(new(note, CardRemovalReason.Deletion));
    });

    public bool SaveAll() => TryOperation(() =>
    {
        var pending = _notes.Where(n => n.IsDirty).Select(n => (View: n, Snapshot: n.Snapshot())).ToArray();
        _repository.SaveAll(pending.Select(p => p.Snapshot));
        foreach (var item in pending) item.View.MarkSaved(item.Snapshot);
    });

    public void SavePreferences(Preferences preferences)
    {
        _repository.SavePreferences(preferences);
        Notify(nameof(Preferences));
        Notify(nameof(ShortcutLabel));
    }

    private bool TryOperation(Action operation)
    {
        try { operation(); return true; }
        catch (Exception error) when (JsonStore.IsStorageError(error))
        {
            Message = $"Could not save changes. {error.Message}";
            return false;
        }
    }

    private void UpdateDisplay(CardRemoval? removal = null)
    {
        var visible = _notes.Where(n => n.IsHidden == ShowHidden).ToArray();
        foreach (var note in DisplayedNotes.Where(n => !visible.Contains(n)).ToArray())
            DisplayedNotes.Remove(note);
        for (var index = 0; index < visible.Length; index++)
            if (!DisplayedNotes.Contains(visible[index])) DisplayedNotes.Insert(index, visible[index]);
        Notify(nameof(BoardLabel));
        Notify(nameof(VisibleLabel));
        Notify(nameof(HiddenLabel));
        Notify(nameof(EmptyHeading));
        Notify(nameof(EmptyDetail));
        DisplayChanged?.Invoke(removal);
    }
}
