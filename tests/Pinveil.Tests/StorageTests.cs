using Pinveil.Models;
using Pinveil.Services;

namespace Pinveil.Tests;

public sealed class StorageTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "Pinveil.Tests", Guid.NewGuid().ToString("N"));
    private string PathToData => Path.Combine(_directory, "pinveil.json");

    [Fact]
    public void FirstRunAndPreferencesRoundTrip()
    {
        var repository = new NoteRepository(new JsonStore(_directory));
        Assert.Empty(repository.Data.Notes);
        Assert.Equal(Preferences.Default, repository.Data.Preferences);
        Assert.True(repository.Data.Preferences.SpecialAnimations);
        var preferences = new Preferences(new Hotkey(HotkeyModifiers.Alt, 0x70), AnimationMode.Smooth, true, 74,
            SpecialAnimations: false);
        repository.SavePreferences(preferences);
        Assert.Equal(preferences, new JsonStore(_directory).Load().Preferences);
    }

    [Fact]
    public void DamagedPrimaryRecoversBackupAndPreservesDamagedData()
    {
        var store = new JsonStore(_directory);
        store.Write(AppData.Empty);
        store.Write(AppData.Empty with { Preferences = Preferences.Default with { AnimationMode = AnimationMode.Instant } });
        File.WriteAllText(PathToData, "broken JSON");
        var recovery = new JsonStore(_directory);
        Assert.Equal(AnimationMode.Balanced, recovery.Load().Preferences.AnimationMode);
        Assert.Contains("Recovered", recovery.Warning);
        Assert.Equal("broken JSON", File.ReadAllText(Assert.Single(Directory.GetFiles(_directory, "*.corrupt-*"))));
        Assert.Equal(AnimationMode.Balanced, new JsonStore(_directory).Load().Preferences.AnimationMode);
    }

    [Fact]
    public void UnsupportedSchemaBlocksWrites()
    {
        var store = new JsonStore(_directory);
        store.Write(AppData.Empty);
        store.Write(AppData.Empty with { SchemaVersion = 99 });
        var bytes = File.ReadAllBytes(PathToData);
        var recovery = new JsonStore(_directory);
        recovery.Load();
        Assert.NotNull(recovery.Warning);
        Assert.Throws<IOException>(() => recovery.Write(AppData.Empty));
        Assert.Equal(bytes, File.ReadAllBytes(PathToData));
    }

    [Fact]
    public void MissingPrimaryRestoresBackup()
    {
        var store = new JsonStore(_directory);
        store.Write(AppData.Empty with { Preferences = Preferences.Default with { BackgroundTransparency = 80 } });
        store.Write(AppData.Empty);
        File.Delete(PathToData);
        var recovery = new JsonStore(_directory);
        Assert.Equal(80, recovery.Load().Preferences.BackgroundTransparency);
        Assert.True(File.Exists(PathToData));
        Assert.Contains("missing", recovery.Warning);
    }

    [Fact]
    public void SameJsonCanBeTransferredBetweenIsolatedDirectories()
    {
        var source = new JsonStore(_directory);
        var now = DateTimeOffset.UtcNow;
        var note = new Note(Guid.NewGuid(), "Sample", "Local content", NoteKind.Text,
            NoteColors.Palette[0], now, now, false, []);
        var preferences = Preferences.Default with { AnimationMode = AnimationMode.Smooth };
        source.Write(new(1, [note], preferences));
        var original = File.ReadAllBytes(PathToData);

        var destination = Path.Combine(_directory, "other-channel");
        Directory.CreateDirectory(destination);
        File.Copy(PathToData, Path.Combine(destination, "pinveil.json"));
        var repository = new NoteRepository(new JsonStore(destination));
        Assert.Equal(note.Id, Assert.Single(repository.Data.Notes).Id);
        Assert.Equal(preferences, repository.Data.Preferences);
        repository.Delete(note.Id);

        Assert.Empty(new JsonStore(destination).Load().Notes);
        Assert.Equal(original, File.ReadAllBytes(PathToData));
        Assert.Single(source.Load().Notes);
    }

    [Theory]
    [InlineData(true, AnimationMode.Balanced, true, 11)]
    [InlineData(false, AnimationMode.Instant, false, 50)]
    public void LegacyPreferencesMigrate(bool enabled, AnimationMode expected, bool darkerOverlay, int transparency)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(PathToData, $$"""
            {
              "schemaVersion": 1,
              "notes": [],
              "preferences": {
                "hotkey": { "modifiers": "Control, Shift", "key": 78 },
                "animations": {{(enabled ? "true" : "false")}},
                "startWithWindows": false,
                "darkerOverlay": {{(darkerOverlay ? "true" : "false")}}
              }
            }
            """);
        var store = new JsonStore(_directory);
        var data = store.Load();
        Assert.Null(store.Warning);
        Assert.Equal(expected, data.Preferences.AnimationMode);
        Assert.True(data.Preferences.SpecialAnimations);
        Assert.Equal(transparency, data.Preferences.BackgroundTransparency);
        store.Write(data);
        var updatedJson = File.ReadAllText(PathToData);
        Assert.Contains($"\"animationMode\": \"{expected}\"", updatedJson);
        Assert.Contains($"\"backgroundTransparency\": {transparency}", updatedJson);
        Assert.DoesNotContain("darkerOverlay", updatedJson);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
