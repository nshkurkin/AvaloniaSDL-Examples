# Avalonia x SDL

[Avalonia](https://avaloniaui.net/) provides a powerful and robust crossplatform C# application development environment. [SDL](https://wiki.libsdl.org/SDL3/FrontPage) provides crossplatform low-level access to audio, input, and GPU for high-performance applications. Combining the two we can leverage the powers of each to make interactive crossplatform applications suitable for game engines and asset editors.

## SDL C# Bindings

This repository uses [`ppy.SDL3-CS`](https://github.com/ppy/SDL3-CS) to provide bindings to SDL3. Search for that Nuget package and add it as a dependency. You can definitely use other packages that expose bindings, but I preferred this one so all of the functions would definitively tell me the type of each pointer for a function call rather than just being a `nint` in the function signature.

This version directly exposes all types and pointers used in SDL. This does mean that you need to enable "Unsafe Code" mode in your project and use the `unsafe` keyword. Go to the Properties of your project, search "unsafe", and click the checkbox "Allow code that uses the 'unsafe' keyword to compile". 

At the top of your code code files you may want to add the following so you can just call SDL functions directly and not worry about namespaces:

```C#
using SDL;
using static SDL.SDL3;
```

## Embedding SDL using NativeControlHost

One way to embed SDL into an Avalonia application is to subclass `NativeControlHost`. In Avalonia these are used to handle native widgets provided by the OS. We use this to essentially create a "child window" of the Avalonia-controlled window for use in the scene. 

<img width="1193" height="713" alt="image" src="https://github.com/user-attachments/assets/e4598dea-cc93-4b52-a128-c4c35d940f91" />

Follow along in [NativeHostSDLControl.cs](AvaloniaSDLExamples/Controls/NativeHostSDLControl.cs). To start, we initialize SDL with `SDL_InitFlags.SDL_INIT_VIDEO`. When the control is attached to the scene visually, `CreateNativeControlCore()` will get called and we save the generated handle. Then finally once the control has loaded we will use that saved handle and create our window and renderer. Now we can render to our surface.

```C#
public unsafe class NativeHostSDLControl : NativeControlHost
{
    public SDL_Window* EmbeddedWindow { get; private set; }
    public SDL_Renderer* EmbeddedRenderer { get; private set; }

    public NativeHostSDLControl()
    {
        // Do some early SDL initialization and then wait for the control to be loaded
        SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO);
        this.Loaded += OnLoaded;
    }

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        // This creates the child window handle
        var handle = base.CreateNativeControlCore(parent);
        Handle = handle.Handle;
        return handle;
    }

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Initialize SDL using our Handle we are provided. Use the appropriate `SDL_PROP_WINDOW_CREATE_*_POINTER` for your platform.
        SDL_PropertiesID prop = SDL_CreateProperties();
        SDL_SetPointerProperty(prop, SDL_PROP_WINDOW_CREATE_WIN32_HWND_POINTER, Handle);
        EmbeddedWindow = SDL_CreateWindowWithProperties(prop);
        Debug.Assert(EmbeddedWindow != null);

        // Use the simplified Renderer API
        EmbeddedRenderer = SDL_CreateRenderer(EmbeddedWindow, (byte*)null);
        Debug.Assert(EmbeddedRenderer != null);
    
        // Ready to start rendering!
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        // Do our rendering here
    }
}
```

Rendering now follows normal SDL API calls. Use the `Bounds` of the control to create your render target texture. Look at the implementation for details. 

**Known Issues:**
* This suffers from the "airspace" problem - SDL will likely always render of top of your Avalonia widgets. One potentially workaround is to have a popup permanently opened on top of your SDL control.

## Embedding SDL as a "normal" Control

It is possible to have SDL share the existing Avalonia window instead of being a child window to it. A benefit of this approach is you avoid the "airspace" problem of NativeControlHost and SDL behaves like a normal Avalonia control.

<img width="1192" height="705" alt="image" src="https://github.com/user-attachments/assets/addc2bb3-3a3f-4477-a068-5ae35b0e908f" />

Follow along in [SDLControl.cs](AvaloniaSDLExamples/Controls/SDLControl.cs). Subclass `Control`. Initialize SDL with `SDL_InitFlags.SDL_INIT_VIDEO` and set `SDL_HINT_MOUSE_AUTO_CAPTURE` to `0`. When the control is attached to the scene visually, `OnAttachedToVisualTree()` will get called and we save the root visuals platform handle. Then finally once the control has loaded we will use that saved handle and create our window and renderer. Now we can render to our surface.

```C#
public unsafe class SDLControl : NativeControlHost
{
    public SDL_Window* EmbeddedWindow { get; private set; }
    public SDL_Renderer* EmbeddedRenderer { get; private set; }

    public SDLControl()
    {
        // Do some early SDL initialization and then wait for the control to be loaded
        SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO);
        // NOTE: Because this control takes over the existing window it causes mouse events to 
        //       behave strangely (Avalonia stops sending mouse events to its widgets). This is
        //       turned on by default and is normally desirable for things like dragging beyond
        //       the extent of the window. SEE: https://wiki.libsdl.org/SDL3/SDL_HINT_MOUSE_AUTO_CAPTURE
        SDL_SetHint(SDL_HINT_MOUSE_AUTO_CAPTURE, "0");
        this.Loaded += OnLoaded;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Save off the handle for our root window
        Handle = (e.Parent.GetVisualRoot() as Avalonia.Controls.Window)!.TryGetPlatformHandle()!.Handle;
    }

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Initialize SDL using our Handle we are provided. Use the appropriate `SDL_PROP_WINDOW_CREATE_*_POINTER` for your platform.
        SDL_PropertiesID prop = SDL_CreateProperties();
        SDL_SetPointerProperty(prop, SDL_PROP_WINDOW_CREATE_WIN32_HWND_POINTER, Handle);
        EmbeddedWindow = SDL_CreateWindowWithProperties(prop);
        Debug.Assert(EmbeddedWindow != null);

        // Use the simplified Renderer API
        EmbeddedRenderer = SDL_CreateRenderer(EmbeddedWindow, (byte*)null);
        Debug.Assert(EmbeddedRenderer != null);
    
        // Ready to start rendering!
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        // Do our rendering here
    }
}
```

Render in SDL as you normally would (see file for details), but a difference now is that in order to render within Avalonia we need to capture our render surface, copy it to a bitmap, and then draw that directly using Avalonia APIs. Helper functions have been provided in this repo for clarity.

```C#
public unsafe class SDLControl : Control
{
    private WriteableBitmap? OverlayWriteBitmap = null;

    // ...

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        // Render into our SDL surface and then save into OverlayWriteBitmap
        RenderFrame();

        // Draw the bitmap into Avalonia's canvas
        if (OverlayWriteBitmap != null)
        {
            context.DrawImage(OverlayWriteBitmap, new Avalonia.Rect(Bounds.Size));
        }
    }

    private void RenderFrame()
    {
        // Render contents into framebuffer goes here... (read in original file)

        // Create a bitmap equal in size to our SDL surface.
        if (OverlayWriteBitmap == null ||
                ((int)Bounds.Width != (int)OverlayWriteBitmap.Size.Width) ||
                ((int)Bounds.Height != (int)OverlayWriteBitmap.Size.Height))
        {
            OverlayWriteBitmap = new WriteableBitmap(new PixelSize((int)Bounds.Width, (int)Bounds.Height),
                   new Avalonia.Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Opaque);
        }

        // Copy the contents of the framebuffer to a bitmap so we can give it to Avalonia for rendering
        using (LockedSDLTextureData LockedTexture = new LockedSDLTextureData(SDL_RenderReadPixels(EmbeddedRenderer, null), OverlayWriteBitmap.Dpi))
        {
            using (var LockedBitmap = OverlayWriteBitmap.Lock())
            {
                LockedTexture.CopyTo(LockedBitmap);
            }
        }
    }
}
```

**Known Issues**:
* You cannot have more than one `SDLControl` in a window (as written) since it binds to the window.
* Inputs may act strangely since Avalonia is generally in control of widgets. Note `SDL_SetHint(SDL_HINT_MOUSE_AUTO_CAPTURE, "0")` which disables some SDL input handling that messes with Avalonia input handling.
