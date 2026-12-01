using System.Windows.Input;
using Xunit;

namespace GammaDeck.Tests;

public sealed class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+1", 0x2u | 0x1u, Key.D1)]
    [InlineData("Shift+F9", 0x4u, Key.F9)]
    [InlineData("Win+NumPad5", 0x8u, Key.NumPad5)]
    [InlineData("  ctrl + alt + 0 ", 0x2u | 0x1u, Key.D0)]
    public void TryParse_ValidHotkeys_Succeeds(string text, uint expectedMods, Key expectedKey)
    {
        bool ok = Hotkey.TryParse(text, out uint mods, out uint vk);

        Assert.True(ok);
        Assert.Equal(expectedMods, mods);
        Assert.Equal((uint)KeyInterop.VirtualKeyFromKey(expectedKey), vk);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Hyper+A")]
    [InlineData("Ctrl+NotAKey")]
    public void TryParse_InvalidHotkeys_ReturnsFalse(string? text)
    {
        bool ok = Hotkey.TryParse(text, out _, out _);
        Assert.False(ok);
    }

    [Fact]
    public void Format_FormatsModifiersAndDigitsCleanly()
    {
        string formatted = Hotkey.Format(ModifierKeys.Control | ModifierKeys.Alt, Key.D2);
        Assert.Equal("Ctrl+Alt+2", formatted);

        string fn = Hotkey.Format(ModifierKeys.Shift | ModifierKeys.Windows, Key.F12);
        Assert.Equal("Shift+Win+F12", fn);
    }
}
