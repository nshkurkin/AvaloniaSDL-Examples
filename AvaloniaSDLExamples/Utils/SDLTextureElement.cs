// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

using AvaloniaSDL;
using SDL;
using static SDL.SDL3;

namespace AvaloniaSDL;

// An element wrapping around a texture.
public unsafe class SDLTextureElement : SDLElement
{
    public SDL_Texture* TextureHandle = null;
    public SDL_FRect SrcRect = new SDL_FRect();
    public SDL_FRect DstRect = new SDL_FRect();

    public SDLTextureElement()
    {
        // Empty
    }

    ~SDLTextureElement()
    {
        if (!bManaged || TextureHandle == null)
        {
            return;
        }

        SDL_DestroyTexture(TextureHandle);
        TextureHandle = null;
        bManaged = false;
    }

    public void Assume(SDL_Texture* Texture)
    {
        bManaged = true;
        TextureHandle = Texture;
    }

    public override void Draw(ISDLControl Parent)
    {
        if (TextureHandle == null)
        {
            return;
        }

        fixed (SDL_FRect* Src = &SrcRect)
        {
            fixed (SDL_FRect* Dst = &DstRect)
            {
                SDL_RenderTexture(Parent.GetRenderer(), TextureHandle, Src, Dst);
            }
        }
    }
}
