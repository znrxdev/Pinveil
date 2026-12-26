using Pinveil.Models;

namespace Pinveil.ViewModels;

public sealed class TaskViewModel : ObservableObject
{
    private string _text;
    private bool _isCompleted;
    public Guid Id { get; }
    public RelayCommand RemoveCommand { get; }

    public TaskViewModel(NoteTask task, Action<TaskViewModel> remove)
    {
        Id = task.Id;
        _text = task.Text;
        _isCompleted = task.IsCompleted;
        RemoveCommand = new RelayCommand(_ => remove(this));
    }

    public string Text { get => _text; set => Set(ref _text, value); }
    public bool IsCompleted
    {
        get => _isCompleted;
        set => Set(ref _isCompleted, value);
    }
    public NoteTask Snapshot() => new(Id, Text, IsCompleted);
}
