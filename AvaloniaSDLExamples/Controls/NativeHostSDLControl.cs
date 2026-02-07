// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using SDL;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using static SDL.SDL3;

namespace AvaloniaSDL;

// This is the more "normal" way of embedding something like SDL into Avalonia.
// The main drawback is that, depending on the platform (like Windows), creatuing
// a child window handle in CreateNativeControlCore() effectively creates a child
// window that is always on top of this Avalonia window. It can consume inputs and
// render, but Avalonia widgets can never render on top without placing a popup or
// other window on top.
public unsafe class NativeHostSDLControl : NativeControlHost, ISDLControl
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
    
    public NativeHostSDLControl()
    {
        // Do some early SDL initialization and then wait for the control to be loaded
        SDL_Init(SDL_InitFlags.SDL_INIT_VIDEO);
        this.Loaded += OnLoaded;
        this.SizeChanged += OnSizeChanged;
    }

    ~NativeHostSDLControl()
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

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        // This creates the child window handle
        var handle = base.CreateNativeControlCore(parent);
        Handle = handle.Handle;
        return handle;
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

        // Use the simplified Renderer API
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
        Dispatcher.UIThread.InvokeAsync(InvalidateVisual, DispatcherPriority.Background);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        RenderFrame();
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
        SDL_SetRenderDrawColor(EmbeddedRenderer, 70, 20, 20, 255);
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

