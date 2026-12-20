using CapriKit.IO;
using SharpGen.Runtime;
using System.Text;
using Vortice.Direct3D;

namespace CapriKit.DirectX11.Resources.Shaders;

internal sealed class ShaderIncludeResolver : CallbackBase, Include
{
    private sealed class ShaderStream(VirtualFilePath source, byte[] buffer) : MemoryStream(buffer, false)
    {
        public VirtualFilePath Source { get; } = source;
    }

    private readonly IReadOnlyVirtualFileSystem FileSystem;
    private readonly VirtualDirectoryPath BasePath;

    public ShaderIncludeResolver(IReadOnlyVirtualFileSystem fileSystem, VirtualDirectoryPath basePath)
    {
        FileSystem = fileSystem;
        BasePath = fileSystem.GetAbsolutePath(basePath);
    }

    public Stream Open(IncludeType type, string fileName, Stream? parentStream)
    {
        // Relative includes are relative to the file that includes them, absolute includes
        // are resolved from the root of the file system so they can point into other libraries.
        var directory = parentStream is ShaderStream includer ? includer.Source.Directory : BasePath;
        var file = new VirtualFilePath(fileName);
        var path = file.IsAbsolute ? file : directory.Append(file);

        // The stream might be UTF-8 or UTF-16 even if the contents
        // are only ASCII characters. Read the full file and convert
        // it before passing it to DirectX.
        using var fileStream = FileSystem.OpenRead(path);
        using var reader = new StreamReader(fileStream);
        var text = reader.ReadToEnd();
        var bytes = Encoding.ASCII.GetBytes(text);

        return new ShaderStream(path, bytes);
    }

    public void Close(Stream stream)
    {
        stream.Close();
    }
}
