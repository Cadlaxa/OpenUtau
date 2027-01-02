using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenUtau.App.ViewModels;

namespace OpenUtau.App.Views {
    public partial class TrackColorDialog : Window {
        private EyedropperPreviewWindow? eyedropperWindow;

        public TrackColorDialog() {
            InitializeComponent();
            Closed += (_, _) => CancelEyedropper();
        }

        void OnFinish(object? sender, RoutedEventArgs e) {
            CancelEyedropper();
            if (DataContext is TrackColorViewModel vm) {
                vm.Finish();
            }
            Close();
        }

        void OnCancel(object? sender, RoutedEventArgs e) {
            CancelEyedropper();
            Close();
        }

        private void OnKeyDown(object? sender, KeyEventArgs e) {
            if (e.Key == Key.Escape) {
                if (eyedropperWindow != null) {
                    CancelEyedropper();
                } else {
                    Close();
                }
                e.Handled = true;
            } else if (e.Key == Key.Enter && eyedropperWindow == null) {
                e.Handled = true;
                OnFinish(sender, e);
            } else {
                base.OnKeyDown(e);
            }
        }

        private void OnEyedropper(object? sender, RoutedEventArgs e) {
            if (!OperatingSystem.IsWindows()) {
                return;
            }
            if (eyedropperWindow != null) {
                CancelEyedropper();
                return;
            }
            var preview = new EyedropperPreviewWindow(
                onPicked: color => {
                    eyedropperWindow = null;
                    if (DataContext is TrackColorViewModel vm) {
                        vm.PickerColor = color;
                    }
                    Activate();
                },
                onCancelled: () => {
                    eyedropperWindow = null;
                    Activate();
                });
            eyedropperWindow = preview;
            preview.Start();
        }

        private void CancelEyedropper() {
            if (eyedropperWindow != null) {
                var window = eyedropperWindow;
                eyedropperWindow = null;
                window.Cancel();
            }
        }

        private sealed class EyedropperPreviewWindow : Window {
            private const int GridSize = 11;
            private const int HalfGrid = GridSize / 2;
            private const int Zoom = 9;
            private const int LoupeSize = GridSize * Zoom;

            private const int VkLButton = 0x01;
            private const int VkRButton = 0x02;
            private const int VkEscape = 0x1B;
            private const uint Srccopy = 0x00CC0020;
            private const uint DibRgbColors = 0;

            private readonly Action<Color> onPicked;
            private readonly Action onCancelled;
            private readonly DispatcherTimer timer;
            private readonly WriteableBitmap loupeBitmap;
            private readonly Image loupeImage;
            private readonly Border swatchBorder;
            private readonly TextBlock hexText;
            private readonly byte[] pixelBuffer = new byte[GridSize * GridSize * 4];

            private Color currentColor = Avalonia.Media.Colors.Black;
            private bool waitingForRelease;
            private bool closed;

            public EyedropperPreviewWindow(Action<Color> onPicked, Action onCancelled) {
                this.onPicked = onPicked;
                this.onCancelled = onCancelled;

                WindowDecorations = WindowDecorations.None;
                Topmost = true;
                ShowInTaskbar = false;
                ShowActivated = false;
                CanResize = false;
                Background = Brushes.Transparent;
                SizeToContent = SizeToContent.WidthAndHeight;
                IsHitTestVisible = false;

                loupeBitmap = new WriteableBitmap(
                    new PixelSize(GridSize, GridSize),
                    new Vector(96, 96),
                    PixelFormat.Bgra8888,
                    AlphaFormat.Opaque);

                loupeImage = new Image {
                    Source = loupeBitmap,
                    Width = LoupeSize,
                    Height = LoupeSize,
                    Stretch = Stretch.Fill,
                };
                RenderOptions.SetBitmapInterpolationMode(loupeImage, BitmapInterpolationMode.None);

                var crosshair = new Border {
                    Width = Zoom,
                    Height = Zoom,
                    BorderBrush = Brushes.White,
                    BorderThickness = new Thickness(1.5),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                var crosshairOuter = new Border {
                    Width = Zoom + 2,
                    Height = Zoom + 2,
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };

                var loupeHost = new Grid {
                    Width = LoupeSize,
                    Height = LoupeSize,
                    Children = { loupeImage, crosshairOuter, crosshair },
                };

                var loupeFrame = new Border {
                    CornerRadius = new CornerRadius(4),
                    ClipToBounds = true,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(80, 80, 80)),
                    BorderThickness = new Thickness(1),
                    Child = loupeHost,
                };

                swatchBorder = new Border {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(3),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(120, 120, 120)),
                    BorderThickness = new Thickness(1),
                    Background = Brushes.Black,
                };

                hexText = new TextBlock {
                    Text = "#000000",
                    FontSize = 11,
                    FontFamily = new FontFamily("Consolas, Monospace"),
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center,
                };

                var infoRow = new StackPanel {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { swatchBorder, hexText },
                };

                Content = new Border {
                    Background = new SolidColorBrush(Color.FromArgb(235, 30, 30, 30)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(95, 95, 95)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6),
                    Child = new StackPanel {
                        Spacing = 6,
                        Children = { loupeFrame, infoRow },
                    },
                };

                timer = new DispatcherTimer {
                    Interval = TimeSpan.FromMilliseconds(16),
                };
                timer.Tick += OnTick;
            }

            public void Start() {
                waitingForRelease = (GetAsyncKeyState(VkLButton) & 0x8000) != 0;
                UpdateSample();
                Show();
                timer.Start();
            }

            public void Cancel() {
                if (closed) {
                    return;
                }
                CloseInternal();
                onCancelled();
            }

            private void OnTick(object? sender, EventArgs e) {
                if (closed) {
                    return;
                }
                if ((GetAsyncKeyState(VkEscape) & 0x8000) != 0 ||
                    (GetAsyncKeyState(VkRButton) & 0x8000) != 0) {
                    Cancel();
                    return;
                }

                UpdateSample();

                bool leftDown = (GetAsyncKeyState(VkLButton) & 0x8000) != 0;
                if (waitingForRelease) {
                    if (!leftDown) {
                        waitingForRelease = false;
                    }
                    return;
                }
                if (leftDown) {
                    var picked = currentColor;
                    CloseInternal();
                    onPicked(picked);
                }
            }

            private void UpdateSample() {
                if (!GetCursorPos(out var pt)) {
                    return;
                }
                if (CaptureScreenPatch(pt.X - HalfGrid, pt.Y - HalfGrid)) {
                    using (var fb = loupeBitmap.Lock()) {
                        int srcStride = GridSize * 4;
                        for (int y = 0; y < GridSize; y++) {
                            Marshal.Copy(pixelBuffer, y * srcStride, fb.Address + y * fb.RowBytes, srcStride);
                        }
                    }
                    loupeImage.InvalidateVisual();

                    int centerIndex = (HalfGrid * GridSize + HalfGrid) * 4;
                    byte b = pixelBuffer[centerIndex];
                    byte g = pixelBuffer[centerIndex + 1];
                    byte r = pixelBuffer[centerIndex + 2];
                    currentColor = Color.FromRgb(r, g, b);
                    swatchBorder.Background = new SolidColorBrush(currentColor);
                    hexText.Text = $"#{r:X2}{g:X2}{b:X2}";
                }

                PositionNearCursor(pt.X, pt.Y);
            }

            private void PositionNearCursor(int cursorX, int cursorY) {
                const int offset = 20;
                int x = cursorX + offset;
                int y = cursorY + offset;

                var screen = Screens.ScreenFromPoint(new PixelPoint(cursorX, cursorY)) ?? Screens.Primary;
                if (screen != null) {
                    double scaling = screen.Scaling > 0 ? screen.Scaling : 1.0;
                    int estW = (int)Math.Ceiling((Bounds.Width > 0 ? Bounds.Width : LoupeSize + 20) * scaling);
                    int estH = (int)Math.Ceiling((Bounds.Height > 0 ? Bounds.Height : LoupeSize + 46) * scaling);
                    var wa = screen.WorkingArea;
                    if (x + estW > wa.Right) {
                        x = cursorX - offset - estW;
                    }
                    if (y + estH > wa.Bottom) {
                        y = cursorY - offset - estH;
                    }
                }
                Position = new PixelPoint(x, y);
            }

            private bool CaptureScreenPatch(int left, int top) {
                IntPtr screenDc = GetDC(IntPtr.Zero);
                if (screenDc == IntPtr.Zero) {
                    return false;
                }
                IntPtr memDc = IntPtr.Zero;
                IntPtr bmp = IntPtr.Zero;
                IntPtr oldObj = IntPtr.Zero;
                try {
                    memDc = CreateCompatibleDC(screenDc);
                    if (memDc == IntPtr.Zero) {
                        return false;
                    }
                    bmp = CreateCompatibleBitmap(screenDc, GridSize, GridSize);
                    if (bmp == IntPtr.Zero) {
                        return false;
                    }
                    oldObj = SelectObject(memDc, bmp);
                    if (!BitBlt(memDc, 0, 0, GridSize, GridSize, screenDc, left, top, Srccopy)) {
                        return false;
                    }

                    var bmi = new BitmapInfo {
                        bmiHeader = new BitmapInfoHeader {
                            biSize = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                            biWidth = GridSize,
                            biHeight = -GridSize, // top-down
                            biPlanes = 1,
                            biBitCount = 32,
                            biCompression = 0, // BI_RGB
                        },
                    };
                    int rows = GetDIBits(memDc, bmp, 0, GridSize, pixelBuffer, ref bmi, DibRgbColors);
                    if (rows == 0) {
                        return false;
                    }
                    for (int i = 3; i < pixelBuffer.Length; i += 4) {
                        pixelBuffer[i] = 255;
                    }
                    return true;
                } finally {
                    if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero) {
                        SelectObject(memDc, oldObj);
                    }
                    if (bmp != IntPtr.Zero) {
                        DeleteObject(bmp);
                    }
                    if (memDc != IntPtr.Zero) {
                        DeleteDC(memDc);
                    }
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }

            private void CloseInternal() {
                if (closed) {
                    return;
                }
                closed = true;
                timer.Stop();
                timer.Tick -= OnTick;
                Close();
                loupeBitmap.Dispose();
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct PointStruct {
                public int X;
                public int Y;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct BitmapInfoHeader {
                public uint biSize;
                public int biWidth;
                public int biHeight;
                public ushort biPlanes;
                public ushort biBitCount;
                public uint biCompression;
                public uint biSizeImage;
                public int biXPelsPerMeter;
                public int biYPelsPerMeter;
                public uint biClrUsed;
                public uint biClrImportant;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct BitmapInfo {
                public BitmapInfoHeader bmiHeader;
                public uint bmiColors;
            }

            [DllImport("user32.dll")]
            private static extern bool GetCursorPos(out PointStruct lpPoint);

            [DllImport("user32.dll")]
            private static extern short GetAsyncKeyState(int vKey);

            [DllImport("user32.dll")]
            private static extern IntPtr GetDC(IntPtr hWnd);

            [DllImport("user32.dll")]
            private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

            [DllImport("gdi32.dll")]
            private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

            [DllImport("gdi32.dll")]
            private static extern bool DeleteDC(IntPtr hDC);

            [DllImport("gdi32.dll")]
            private static extern IntPtr CreateCompatibleBitmap(IntPtr hDC, int nWidth, int nHeight);

            [DllImport("gdi32.dll")]
            private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

            [DllImport("gdi32.dll")]
            private static extern bool DeleteObject(IntPtr hObject);

            [DllImport("gdi32.dll")]
            private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int width, int height,
                IntPtr hdcSrc, int xSrc, int ySrc, uint rop);

            [DllImport("gdi32.dll")]
            private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines,
                [Out] byte[] lpvBits, ref BitmapInfo lpbi, uint uUsage);
        }
    }
}
