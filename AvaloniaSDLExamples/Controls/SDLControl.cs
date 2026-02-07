// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SDL;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using static SDL.SDL3;

namespace AvaloniaSDL;

// An SDL wrapper that latches onto the hosting window and renders to its framebuffer directly.
// Net benefit of this version is that we can put it anywhere in a normal widget hierarchy and it
// should render correctly.
public unsafe class SDLControl : Control, ISDLControl
{
    public event ISDLControl.OnInitHandler OnInit = delegate { };

    public IntPtr Handle { get; private set; }
    public SDL_Window* EmbeddedWindow { get; private set; }
    public SDL_Renderer* EmbeddedRenderer { get; private set; }
    public SDL_Texture* RenderTarget { get; private set; }
    private static Mutex RenderTargetMutex = new Mutex();
    
    SDL_Renderer* ISDLControl.GetRenderer() { return EmbeddedRenderer; }
    void IDisposable.Dispose() { DestroyResources(); }

    protected List<SDLElement> Elements = new List<SDLElement>();
    private static Mutex ElementsTargetMutex = new Mutex();
    private WriteableBitmap? OverlayWriteBitmap = null;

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
        this.SizeChanged += OnSizeChanged;
    }

    ~SDLControl()
    {
        DestroyResources();
    }

    private void DestroyResources()
    {
        if (EmbeddedWindow == null)
        {
            return;
        }

        RenderTargetMutex.WaitOne();

        if (RenderTarget != null)
        {
            SDL_DestroyTexture(RenderTarget);
            RenderTarget = null;
        }

        if (EmbeddedRenderer != null)
        {
            SDL_DestroyRenderer(EmbeddedRenderer);
            EmbeddedRenderer = null;
        }

        RenderTargetMutex.ReleaseMutex();

        SDL_DestroyWindow(EmbeddedWindow);
        EmbeddedWindow = null;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Save off the handle for our root window
        Handle = (e.Parent.GetVisualRoot() as Avalonia.Controls.Window)!.TryGetPlatformHandle()!.Handle;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DestroyResources();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Initialize SDL using our Handle we are provided. Use the appropriate `SDL_PROP_WINDOW_CREATE_*_POINTER` for your platform.
        SDL_PropertiesID prop = SDL_CreateProperties();
        SDL_SetPointerProperty(prop, SDL_PROP_WINDOW_CREATE_WIN32_HWND_POINTER, Handle);
        SDL_SetPointerProperty(prop, SDL_PROP_WINDOW_CREATE_HIGH_PIXEL_DENSITY_BOOLEAN, 1);
        EmbeddedWindow = SDL_CreateWindowWithProperties(prop);
        Debug.Assert(EmbeddedWindow != null);

        EmbeddedRenderer = SDL_CreateRenderer(EmbeddedWindow, (byte*)null);
        Debug.Assert(EmbeddedRenderer != null);

        OnInit.Invoke(this);

        QueueRenderFrame();
    }

    public void AddElement(SDLElement Element)
    {
        ElementsTargetMutex.WaitOne();
        Elements.Add(Element);
        ElementsTargetMutex.ReleaseMutex();
    }

    public void RemoveElement(SDLElement Element)
    {
        ElementsTargetMutex.WaitOne();
        Elements.Remove(Element);
        ElementsTargetMutex.ReleaseMutex();
    }

    public void QueueRenderFrame()
    {
        Dispatcher.UIThread.InvokeAsync(InvalidateVisual, DispatcherPriority.Normal);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        RenderFrame();
        if (OverlayWriteBitmap != null)
        {
            context.DrawImage(OverlayWriteBitmap, new Avalonia.Rect(Bounds.Size));
        }
    }

    private void RenderFrame()
    {
        if (Bounds.Width <= 1 || Bounds.Height <= 1)
        {
            return;
        }

        // Early out if things get destroyed or if we are not using the Renderer API
        RenderTargetMutex.WaitOne();
        if (EmbeddedRenderer == null)
        {
            RenderTargetMutex.ReleaseMutex();
            return;
        }

        if (RenderTarget == null || (RenderTarget->w != (int)Bounds.Width) || (RenderTarget->h != (int)Bounds.Height))
        {
            if (RenderTarget != null)
            {
                SDL_SetRenderTarget(EmbeddedRenderer, null);
                SDL_DestroyTexture(RenderTarget);
                RenderTarget = null;
            }
            RenderTarget = SDL_CreateTexture(EmbeddedRenderer, SDL_PixelFormat.SDL_PIXELFORMAT_RGBA8888,
                    SDL_TextureAccess.SDL_TEXTUREACCESS_TARGET, (int)Bounds.Width, (int)Bounds.Height);
        }

        SDL_SetRenderTarget(EmbeddedRenderer, RenderTarget);
        SDL_SetRenderDrawColor(EmbeddedRenderer, 20, 70, 20, 255);
        SDL_RenderClear(EmbeddedRenderer);

        SDL_SetRenderTarget(EmbeddedRenderer, null);
        SDL_RenderTexture(EmbeddedRenderer, RenderTarget, null, null);

        // Render all of our custom SDL Elements onto the screen.
        ElementsTargetMutex.WaitOne();
        List<SDLElement> ElementsCopy = new List<SDLElement>(Elements);
        ElementsTargetMutex.ReleaseMutex();
        foreach (SDLElement Element in ElementsCopy)
        {
            Element.Draw(this);
        }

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

        // Finish pushing the surface to screen.
        SDL_RenderPresent(EmbeddedRenderer);
        SDL_SetRenderTarget(EmbeddedRenderer, RenderTarget);

        RenderTargetMutex.ReleaseMutex();
    }

    private void OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (RenderTarget != null)
        {
            RenderTargetMutex.WaitOne();
            SDL_SetRenderTarget(EmbeddedRenderer, null);
            SDL_DestroyTexture(RenderTarget);
            RenderTarget = null;
            RenderTargetMutex.ReleaseMutex();
        }

        QueueRenderFrame();
    }

}

