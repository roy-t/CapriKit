using CapriKit.IO;

namespace CapriKit.Tests.IO;

internal class IOUtilitiesTests
{
    [Test]
    public async Task GetPathComparisonType()
    {
        await Assert.That(IOUtilities.GetPathComparisonType(PathKind.Virtual)).IsEqualTo(StringComparison.OrdinalIgnoreCase);
    }

    [Test]
    public async Task IsAbsolutePath()
    {
        await Assert.That(IOUtilities.IsAbsolutePath("C:/Windows", PathKind.Physical)).IsTrue();
        await Assert.That(IOUtilities.IsAbsolutePath("Windows", PathKind.Physical)).IsFalse();
        await Assert.That(IOUtilities.IsAbsolutePath("/Lib", PathKind.Virtual)).IsTrue();
        await Assert.That(IOUtilities.IsAbsolutePath("Lib", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task PathEquals()
    {
        await Assert.That(IOUtilities.PathEquals("/Lib/a.hlsl", "/lib/A.hlsl", PathKind.Virtual)).IsTrue();
        await Assert.That(IOUtilities.PathEquals("/Lib/a.hlsl", "/Lib/b.hlsl", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task GetPathHashCode()
    {
        var a = IOUtilities.GetPathHashCode("/Lib/a.hlsl", PathKind.Virtual);
        var b = IOUtilities.GetPathHashCode("/lib/A.hlsl", PathKind.Virtual);
        await Assert.That(a).IsEqualTo(b);
    }

    [Test]
    public async Task StartsWith()
    {
        await Assert.That(IOUtilities.StartsWith("/Lib/Shaders/a.hlsl", @"\Lib\Shaders", PathKind.Virtual)).IsTrue();
        await Assert.That(IOUtilities.StartsWith("/Lib/Shaders/a.hlsl", "/Other", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task StartsWithNormalized()
    {
        await Assert.That(IOUtilities.StartsWithNormalized("/Lib/Shaders/a.hlsl", "/lib/", PathKind.Virtual)).IsTrue();
        await Assert.That(IOUtilities.StartsWithNormalized("/Lib2/a.hlsl", "/Lib/", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task Contains()
    {
        await Assert.That(IOUtilities.Contains("/Lib/Shaders/a.hlsl", @"Lib\Shaders", PathKind.Virtual)).IsTrue();
        await Assert.That(IOUtilities.Contains("/Lib/Shaders/a.hlsl", "Textures", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task EndsWith()
    {
        await Assert.That(IOUtilities.EndsWith("/Lib/Shaders/a.hlsl", @"Shaders\a.hlsl", PathKind.Virtual)).IsTrue();
        await Assert.That(IOUtilities.EndsWith("/Lib/Shaders/a.hlsl", "b.hlsl", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task GetParentDirectory()
    {
        await Assert.That(IOUtilities.GetParentDirectory("C:/Windows/System32/").ToString()).IsEqualTo("C:/Windows");
        await Assert.That(IOUtilities.GetParentDirectory("/Lib/").ToString()).IsEqualTo("/");
        await Assert.That(IOUtilities.GetParentDirectory("/").IsEmpty).IsTrue();
    }

    [Test]
    public async Task Join()
    {
        var joined = IOUtilities.Join("/Lib/", "Shaders/a.hlsl", PathKind.Virtual);
        await Assert.That(joined.ToString()).IsEqualTo("/Lib/Shaders/a.hlsl");
    }

    [Test]
    public async Task Join_AbsolutePath()
    {
        await Assert.That(() => { _ = IOUtilities.Join("/Lib/", "/Shaders/a.hlsl", PathKind.Virtual); }).Throws<Exception>();
    }

    [Test]
    public async Task ToAbsolute()
    {
        var absolute = IOUtilities.ToAbsolute("../Common.hlsli", "/Lib/Shaders/", PathKind.Virtual);
        await Assert.That(absolute.ToString()).IsEqualTo("/Lib/Common.hlsli");
    }

    [Test]
    public async Task GetPathRelativeTo()
    {
        var relative = IOUtilities.GetPathRelativeTo("/Lib/Shaders/a.hlsl", "/Lib", PathKind.Virtual);
        await Assert.That(relative.ToString()).IsEqualTo("Shaders/a.hlsl");
    }

    [Test]
    public async Task GetPathRelativeTo_PartialDirectoryName()
    {
        await Assert.That(() => { _ = IOUtilities.GetPathRelativeTo("/Lib2/a.hlsl", "/Lib", PathKind.Virtual); }).Throws<Exception>();
    }

    [Test]
    public async Task NormalizePathSeparators()
    {
        var normalized = IOUtilities.NormalizePathSeparators(@"C:\Windows\System32");
        await Assert.That(normalized.ToString()).IsEqualTo("C:/Windows/System32");
    }

    [Test]
    public async Task NormalizeDotSegments()
    {
        var normalized = IOUtilities.NormalizeDotSegments(@"C:\Windows\System32\..\Fonts", PathKind.Physical);
        await Assert.That(normalized.ToString()).IsEqualTo(@"C:\Windows\Fonts");
    }

    [Test]
    public async Task NormalizeDotSegments_Virtual()
    {
        var normalized = IOUtilities.NormalizeDotSegments(@"\Lib\.\Shaders\..\\a.hlsl", PathKind.Virtual);
        await Assert.That(normalized.ToString()).IsEqualTo("/Lib/a.hlsl");
    }

    [Test]
    public async Task NormalizeDotSegments_VirtualAboveRoot()
    {
        await Assert.That(() => { _ = IOUtilities.NormalizeDotSegments("/Lib/../..", PathKind.Virtual); }).Throws<Exception>();
    }

    [Test]
    public async Task Normalize()
    {
        var normalized = IOUtilities.Normalize(@"C:\Windows\System32\..\Fonts", PathKind.Physical);
        await Assert.That(normalized.ToString()).IsEqualTo("C:/Windows/Fonts");
    }

    [Test]
    public async Task Normalize_Virtual()
    {
        await Assert.That(IOUtilities.Normalize(@"\Lib\Shaders\..\", PathKind.Virtual).ToString()).IsEqualTo("/Lib/");
        await Assert.That(IOUtilities.Normalize(@"..\Shaders", PathKind.Virtual).ToString()).IsEqualTo("../Shaders");
    }

    [Test]
    public async Task AddTrailingDirectorySeparator()
    {
        var path = IOUtilities.AddTrailingDirectorySeparator("C:/Windows");
        await Assert.That(path.ToString()).IsEqualTo("C:/Windows/");
    }

    [Test]
    public async Task RemoveTrailingDirectorySeparator()
    {
        var path = IOUtilities.RemoveTrailingDirectorySeparator("C:/Windows/");
        await Assert.That(path.ToString()).IsEqualTo("C:/Windows");
    }

    [Test]
    public async Task IsValidFileName()
    {
        await Assert.That(IOUtilities.IsValidFileName("config.cfg", PathKind.Physical)).IsTrue();
        await Assert.That(IOUtilities.IsValidFileName("config.cfg", PathKind.Virtual)).IsTrue();
    }

    [Test]
    public async Task IsValidFileName_InvalidCharacter()
    {
        await Assert.That(IOUtilities.IsValidFileName("config?.cfg", PathKind.Physical)).IsFalse();
        await Assert.That(IOUtilities.IsValidFileName("config:.cfg", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task IsValidFilePath()
    {
        await Assert.That(IOUtilities.IsValidFilePath("C:/Windows/config.cfg", PathKind.Physical)).IsTrue();
        await Assert.That(IOUtilities.IsValidFilePath("/Lib/config.cfg", PathKind.Virtual)).IsTrue();
    }

    [Test]
    public async Task IsValidFilePath_InvalidCharacter()
    {
        await Assert.That(IOUtilities.IsValidFilePath("C:/Windows/config?.cfg", PathKind.Physical)).IsFalse();
        await Assert.That(IOUtilities.IsValidFilePath("C:/Lib/config.cfg", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task IsValidPath()
    {
        await Assert.That(IOUtilities.IsValidPath("C:/Windows", PathKind.Physical)).IsTrue();
        await Assert.That(IOUtilities.IsValidPath("/Lib/Shaders", PathKind.Virtual)).IsTrue();
    }

    [Test]
    public async Task IsValidPath_InvalidCharacter()
    {
        await Assert.That(IOUtilities.IsValidPath("C:/Win|dows", PathKind.Physical)).IsFalse();
        await Assert.That(IOUtilities.IsValidPath("/Lib/Sha*ders", PathKind.Virtual)).IsFalse();
    }

    [Test]
    public async Task EscapeFileName()
    {
        var escaped = IOUtilities.EscapeFileName("shader.hlsl/VertexMain");
        await Assert.That(escaped.ToString()).IsEqualTo("shader.hlsl%2FVertexMain");
    }

    [Test]
    public async Task SearchForDirectoryWithMarker()
    {
        var id = Path.GetRandomFileName();
        var rootPath = Path.Combine(Path.GetTempPath(), $"{nameof(IOUtilitiesTests)}.{id}");
        var root = new DirectoryPath(rootPath);
        var nested = new DirectoryPath(Path.Combine(rootPath, "a", "b"));
        try
        {
            Directory.CreateDirectory(nested);
            File.WriteAllText(root.Append(new FilePath("marker.txt")), string.Empty);

            var found = IOUtilities.SearchForDirectoryWithMarker(nested, "marker.txt");

            await Assert.That(found).IsEqualTo(root);
        }
        finally
        {
            new DirectoryInfo(root).Delete(true);
        }
    }
}
