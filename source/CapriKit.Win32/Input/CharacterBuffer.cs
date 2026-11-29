namespace CapriKit.Win32.Input;

/// <summary>
/// Buffer for input characters, holds a maximum number of characters
/// any character inserted after that is ignored until <see cref="Clear"/>
/// is called to clear the buffer.
/// </summary>
internal sealed class CharacterBuffer(int MaxLength)
{
    private readonly char[] Buffer = new char[MaxLength];
    private int length = 0;

    public ReadOnlySpan<char> AsSpan => Buffer.AsSpan(0, length);

    public void Clear() => length = 0;
    public void Insert(char c)
    {
        if (length < Buffer.Length)
        {
            Buffer[length] = c;
            length++;
        }
    }
}
