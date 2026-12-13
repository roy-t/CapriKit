# CapriKit.DirectX11

This library is a light abstraction over DirectX 11. I chose DirectX 11 since it is a lot easier to work with than Vulkan and DirectX 12, while still providing me with enough power to make technology demos (and to hopefully actually finish a game for once).

The intent of this library is not to hide that it is DirectX 11, but I do not want users of this library to call DirectX11 functions themselves of work with Vortice specific structs. This way it is at least somewhat possible to switch the underlying framework (like Silk.NET) if needed or to analyze the code paths I need to mimic when moving to another technology entirely.

Interfaces exposed by this library (like `IPixelShader`) hide the underlying native (DirectX specific) pointer by making it an internal field on a public interface. This means that nothing outside of this library can create a valid implementation of this interface. So we need a base type that others can extend from and factories that let something like a content pipeline instantiate these interfaces.

## The DirectX11 Debug Layer

In a debug build the `Device` enables the DirectX debug layer. Debug messages are automatically drained after each `Present` from the swap chain or can be manually drained using `Device.LogMessages()`. Messages with a severity of `Warning` or higher throw an exception. If another debugger is attached to the process (like RenderDoc) debug messages will not appear.

## HDR Output

Render everything in linear color where 1.0 is SDR white, into an intermediate float target, and let `DisplayPass` copy that to the back buffer as the last step of a frame. It is the only code that depends on the display: in SDR use a scale of 1, in HDR (`SwapChain.IsHdr`) use the SDR white level in nits divided by 80, because the HDR back buffer holds scRGB where 1.0 is 80 nits. Tone mapping may map to `MaxLuminance / SdrWhiteLevel` instead of 1.0 to use the extra range of an HDR display.

Call `SwapChain.RefreshOutput()` and `SwapChain.SetHdr(...)` between frames, while the back buffer is not bound. `RefreshOutput` notices when the window moves to another monitor or HDR is turned on or off in Windows; HDR output is only possible while `SwapChain.Output.SupportsHdr` is true.

## Multi-Threading

The `Device` class and the underlying `ID3D11Device` are free threaded and can be used from any thread. However, the `DeviceContext` classes are NOT thread safe. Instead each thread should own their own `DeferredDeviceContext` which allows you to do most interactions with the GPU. The `ImmediateDeviceContext` should only be used in the main render loop to resolve a deferred calls and to display the final image. Note that use of `async` can be tricky since there is no synchronization context so any async call can return on any thread pool thread. Use async/await only for preparing data. Using a `DeviceContext`, `ImmediateDeviceContext` `DeferredDeviceContext` in an async method should be considered a game breaking bug.
