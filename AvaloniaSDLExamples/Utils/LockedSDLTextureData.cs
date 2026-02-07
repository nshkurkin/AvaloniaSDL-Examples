// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

using Avalonia;
using Avalonia.Platform;
using SDL;
using System;
using System.Diagnostics;
using static SDL.SDL3;

namespace AvaloniaSDL;

// Used to manage a locked SDL Texture or Surface.
public unsafe class LockedSDLTextureData : ILockedFramebuffer
{
    public byte* Data = null;
    public int Pitch = 0;
    public PixelSize TextureSize = new PixelSize();
    public Avalonia.Vector DeviceDpi = new Avalonia.Vector();
    public SDL_Texture* TextureRef = null;
    public SDL_Surface* SurfaceRef = null;

    public LockedSDLTextureData() { }
    public LockedSDLTextureData(SDL_Texture* Texture, PixelSize InSize, Avalonia.Vector InDpi)
    { 
        TextureRef = Texture;
        SDLBool Result = false;
        fixed (byte** DataRef = &Data)
        {
            fixed (int* PitchRef = &Pitch)
            {
                Result = SDL_LockTexture(Texture, null, (nint*)DataRef, PitchRef);
            }
        }

        Debug.Assert(Result == true);
        TextureSize = InSize;
        DeviceDpi = InDpi;
    }

    public LockedSDLTextureData(SDL_Surface* Surface, Avalonia.Vector InDpi)
    {
        SurfaceRef = Surface;
        Data = (byte*)Surface->pixels;
        Pitch = Surface->pitch;
        TextureSize = new PixelSize(Surface->w, Surface->h);
        DeviceDpi = InDpi;
    }

    // > ILockedFramebuffer
    public nint Address => (nint)Data;
    public PixelSize Size => TextureSize;
    public int RowBytes => Pitch;
    public Avalonia.Vector Dpi => DeviceDpi;
    // NOTE: This is speculative, but it seems like byte order matters
    //       (PNG spec is big-endian, and my PC is little-endian)
    public PixelFormat Format => BitConverter.IsLittleEndian ? PixelFormat.Bgra8888 : PixelFormat.Rgba8888;
    // < ILockedFramebuffer

    public void Dispose()
    {
        if (TextureRef != null)
        {
            SDL_UnlockTexture(TextureRef);
            TextureRef = null;
        }

        if (SurfaceRef != null)
        {
            SDL_DestroySurface(SurfaceRef);
            SurfaceRef = null;
        }
    }
}
