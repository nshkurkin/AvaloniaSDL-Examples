// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

namespace AvaloniaSDL;

// An element that SDL can render.
public class SDLElement
{
    public bool bManaged = false;
    public SDLElement()
    {
        // Empty
    }

    public virtual void Draw(ISDLControl Parent)
    {
        // Empty
    }
}
