namespace CapriKit.IO;

/// <summary>
/// Track which files were opened for reading or writing, as well as files that
/// were created and deleted, or whose physical path was requested.
/// </summary>
public sealed class VirtualFileSystemSpy(IVirtualFileSystem actual) : ReadOnlyVirtualFileSystemSpy(actual), IVirtualFileSystem
{
    private readonly IVirtualFileSystem Actual = actual;

    public Stream CreateReadWrite(VirtualFilePath file)
    {
        Record(file);
        return Actual.CreateReadWrite(file);
    }

    public Stream AppendWrite(VirtualFilePath file)
    {
        Record(file);
        return Actual.AppendWrite(file);
    }

    public void Delete(VirtualFilePath file)
    {
        Record(file);
        Actual.Delete(file);
    }
}
