// Copyright (c) 2026 Nikolai Shkurkin
// SPDX-License-Identifier: MIT

using Avalonia.Controls;
using AvaloniaSDL;
using SDL;
using System;
using System.Diagnostics;
using static SDL.SDL3;

namespace AvaloniaSDLExamples
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void NormalControl_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            RemoveExistingSDLControl();

            SDLControl NewControl = new SDLControl();
            PositionSDLControl(NewControl);
            ContentArea.Children.Add(NewControl);

            SDLTextureElement Texture = GenerateTestTexture(NewControl);
            NewControl.AddElement(Texture);
        }

        private void NativeHost_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            RemoveExistingSDLControl();

            NativeHostSDLControl NewControl = new NativeHostSDLControl();
            PositionSDLControl(NewControl);
            ContentArea.Children.Add(NewControl);

            SDLTextureElement Texture = GenerateTestTexture(NewControl);
            NewControl.AddElement(Texture);
        }

        private void PositionSDLControl(Control NewControl)
        {
            NewControl.Width = 250;
            NewControl.Height = 250;
            Canvas.SetLeft(NewControl, (ContentArea.Bounds.Width / 2) - (NewControl.Width / 2));
            Canvas.SetTop(NewControl, (ContentArea.Bounds.Height / 2) - (NewControl.Height / 2));
            NewControl.ZIndex = 2;
        }

        // Creates and returns a sample 32x32 picture filled with a dark gray and corners set to various colors.
        private SDLTextureElement GenerateTestTexture(ISDLControl Control)
        {
            SDLTextureElement Texture = new SDLTextureElement();
            Texture.SrcRect = new SDL_FRect { x = 0, y = 0, w = 32, h = 32 };
            Texture.DstRect = new SDL_FRect { x = 20, y = 20, w = 210, h = 210 };

            Control.OnInit += (c) =>
            {
                unsafe
                {
                    Texture.Assume(SDL_CreateTexture(Control.GetRenderer(), SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888,
                            SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING, 32, 32));
                    Debug.Assert(Texture.TextureHandle != null);

                    SDL_SetTextureScaleMode(Texture.TextureHandle, SDL_ScaleMode.SDL_SCALEMODE_PIXELART);
                    using (var TexData = new LockedSDLTextureData(Texture.TextureHandle,
                                new Avalonia.PixelSize(32, 32), new Avalonia.Vector(96, 96)))
                    {
                        TexData.FillWithColor(new Avalonia.Media.Color(255, 40, 40, 40));
                        TexData.SetColor(new Avalonia.PixelPoint(0, 0), new Avalonia.Media.Color(255, 255, 0, 255));
                        TexData.SetColor(new Avalonia.PixelPoint(31, 0), new Avalonia.Media.Color(255, 0, 255, 0));
                        TexData.SetColor(new Avalonia.PixelPoint(0, 31), new Avalonia.Media.Color(255, 255, 255, 0));
                        TexData.SetColor(new Avalonia.PixelPoint(31, 31), new Avalonia.Media.Color(255, 255, 255, 255));
                    }

                    c.QueueRenderFrame();
                }
            };

            return Texture;
        }

        private void RemoveExistingSDLControl()
        {
            Control? Existing = null;
            foreach (var Child in ContentArea.Children)
            {
                if (Child is IDisposable disposable && Child is ISDLControl)
                {
                    disposable.Dispose();
                    Existing = Child;
                }
            }

            if (Existing != null)
            {
                ContentArea.Children.Remove(Existing);
            }
        }
    }
}