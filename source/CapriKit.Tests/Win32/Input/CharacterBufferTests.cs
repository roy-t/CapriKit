using CapriKit.Win32.Input;

namespace CapriKit.Tests.Win32.Input;

internal class CharacterBufferTests
{
    [Test]
    public async Task Insert()
    {
        var buffer = new CharacterBuffer(16);

        buffer.Insert('a');
        buffer.Insert('b');
        buffer.Insert('c');

        await Assert.That(buffer.AsSpan.ToString()).IsEqualTo("abc");
    }

    [Test]
    public async Task Insert_IgnoresCharactersBeyondMaxLength()
    {
        var buffer = new CharacterBuffer(4);

        foreach (var c in "abcdef")
        {
            buffer.Insert(c);
        }

        await Assert.That(buffer.AsSpan.ToString()).IsEqualTo("abcd");
    }

    [Test]
    public async Task Clear()
    {
        var buffer = new CharacterBuffer(4);
        foreach (var c in "abcd")
        {
            buffer.Insert(c);
        }

        buffer.Clear();
        buffer.Insert('x');

        await Assert.That(buffer.AsSpan.ToString()).IsEqualTo("x");
    }
}
