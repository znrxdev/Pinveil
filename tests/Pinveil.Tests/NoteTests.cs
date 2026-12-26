using Pinveil.Models;
using Pinveil.Services;
using Pinveil.ViewModels;

namespace Pinveil.Tests;

public sealed class NoteTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "Pinveil.Tests", Guid.NewGuid().ToString("N"));
    private NoteRepository Repository() => new(new JsonStore(_directory));

    [Fact]
    public void DraftAndRevertedEditsControlSaveCommand()
    {
        var repository = Repository();
        var board = new BoardViewModel(repository);
        board.Create(NoteKind.Text);
        var note = Assert.Single(board.DisplayedNotes);
        Assert.True(note.IsDraft);
        Assert.True(note.SaveCommand.CanExecute(null));
        Assert.Empty(repository.Data.Notes);
        note.SaveCommand.Execute(null);
        Assert.False(note.IsDraft);
        Assert.False(note.SaveCommand.CanExecute(null));
        note.Title = "Changed";
        note.Content = "Multiline\ntext";
        note.Color = NoteColors.Palette[1];
        Assert.True(note.SaveCommand.CanExecute(null));
        note.Title = "Untitled";
        note.Content = "";
        note.Color = NoteColors.Palette[0];
        Assert.False(note.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void HidingPersistsVisibilityWithoutSavingContent()
    {
        var board = new BoardViewModel(Repository());
        board.Create(NoteKind.Text);
        var note = Assert.Single(board.DisplayedNotes);
        note.Content = "Saved";
        note.SaveCommand.Execute(null);
        note.Content = "Draft edit";
        var visibilityChanges = new List<(Guid Id, bool Hidden)>();
        board.DisplayChanged += removal =>
        {
            if (removal is { Reason: CardRemovalReason.Visibility, Note: var moved })
            {
                Assert.DoesNotContain(moved, board.DisplayedNotes);
                Assert.Equal(moved.IsHidden, Assert.Single(Repository().Data.Notes).IsHidden);
                visibilityChanges.Add((moved.Id, moved.IsHidden));
            }
        };
        note.VisibilityCommand.Execute(null);
        Assert.Empty(board.DisplayedNotes);
        var persisted = Assert.Single(Repository().Data.Notes);
        Assert.Equal("Saved", persisted.Content);
        Assert.True(persisted.IsHidden);
        board.ShowHidden = true;
        Assert.Same(note, Assert.Single(board.DisplayedNotes));
        Assert.Equal("Draft edit", note.Content);
        Assert.True(note.IsDirty);
        note.VisibilityCommand.Execute(null);
        Assert.False(Assert.Single(Repository().Data.Notes).IsHidden);
        Assert.Equal([(note.Id, true), (note.Id, false)], visibilityChanges);
        board.ShowHidden = false;
        board.Delete(note);
        Assert.Empty(Repository().Data.Notes);
    }

    [Fact]
    public void HiddenDraftRemainsInMemoryAndSaveAllPersistsIt()
    {
        var board = new BoardViewModel(Repository());
        board.Create(NoteKind.Text);
        var note = Assert.Single(board.DisplayedNotes);
        note.Content = "Hidden draft";
        note.VisibilityCommand.Execute(null);
        Assert.Empty(Repository().Data.Notes);
        Assert.True(board.HasDirtyNotes);
        Assert.True(board.SaveAll());
        Assert.False(board.HasDirtyNotes);
        var persisted = Assert.Single(Repository().Data.Notes);
        Assert.True(persisted.IsHidden);
        Assert.Equal("Hidden draft", persisted.Content);
    }

    [Fact]
    public void TaskChangesAreTrackedAndReloaded()
    {
        var board = new BoardViewModel(Repository());
        board.Create(NoteKind.Tasks);
        var note = Assert.Single(board.DisplayedNotes);
        note.SaveCommand.Execute(null);
        note.AddTaskCommand.Execute(null);
        var task = Assert.Single(note.Tasks);
        task.Text = "Read Avalonia docs";
        task.IsCompleted = true;
        Assert.Equal("1 / 1 done", note.TaskProgress);
        Assert.True(note.IsDirty);
        note.SaveCommand.Execute(null);
        Assert.False(note.IsDirty);
        var reloaded = Assert.Single(new BoardViewModel(Repository()).DisplayedNotes);
        Assert.True(Assert.Single(reloaded.Tasks).IsCompleted);
        Assert.Equal("Read Avalonia docs", Assert.Single(reloaded.Tasks).Text);
        task.IsCompleted = false;
        Assert.True(note.IsDirty);
        task.IsCompleted = true;
        Assert.False(note.IsDirty);
        task.RemoveCommand.Execute(null);
        Assert.True(note.IsDirty);
        Assert.Empty(note.Tasks);
    }

    [Fact]
    public void DirtyStateAndTaskProgressNotifyOnlyWhenTheirValuesChange()
    {
        var board = new BoardViewModel(Repository());
        board.Create(NoteKind.Tasks);
        var note = Assert.Single(board.DisplayedNotes);
        note.AddTaskCommand.Execute(null);
        var task = Assert.Single(note.Tasks);
        task.Text = "Original";
        note.SaveCommand.Execute(null);

        var properties = new List<string?>();
        note.PropertyChanged += (_, e) => properties.Add(e.PropertyName);
        var commandChanges = 0;
        note.SaveCommand.CanExecuteChanged += (_, _) => commandChanges++;

        task.Text = "Edit";
        task.Text = "Another edit";
        note.Title = "Changed title";
        Assert.True(note.IsDirty);
        Assert.Equal(1, properties.Count(p => p == nameof(NoteViewModel.IsDirty)));
        Assert.DoesNotContain(nameof(NoteViewModel.TaskProgress), properties);
        Assert.Equal(1, commandChanges);

        task.IsCompleted = true;
        Assert.Equal("1 / 1 done", note.TaskProgress);
        Assert.Contains(nameof(NoteViewModel.TaskProgress), properties);
        task.IsCompleted = false;
        task.Text = "Original";
        note.Title = "Checklist";
        Assert.False(note.IsDirty);
        Assert.False(note.SaveCommand.CanExecute(null));
        Assert.Equal(2, commandChanges);

        note.AddTaskCommand.Execute(null);
        Assert.True(note.IsDirty);
        note.Tasks[^1].RemoveCommand.Execute(null);
        Assert.False(note.IsDirty);
        Assert.Equal(4, commandChanges);
    }

    [Fact]
    public void FailedWritesKeepPendingChanges()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "pinveil.json"), "{corrupt");
        var board = new BoardViewModel(Repository());
        board.Create(NoteKind.Text);
        var note = Assert.Single(board.DisplayedNotes);
        note.SaveCommand.Execute(null);
        Assert.True(note.IsDirty);
        Assert.True(board.HasMessage);
        Assert.False(board.SaveAll());
        Assert.Equal("{corrupt", File.ReadAllText(Path.Combine(_directory, "pinveil.json")));
    }

    [Fact]
    public void DeletionPublishesOnlyOnceAndAfterTheWrite()
    {
        var board = new BoardViewModel(Repository());
        board.Create(NoteKind.Text);
        var note = Assert.Single(board.DisplayedNotes);
        note.SaveCommand.Execute(null);
        var changes = new List<CardRemoval>();
        board.DisplayChanged += change =>
        {
            if (change is not { } removal) return;
            Assert.Empty(Repository().Data.Notes);
            Assert.Empty(board.DisplayedNotes);
            changes.Add(removal);
        };

        var backupPath = Path.Combine(_directory, "pinveil.json.bak");
        Directory.CreateDirectory(backupPath);
        board.Delete(note);
        Assert.Empty(changes);
        Assert.Same(note, Assert.Single(board.DisplayedNotes));
        Directory.Delete(backupPath);
        board.Delete(note);
        board.Delete(note);
        Assert.Equal(new CardRemoval(note, CardRemovalReason.Deletion), Assert.Single(changes));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
