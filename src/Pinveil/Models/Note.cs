namespace Pinveil.Models;

public enum NoteKind { Text, Tasks }

public sealed record NoteTask(Guid Id, string Text, bool IsCompleted);

public sealed record Note(
    Guid Id,
    string Title,
    string Content,
    NoteKind Kind,
    string Color,
    DateTimeOffset CreatedAt,
    DateTimeOffset ModifiedAt,
    bool IsHidden,
    NoteTask[] Tasks);

public static class NoteColors
{
    public static readonly string[] Palette =
        ["#F9E5A6", "#D9EDD6", "#D8E5FC", "#F7D9E4", "#E6DDF6", "#F5D6B8"];
}
