using System.Collections.ObjectModel;
using System.ComponentModel;
using Pinveil.Models;

namespace Pinveil.ViewModels;

public sealed class NoteViewModel : ObservableObject
{
    private Note? _saved;
    private string _title;
    private string _content;
    private string _color;
    private bool _hidden;
    private bool _isDirty;
    public Guid Id { get; }
    public NoteKind Kind { get; }
    public DateTimeOffset CreatedAt { get; }
    public bool IsText => Kind == NoteKind.Text;
    public bool IsTasks => Kind == NoteKind.Tasks;

    // ObservableCollection permite que el ItemsControl refleje altas y bajas.
    // La edición interna de cada tarea requiere además PropertyChanged.
    private readonly ObservableCollection<TaskViewModel> _tasks = [];
    public ReadOnlyObservableCollection<TaskViewModel> Tasks { get; }
    public IReadOnlyList<string> Colors => NoteColors.Palette;
    public RelayCommand SaveCommand { get; }
    public RelayCommand VisibilityCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand AddTaskCommand { get; }
    public RelayCommand ColorCommand { get; }

    public NoteViewModel(Note note, bool isNew, Action<NoteViewModel> save,
        Action<NoteViewModel> visibility, Action<NoteViewModel> delete)
    {
        _saved = isNew ? null : note;
        Id = note.Id;
        Kind = note.Kind;
        CreatedAt = note.CreatedAt;
        _title = note.Title;
        _content = note.Content;
        _color = note.Color;
        _hidden = note.IsHidden;
        _isDirty = isNew;
        Tasks = new(_tasks);
        foreach (var task in note.Tasks) AddTask(task);
        SaveCommand = new(_ => save(this), _ => IsDirty);
        VisibilityCommand = new(_ => visibility(this));
        DeleteCommand = new(_ => delete(this));
        AddTaskCommand = new(_ => { AddTask(new(Guid.NewGuid(), "", false)); Changed(taskProgressChanged: true); });
        ColorCommand = new(value => { if (value is string color && Colors.Contains(color)) Color = color; });
    }

    public string Title { get => _title; set { if (Set(ref _title, value)) Changed(); } }
    public string Content { get => _content; set { if (Set(ref _content, value)) Changed(); } }
    public string Color { get => _color; set { if (Set(ref _color, value)) Changed(); } }
    public bool IsHidden => _hidden;
    public bool IsDraft => _saved is null;
    public string VisibilityHint => IsHidden ? "Restore to board" : "Hide from board";
    public string DeleteHint => IsTasks ? "Delete checklist permanently" : "Delete note permanently";
    public string SaveHint => IsDirty ? "Save changes" : "No changes to save";
    public string TaskProgress => $"{Tasks.Count(t => t.IsCompleted)} / {Tasks.Count} done";
    public string StateLabel => IsDraft ? "Draft" : IsDirty ? "Unsaved changes" : "Saved";
    public string KindLabel => IsTasks ? "CHECKLIST" : "NOTE";

    // Los bindings y el botón consultan esta propiedad muchas veces. Solo se
    // recalcula al modificar el modelo editable o confirmar un guardado.
    public bool IsDirty => _isDirty;

    private bool HasPendingChanges()
    {
        if (_saved is null || Title != _saved.Title || Content != _saved.Content ||
            Color != _saved.Color || _tasks.Count != _saved.Tasks.Length)
            return true;

        // Comparar directamente con las tareas guardadas evita crear una
        // instantánea temporal por cada consulta. Conserva identidad y orden.
        for (var index = 0; index < _tasks.Count; index++)
        {
            var current = _tasks[index];
            var saved = _saved.Tasks[index];
            if (current.Id != saved.Id || current.Text != saved.Text || current.IsCompleted != saved.IsCompleted)
                return true;
        }
        return false;
    }

    public Note Snapshot() => new(Id, Title, Content, Kind, Color, CreatedAt,
        DateTimeOffset.UtcNow, IsHidden, Tasks.Select(t => t.Snapshot()).ToArray());

    public void MarkSaved(Note snapshot)
    {
        var wasDraft = IsDraft;
        _saved = snapshot;
        Changed(draftChanged: wasDraft);
        if (wasDraft) Notify(nameof(IsDraft));
    }

    public void SetHidden(bool value)
    {
        _hidden = value;
        if (_saved is not null) _saved = _saved with { IsHidden = value };
        Notify(nameof(IsHidden));
        Notify(nameof(VisibilityHint));
    }

    private void AddTask(NoteTask task)
    {
        var viewModel = new TaskViewModel(task, RemoveTask);
        viewModel.PropertyChanged += OnTaskChanged;
        _tasks.Add(viewModel);
    }

    private void RemoveTask(TaskViewModel task)
    {
        task.PropertyChanged -= OnTaskChanged;
        _tasks.Remove(task);
        Changed(taskProgressChanged: true);
    }

    private void OnTaskChanged(object? sender, PropertyChangedEventArgs e) =>
        Changed(taskProgressChanged: e.PropertyName == nameof(TaskViewModel.IsCompleted));

    private void Changed(bool taskProgressChanged = false, bool draftChanged = false)
    {
        var dirty = HasPendingChanges();
        var dirtyChanged = dirty != _isDirty;
        _isDirty = dirty;
        // El estado visual no cambia en cada pulsación si la nota ya estaba
        // modificada. Se avisa solo cuando cambia el valor que consume la vista.
        if (dirtyChanged)
        {
            Notify(nameof(IsDirty));
            Notify(nameof(SaveHint));
            SaveCommand.Refresh();
        }
        if (dirtyChanged || draftChanged) Notify(nameof(StateLabel));
        if (taskProgressChanged) Notify(nameof(TaskProgress));
    }
}
