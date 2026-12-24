using CapriKit.IO;

namespace CapriKit.Tests.IO;

internal class FileRotatorTests
{
    [Test]
    public async Task CreateFile()
    {
        var fileSystem = new VirtualFileSystem.Builder()
            .Mount("/Logs", new InMemoryFileSource())
            .Build();
        // Unique names, as files created within the same tick would otherwise overwrite each other
        var policy = RotationPolicy.FixedCount("log", "txt", 2) with { Generator = _ => $"log-{Guid.NewGuid()}.txt" };

        for (var i = 0; i < 3; i++)
        {
            var (_, stream) = FileRotator.CreateFile(fileSystem, "/Logs", policy);
            stream.Dispose();
        }

        await Assert.That(fileSystem.List("/Logs").Count).IsEqualTo(2);
    }
}
