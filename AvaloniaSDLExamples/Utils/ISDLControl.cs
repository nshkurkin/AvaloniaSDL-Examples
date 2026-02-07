// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

using SDL;
using System;

namespace AvaloniaSDL;

// A simple interface shared between SDL x Avalonia integrations.
public unsafe interface ISDLControl : IDisposable
{
    public delegate void OnInitHandler(ISDLControl ESC);
    public event OnInitHandler OnInit;

    public SDL_Renderer* GetRenderer();
    public void QueueRenderFrame();
}