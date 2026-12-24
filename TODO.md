# TODO: virtual file system follow-ups

1. **Blender dependencies are incomplete.** Only the `.blend` file itself is recorded. Linked libraries and external textures that Blender loads by itself do not trigger a rebuild.
2. **XML documentation** for the new public members of `CapriKit.IO`: `VirtualFileSystem`, `IFileSource`, the file sources, `ScopedTo` and `FileRotator`.
