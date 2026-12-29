using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage;

namespace CurrencyScanner;

/// <summary>A BGRA picture of the game's client area.</summary>
public sealed record Frame(byte[] Bgra, int Width, int Height)
{
    /// <summary>Whiteness (lowest of the three colour channels): the game's digits are pure white.</summary>
    public int White(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return 0;
        int i = (y * Width + x) * 4;
        return Math.Min(Bgra[i], Math.Min(Bgra[i + 1], Bgra[i + 2]));
    }

    /// <summary>Cuts out a region and enlarges it (bilinear) for the OCR engine.</summary>
    public SoftwareBitmap Crop(int x, int y, int w, int h, int scale)
    {
        int W = w * scale, H = h * scale;
        var dst = new byte[W * H * 4];
        for (int j = 0; j < H; j++)
        {
            double sy = Math.Clamp(y + (j + .5) / scale - .5, 0, Height - 1.001);
            int y0 = (int)sy; double fy = sy - y0;
            for (int i = 0; i < W; i++)
            {
                double sx = Math.Clamp(x + (i + .5) / scale - .5, 0, Width - 1.001);
                int x0 = (int)sx; double fx = sx - x0;
                int a = (y0 * Width + x0) * 4, b = a + Width * 4, d = (j * W + i) * 4;
                for (int c = 0; c < 3; c++)
                    dst[d + c] = (byte)((Bgra[a + c] * (1 - fx) + Bgra[a + 4 + c] * fx) * (1 - fy)
                                      + (Bgra[b + c] * (1 - fx) + Bgra[b + 4 + c] * fx) * fy);
                dst[d + 3] = 255;
            }
        }
        return SoftwareBitmap.CreateCopyFromBuffer(dst.AsBuffer(), BitmapPixelFormat.Bgra8, W, H, BitmapAlphaMode.Ignore);
    }

    public static async Task<Frame> LoadAsync(string path)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        var dec = await BitmapDecoder.CreateAsync(stream);
        var data = await dec.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        return new Frame(data.DetachPixelData(), (int)dec.PixelWidth, (int)dec.PixelHeight);
    }
}
