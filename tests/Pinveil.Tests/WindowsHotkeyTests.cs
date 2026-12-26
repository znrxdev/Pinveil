using Pinveil.Infrastructure;
using Pinveil.Models;

namespace Pinveil.Tests;

public sealed class WindowsHotkeyTests
{
    [Fact]
    public void RegistrationConflictKeepsCurrentShortcutAndReplacementReleasesIt()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var owner = new WindowsHotkey();
        using var other = new WindowsHotkey();
        var modifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift;
        var candidates = Enumerable.Range(0x71, 10).Select(key => new Hotkey(modifiers, (uint)key)).ToArray();
        var first = candidates.First(key => owner.TryRegister(key, out _));
        var second = candidates.First(key => key != first && other.TryRegister(key, out _));

        Assert.False(owner.TryRegister(second, out var error));
        Assert.Contains(second.ToString(), error);
        Assert.False(other.TryRegister(first, out _));

        other.Clear();
        Assert.True(owner.TryRegister(second, out _));
        Assert.True(other.TryRegister(first, out _));
        owner.Dispose();
        Assert.True(other.TryRegister(second, out _));
    }
}
