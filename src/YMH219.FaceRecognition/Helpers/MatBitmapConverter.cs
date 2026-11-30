using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using OpenCvSharp;

namespace YMH219.FaceRecognition.Helpers;

/// <summary>
/// OpenCV <see cref="Mat"/> nesnelerini Avalonia <see cref="WriteableBitmap"/> formatına dönüştüren yardımcı sınıf.
/// </summary>
public static class MatBitmapConverter
{
    /// <summary>
    /// BGR veya BGRA formatındaki OpenCV matrisini Avalonia arayüzünde gösterilebilir <see cref="WriteableBitmap"/> örneğine dönüştürür.
    /// </summary>
    public static WriteableBitmap ToWriteableBitmap(Mat sourceMat)
    {
        if (sourceMat is null || sourceMat.Empty())
        {
            throw new ArgumentException("Dönüştürülecek görüntü boş olamaz.", nameof(sourceMat));
        }

        using var bgra = new Mat();
        if (sourceMat.Channels() == 4)
        {
            sourceMat.CopyTo(bgra);
        }
        else if (sourceMat.Channels() == 1)
        {
            Cv2.CvtColor(sourceMat, bgra, ColorConversionCodes.GRAY2BGRA);
        }
        else
        {
            Cv2.CvtColor(sourceMat, bgra, ColorConversionCodes.BGR2BGRA);
        }

        int width = bgra.Width;
        int height = bgra.Height;

        var bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);

        using var frameBuffer = bitmap.Lock();
        int srcStride = (int)bgra.Step();
        int dstStride = frameBuffer.RowBytes;

        if (srcStride == dstStride)
        {
            int totalBytes = srcStride * height;
            byte[] buffer = new byte[totalBytes];
            Marshal.Copy(bgra.Data, buffer, 0, totalBytes);
            Marshal.Copy(buffer, 0, frameBuffer.Address, totalBytes);
        }
        else
        {
            int copyBytesPerRow = Math.Min(srcStride, dstStride);
            byte[] rowBuffer = new byte[copyBytesPerRow];

            for (int y = 0; y < height; y++)
            {
                IntPtr srcRow = IntPtr.Add(bgra.Data, y * srcStride);
                IntPtr dstRow = IntPtr.Add(frameBuffer.Address, y * dstStride);
                Marshal.Copy(srcRow, rowBuffer, 0, copyBytesPerRow);
                Marshal.Copy(rowBuffer, 0, dstRow, copyBytesPerRow);
            }
        }

        return bitmap;
    }
}
