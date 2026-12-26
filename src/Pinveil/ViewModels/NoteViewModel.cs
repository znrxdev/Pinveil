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
        Tasks = new(_tasks);
        foreach (var task in note.Tasks) AddTask(task);
        SaveCommand = new(_ => save(this), _ => IsDirty);
        VisibilityCommand = new(_ => visibility(this));
        DeleteCommand = new(_ => delete(this));
        AddTaskCommand = new(_ => { AddTask(new(Guid.NewGuid(), "", false)); Changed(); });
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

    // La comparación se hace con una instantánea guardada, por lo que deshacer
    // manualmente un cambio vuelve a deshabilitar Guardar.
    public bool IsDirty => _saved is null || Title != _saved.Title || Content != _saved.Content ||
        Color != _saved.Color || !Tasks.Select(t => t.Snapshot()).SequenceEqual(_saved.Tasks);

    public Note Snapshot() => new(Id, Title, Content, Kind, Color, CreatedAt,
        DateTimeOffset.UtcNow, IsHidden, Tasks.Select(t => t.Snapshot()).ToArray());

    public void MarkSaved(Note snapshot)
    {
        _saved = snapshot;
        Changed();
        Notify(nameof(IsDraft));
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
        Changed();
    }

    private void OnTaskChanged(object? sender, PropertyChangedEventArgs e) => Changed();

    private void Changed()
    {
        Notify(nameof(IsDirty));
        Notify(nameof(SaveHint));
        Notify(nameof(StateLabel));
        Notify(nameof(TaskProgress));
        SaveCommand.Refresh();
    }
}
