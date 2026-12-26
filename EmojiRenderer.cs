using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class EmojiRenderer
{
    const int MaxCacheEntries = 1024;
    const int Supersample = 2;
    const uint ClsctxInprocServer = 1;
    const uint D2D1FactoryTypeMultiThreaded = 1;
    const uint DWriteFactoryTypeShared = 0;
    const uint WicBitmapCacheOnLoad = 2;
    const uint DxgiFormatB8G8R8A8Unorm = 87;
    const uint D2D1AlphaModePremultiplied = 1;
    const uint D2D1TextAntialiasModeGrayscale = 2;
    const uint D2D1DrawTextOptionsNone = 0;
    const uint D2D1DrawTextOptionsEnableColorFont = 4;

    static readonly object RenderLock = new();
    static readonly ConcurrentDictionary<(string Symbol, int PixelSize, bool Color, bool Dark), BitmapSource> Cache = new();

    static Guid ClsidWicImagingFactory = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
    static Guid IidWicImagingFactory = new("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
    static Guid WicPixelFormat32bppPbgra = new("6fddc324-4e03-4bfe-b185-3d77768dc910");
    static Guid IidD2D1Factory = new("06152247-6f50-465a-9245-118bfd3b6007");
    static Guid IidDWriteFactory = new("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");

    static IntPtr wicFactory;
    static IntPtr d2dFactory;
    static IntPtr dwriteFactory;
    static bool factoriesFailed;

    [StructLayout(LayoutKind.Sequential)]
    struct D2D1ColorF
    {
        public float R, G, B, A;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct D2D1RectF
    {
        public float Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct D2D1PixelFormat
    {
        public uint Format;
        public uint AlphaMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct D2D1RenderTargetProperties
    {
        public uint Type;
        public D2D1PixelFormat PixelFormat;
        public float DpiX;
        public float DpiY;
        public uint Usage;
        public uint MinLevel;
    }

    [DllImport("ole32.dll")]
    static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, out IntPtr ppv);

    [DllImport("d2d1.dll")]
    static extern int D2D1CreateFactory(uint factoryType, ref Guid riid, IntPtr pFactoryOptions, out IntPtr ppIFactory);

    [DllImport("dwrite.dll")]
    static extern int DWriteCreateFactory(uint factoryType, ref Guid iid, out IntPtr factory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateWicBitmapDelegate(IntPtr self, uint width, uint height, ref Guid pixelFormat, uint option, out IntPtr bitmap);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CopyPixelsDelegate(IntPtr self, IntPtr prc, uint stride, uint bufferSize, [Out] byte[] buffer);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateWicBitmapRenderTargetDelegate(IntPtr self, IntPtr wicBitmap, ref D2D1RenderTargetProperties props, out IntPtr renderTarget);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateSolidColorBrushDelegate(IntPtr self, ref D2D1ColorF color, IntPtr props, out IntPtr brush);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void DrawTextDelegate(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string text, uint length, IntPtr format,
        ref D2D1RectF layoutRect, IntPtr brush, uint options, int measuringMode);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void SetTextAntialiasModeDelegate(IntPtr self, uint mode);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void ClearDelegate(IntPtr self, ref D2D1ColorF clearColor);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void BeginDrawDelegate(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int EndDrawDelegate(IntPtr self, out ulong tag1, out ulong tag2);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateTextFormatDelegate(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string family, IntPtr collection,
        int weight, int style, int stretch, float fontSize, [MarshalAs(UnmanagedType.LPWStr)] string locale, out IntPtr format);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int SetAlignmentDelegate(IntPtr self, int alignment);

    static T VtableMethod<T>(IntPtr comObject, int slot) where T : Delegate
    {
        IntPtr vtable = Marshal.ReadIntPtr(comObject);
        IntPtr fnPtr = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(fnPtr);
    }

    static bool EnsureFactories()
    {
        if (factoriesFailed) return false;
        if (wicFactory != IntPtr.Zero && d2dFactory != IntPtr.Zero && dwriteFactory != IntPtr.Zero) return true;

        try
        {
            if (wicFactory == IntPtr.Zero)
            {
                int hr = CoCreateInstance(ref ClsidWicImagingFactory, IntPtr.Zero, ClsctxInprocServer, ref IidWicImagingFactory, out wicFactory);
                if (hr < 0 || wicFactory == IntPtr.Zero) { factoriesFailed = true; return false; }
            }
            if (d2dFactory == IntPtr.Zero)
            {
                int hr = D2D1CreateFactory(D2D1FactoryTypeMultiThreaded, ref IidD2D1Factory, IntPtr.Zero, out d2dFactory);
                if (hr < 0 || d2dFactory == IntPtr.Zero) { factoriesFailed = true; return false; }
            }
            if (dwriteFactory == IntPtr.Zero)
            {
                int hr = DWriteCreateFactory(DWriteFactoryTypeShared, ref IidDWriteFactory, out dwriteFactory);
                if (hr < 0 || dwriteFactory == IntPtr.Zero) { factoriesFailed = true; return false; }
            }
            return true;
        }
        catch
        {
            factoriesFailed = true;
            return false;
        }
    }

    public static BitmapSource Render(string symbol, double dipSize, double dpiScale, bool color, bool? darkSurface = null)
        => RenderSymbol(symbol, dipSize, dpiScale, color, darkSurface ?? SoftKeyTheme.Dark, CancellationToken.None);

    internal static async Task PreparePageAsync(string[] symbols, double dipSize, double dpiScale,
        bool color, bool dark, CancellationToken token)
    {
        try
        {
            // Let rapid searches and page turns settle. Only immutable values
            // cross to the worker, and RenderCore freezes the resulting bitmaps.
            await Task.Delay(60, token).ConfigureAwait(false);
            foreach (string symbol in symbols)
            {
                if (token.IsCancellationRequested || Cache.Count >= MaxCacheEntries) break;
                RenderSymbol(symbol, dipSize, dpiScale, color, dark, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (!SoftKeyResilience.IsFatal(ex))
        {
            // A cache miss is safe: the visible page retains its normal rendering fallback.
            System.Diagnostics.Trace.WriteLine($"Emoji preview skipped: {ex.GetType().Name}");
        }
    }

    static BitmapSource RenderSymbol(string symbol, double dipSize, double dpiScale, bool color,
        bool darkSurface, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(symbol)) return null;
        double safeDpi = double.IsFinite(dpiScale) && dpiScale > 0 ? dpiScale : 1.0;
        double safeDip = double.IsFinite(dipSize) && dipSize > 0 ? dipSize : 20.0;
        int pixelSize = Math.Clamp((int)Math.Round(safeDip * safeDpi * Supersample), 32, 256);
        bool dark = !color && darkSurface;
        var key = (symbol, pixelSize, color, dark);

        // A visible, cached tile never waits for the native renderer.
        if (Cache.TryGetValue(key, out var cached)) return cached;
        lock (RenderLock)
        {
            if (Cache.TryGetValue(key, out cached)) return cached;
            if (token.IsCancellationRequested || (token.CanBeCanceled && Cache.Count >= MaxCacheEntries)) return null;
            var bitmap = RenderCore(symbol, pixelSize, safeDpi, color, dark);
            if (bitmap != null)
            {
                if (Cache.Count >= MaxCacheEntries) Cache.Clear();
                Cache[key] = bitmap;
            }
            return bitmap;
        }
    }

    public static UIElement CreateVisual(string symbol, double dipSize, double dpiScale, bool color, bool? darkSurface = null)
    {
        var source = Render(symbol, dipSize, dpiScale, color, darkSurface);
        if (source != null)
        {
            var image = new Image
            {
                Source = source,
                Width = dipSize,
                Height = dipSize,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }

        var fallback = new TextBlock
        {
            Text = symbol,
            FontFamily = EmojiCatalog.EmojiFontFamily,
            FontSize = Math.Round(dipSize * 0.85),
            Foreground = SoftKeyPopupDesign.PrimaryText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        TextOptions.SetTextFormattingMode(fallback, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(fallback, TextRenderingMode.Grayscale);
        return fallback;
    }

    static BitmapSource RenderCore(string symbol, int pixelSize, double dpiScale, bool color, bool dark)
    {
        if (!EnsureFactories()) return null;

        IntPtr wicBitmap = IntPtr.Zero;
        IntPtr renderTarget = IntPtr.Zero;
        IntPtr brush = IntPtr.Zero;
        IntPtr textFormat = IntPtr.Zero;
        try
        {
            var pixelFormat = WicPixelFormat32bppPbgra;
            var createBitmap = VtableMethod<CreateWicBitmapDelegate>(wicFactory, 17);
            if (createBitmap(wicFactory, (uint)pixelSize, (uint)pixelSize, ref pixelFormat, WicBitmapCacheOnLoad, out wicBitmap) < 0
                || wicBitmap == IntPtr.Zero)
                return null;

            var rtProps = new D2D1RenderTargetProperties
            {
                Type = 0,
                PixelFormat = new D2D1PixelFormat { Format = DxgiFormatB8G8R8A8Unorm, AlphaMode = D2D1AlphaModePremultiplied },
                DpiX = 96f,
                DpiY = 96f,
                Usage = 0,
                MinLevel = 0
            };
            var createRt = VtableMethod<CreateWicBitmapRenderTargetDelegate>(d2dFactory, 13);
            if (createRt(d2dFactory, wicBitmap, ref rtProps, out renderTarget) < 0 || renderTarget == IntPtr.Zero)
                return null;

            // Match SoftKey PrimaryText so monochrome glyphs stay crisp in both themes.
            var ink = dark ? SoftKeyTheme.Rgb(0xF4F7FA) : SoftKeyTheme.Rgb(0x23211E);
            var inkColor = new D2D1ColorF
            {
                R = ink.R / 255f,
                G = ink.G / 255f,
                B = ink.B / 255f,
                A = 1f
            };
            var createBrush = VtableMethod<CreateSolidColorBrushDelegate>(renderTarget, 8);
            if (createBrush(renderTarget, ref inkColor, IntPtr.Zero, out brush) < 0 || brush == IntPtr.Zero)
                return null;

            float fontSize = pixelSize * 0.86f;
            var createTextFormat = VtableMethod<CreateTextFormatDelegate>(dwriteFactory, 15);
            if (createTextFormat(dwriteFactory, "Segoe UI Emoji", IntPtr.Zero, 400, 0, 5, fontSize, "sv-SE", out textFormat) < 0
                || textFormat == IntPtr.Zero)
                return null;

            VtableMethod<SetAlignmentDelegate>(textFormat, 3)(textFormat, 2); // Center horizontally
            VtableMethod<SetAlignmentDelegate>(textFormat, 4)(textFormat, 2); // Center vertically
            VtableMethod<SetAlignmentDelegate>(textFormat, 5)(textFormat, 1); // No wrapping

            VtableMethod<SetTextAntialiasModeDelegate>(renderTarget, 34)(renderTarget, D2D1TextAntialiasModeGrayscale);
            VtableMethod<BeginDrawDelegate>(renderTarget, 48)(renderTarget);

            var clearColor = new D2D1ColorF { R = 0, G = 0, B = 0, A = 0 };
            VtableMethod<ClearDelegate>(renderTarget, 47)(renderTarget, ref clearColor);

            var layoutRect = new D2D1RectF { Left = 0, Top = 0, Right = pixelSize, Bottom = pixelSize };
            uint drawOptions = color ? D2D1DrawTextOptionsEnableColorFont : D2D1DrawTextOptionsNone;
            VtableMethod<DrawTextDelegate>(renderTarget, 27)(renderTarget, symbol, (uint)symbol.Length, textFormat, ref layoutRect, brush, drawOptions, 0);

            if (VtableMethod<EndDrawDelegate>(renderTarget, 49)(renderTarget, out _, out _) < 0)
                return null;

            uint stride = (uint)(pixelSize * 4);
            byte[] pixels = new byte[stride * pixelSize];
            var copyPixels = VtableMethod<CopyPixelsDelegate>(wicBitmap, 7);
            if (copyPixels(wicBitmap, IntPtr.Zero, stride, (uint)pixels.Length, pixels) < 0)
                return null;

            double dpi = 96.0 * dpiScale * Supersample;
            var source = BitmapSource.Create(pixelSize, pixelSize, dpi, dpi, PixelFormats.Pbgra32, null, pixels, (int)stride);
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (textFormat != IntPtr.Zero) Marshal.Release(textFormat);
            if (brush != IntPtr.Zero) Marshal.Release(brush);
            if (renderTarget != IntPtr.Zero) Marshal.Release(renderTarget);
            if (wicBitmap != IntPtr.Zero) Marshal.Release(wicBitmap);
        }
    }
}
