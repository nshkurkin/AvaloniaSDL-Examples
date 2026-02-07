// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

using Avalonia.Platform;
using System;

namespace AvaloniaSDL;

public static class LockedFramebufferExtensions
{
    // Copies the bytes from Src into Dst.
    static public void CopyFromSourceToDestination(ILockedFramebuffer Src, ILockedFramebuffer Dst)
    {
        // NOTE: Avalonia does have a robust translation implementation but is marked private/internal.
        //       This is a minimal effort version focused on RGBA / BGRA.
        unsafe
        {
            if (Src.Format == Dst.Format)
            {
                for (int Row = 0; Row < Math.Min(Src.Size.Height, Dst.Size.Height); Row += 1)
                {
                    System.Runtime.CompilerServices.Unsafe.CopyBlock(
                        (void*)(Dst.Address + Dst.RowBytes * Row),
                        (void*)(Src.Address + Src.RowBytes * Row),
                        (uint)Math.Min(Src.RowBytes, Dst.RowBytes));
                }
            }
            else if (Src.Format.BitsPerPixel == Dst.Format.BitsPerPixel && Src.Format.BitsPerPixel == 32)
            {
                for (int Row = 0; Row < Math.Min(Src.Size.Height, Dst.Size.Height); Row += 1)
                {
                    uint RowBytes = (uint)Math.Min(Src.RowBytes, Dst.RowBytes);
                    nint DstRowStart = Dst.Address + Dst.RowBytes * Row;
                    nint SrcRowStart = Src.Address + Src.RowBytes * Row;

                    System.Runtime.CompilerServices.Unsafe.CopyBlock((void*)DstRowStart, (void*)SrcRowStart, (uint)RowBytes);

                    // Flip R and B bytes (going between RGBA and BGRA)
                    int BytesPerPixel = Src.Format.BitsPerPixel / 8;
                    for (int Offs = 0; Offs < RowBytes; Offs += BytesPerPixel)
                    {
                        byte R = *(byte*)(DstRowStart + Offs + 0);
                        byte B = *(byte*)(DstRowStart + Offs + 2);

                        *(byte*)(DstRowStart + Offs + 0) = B;
                        *(byte*)(DstRowStart + Offs + 2) = R;
                    }
                }
            }
        }
    }

    // Copies the bytes from this source into Dst.
    static public void CopyTo(this ILockedFramebuffer Src, ILockedFramebuffer Dst)
    {
        CopyFromSourceToDestination(Src, Dst);
    }

    static public void FillWithColor(this ILockedFramebuffer Src, Avalonia.Media.Color Color)
    {
        unsafe
        {
            for (int Row = 0; Row < Src.Size.Height; Row += 1)
            {
                nint SrcRowStart = Src.Address + Src.RowBytes * Row;
                int BytesPerPixel = Src.Format.BitsPerPixel / 8;
                for (int Offs = 0; Offs < Src.RowBytes; Offs += BytesPerPixel)
                {
                    *(byte*)(SrcRowStart + Offs + 0) = Color.R;
                    *(byte*)(SrcRowStart + Offs + 1) = Color.G;
                    *(byte*)(SrcRowStart + Offs + 2) = Color.B;
                    *(byte*)(SrcRowStart + Offs + 3) = Color.A;
                }
            }
        }
    }

    static public void SetColor(this ILockedFramebuffer Src, Avalonia.PixelPoint Loc, Avalonia.Media.Color Color)
    {
        nint SrcRowStart = Src.Address + Src.RowBytes * Loc.Y + Loc.X * (Src.Format.BitsPerPixel / 8);
        unsafe
        {
            *(byte*)(SrcRowStart + 0) = Color.R;
            *(byte*)(SrcRowStart + 1) = Color.G;
            *(byte*)(SrcRowStart + 2) = Color.B;
            *(byte*)(SrcRowStart + 3) = Color.A;
        }
    }
}
