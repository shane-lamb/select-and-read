using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace SelectAndRead;

/// <summary>Primary-screen geometry and the freeze-frame capture (SPEC 2.2, 3).</summary>
internal static class ScreenCapture
{
    /// <summary>
    /// Primary monitor size in physical pixels. Its origin is always (0,0) by definition,
    /// which is why only a Size is needed: screen, capture and overlay coordinates are all
    /// the same numbers, with no offset anywhere.
    ///
    /// Deliberately uses GetSystemMetrics rather than Screen.Bounds: the latter is affected
    /// by the process DPI awareness context and is the classic source of mispositioned
    /// overlays (SPEC 4.2).
    /// </summary>
    internal static Size GetScreenSize() => new(
        Native.GetSystemMetrics(Native.SM_CXSCREEN),
        Native.GetSystemMetrics(Native.SM_CYSCREEN));

    /// <summary>
    /// Captures the primary monitor. This runs before the overlay is shown so the overlay
    /// can never contaminate what is recognised, and the scene cannot change mid-drag
    /// (SPEC 2.2).
    /// </summary>
    internal static Bitmap CaptureScreen(Size size)
    {
        // Format32bppRgb, NOT Format32bppArgb. BitBlt copies only the colour channels and
        // leaves the alpha bytes at zero, so an ARGB bitmap comes back fully transparent:
        // DrawImage then paints nothing and the overlay renders as solid black. The Rgb
        // format has no alpha channel, so every pixel is treated as opaque.
        var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppRgb);
        try
        {
            using var g = Graphics.FromImage(bmp);

            // CAPTUREBLT so layered windows are included. This goes through BitBlt rather
            // than Graphics.CopyFromScreen because CopyPixelOperation is not a [Flags]
            // enum - OR-ing the two constants produces a value the managed overload
            // rejects with ArgumentException at runtime.
            var screenDc = Native.GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) throw new InvalidOperationException("No screen DC.");

            var targetDc = g.GetHdc();
            try
            {
                if (!Native.BitBlt(
                        targetDc, 0, 0, size.Width, size.Height,
                        screenDc, 0, 0, Native.SRCCOPY | Native.CAPTUREBLT))
                {
                    throw new InvalidOperationException("Screen capture failed.");
                }
            }
            finally
            {
                g.ReleaseHdc(targetDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }

            return bmp;
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
    }

    /// <summary>Crops in freeze-frame coordinates, clamped to the image.</summary>
    internal static Bitmap Crop(Bitmap source, Rectangle rect)
    {
        rect.Intersect(new Rectangle(0, 0, source.Width, source.Height));
        if (rect.Width <= 0 || rect.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(rect), "Selection is outside the capture.");

        return source.Clone(rect, source.PixelFormat);
    }

    /// <summary>
    /// Only a genuinely uniform crop is blank (SPEC 3.1). A sampling grid can land in
    /// the spaces between letters on every line of a perfectly readable paragraph.
    /// </summary>
    internal static bool LooksBlank(Bitmap bmp)
    {
        var row = new int[bmp.Width];
        var data = bmp.LockBits(new Rectangle(Point.Empty, bmp.Size),
            ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try
        {
            // BitBlt leaves the high byte undefined. Compare only RGB, and honour the
            // signed stride rather than assuming tightly packed, top-down scan lines.
            const int rgb = 0x00FFFFFF;
            var first = Marshal.ReadInt32(data.Scan0) & rgb;
            for (var y = 0; y < data.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                foreach (var pixel in row)
                    if ((pixel & rgb) != first) return false;
            }
            return true;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }
}
