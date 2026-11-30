using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using OpenCvSharp;
using SkiaSharp;
using YMH219.FaceRecognition.Models;
using YMH219.FaceRecognition.Services.Interfaces;

namespace YMH219.FaceRecognition.Services;

/// <summary>
/// OpenCvSharp4 ve Haar Cascade (<c>haarcascade_frontalface_default.xml</c>) kullanarak yüz tespiti yapan servis sınıfı.
/// </summary>
public sealed class OpenCvFaceDetectorService : IFaceDetectorService
{
    private const string DefaultCascadeRelativePath = "Assets/Cascades/haarcascade_frontalface_default.xml";

    private readonly CascadeClassifier _cascadeClassifier;
    private readonly object _detectLock = new();
    private bool _disposed;

    public OpenCvFaceDetectorService(string? cascadePath = null)
    {
        CascadeFilePath = ResolveCascadePath(cascadePath);
        _cascadeClassifier = new CascadeClassifier(CascadeFilePath);

        if (_cascadeClassifier.Empty())
        {
            _cascadeClassifier.Dispose();
            throw new InvalidOperationException(
                $"Haar Cascade modeli yüklenemedi: '{CascadeFilePath}'.");
        }
    }

    public bool IsModelLoaded => !_disposed && !_cascadeClassifier.Empty();

    public string CascadeFilePath { get; }

    public FaceDetectionResult DetectFaces(Mat image)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (image is null || image.Empty())
        {
            throw new ArgumentException("İşlenecek görüntü boş olamaz.", nameof(image));
        }

        var stopwatch = Stopwatch.StartNew();

        using var gray = new Mat();
        if (image.Channels() == 1)
        {
            image.CopyTo(gray);
        }
        else if (image.Channels() == 4)
        {
            Cv2.CvtColor(image, gray, ColorConversionCodes.BGRA2GRAY);
        }
        else
        {
            Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);
        }

        Cv2.EqualizeHist(gray, gray);

        Rect[] rawRects;
        lock (_detectLock)
        {
            rawRects = _cascadeClassifier.DetectMultiScale(
                image: gray,
                scaleFactor: 1.1,
                minNeighbors: 5,
                flags: HaarDetectionTypes.ScaleImage,
                minSize: new Size(30, 30));
        }

        var orderedFaces = rawRects
            .OrderBy(r => r.X)
            .ThenBy(r => r.Y)
            .Select((rect, index) => new DetectedFace(
                Index: index + 1,
                X: rect.X,
                Y: rect.Y,
                Width: rect.Width,
                Height: rect.Height))
            .ToList();

        stopwatch.Stop();

        return new FaceDetectionResult(
            faces: orderedFaces,
            processingTimeMs: stopwatch.Elapsed.TotalMilliseconds,
            imageWidth: image.Width,
            imageHeight: image.Height);
    }

    public Mat AnnotateFaces(Mat sourceImage, FaceDetectionResult result)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (sourceImage is null || sourceImage.Empty())
        {
            throw new ArgumentException("Kaynak görüntü boş olamaz.", nameof(sourceImage));
        }

        ArgumentNullException.ThrowIfNull(result);

        using var bgra = new Mat();
        if (sourceImage.Channels() == 4)
        {
            sourceImage.CopyTo(bgra);
        }
        else if (sourceImage.Channels() == 1)
        {
            Cv2.CvtColor(sourceImage, bgra, ColorConversionCodes.GRAY2BGRA);
        }
        else
        {
            Cv2.CvtColor(sourceImage, bgra, ColorConversionCodes.BGR2BGRA);
        }

        if (result.Faces.Count > 0)
        {
            DrawAnnotationsWithSkia(bgra, result.Faces);
        }

        var annotatedBgr = new Mat();
        Cv2.CvtColor(bgra, annotatedBgr, ColorConversionCodes.BGRA2BGR);
        return annotatedBgr;
    }

    private static void DrawAnnotationsWithSkia(Mat bgraMat, IReadOnlyList<DetectedFace> faces)
    {
        var imageInfo = new SKImageInfo(
            bgraMat.Width,
            bgraMat.Height,
            SKColorType.Bgra8888,
            SKAlphaType.Premul);

        using var surface = SKSurface.Create(imageInfo, bgraMat.Data, (int)bgraMat.Step());
        if (surface is null)
        {
            return;
        }

        var canvas = surface.Canvas;
        float strokeWidth = Math.Clamp(bgraMat.Width / 280f, 2f, 6f);
        float textSize = Math.Clamp(bgraMat.Width / 40f, 14f, 36f);

        using var boxPaint = new SKPaint
        {
            Color = new SKColor(34, 197, 94), // Yeşil (#22C55E)
            Style = SKPaintStyle.Stroke,
            StrokeWidth = strokeWidth,
            IsAntialias = true
        };

        using var badgeBackgroundPaint = new SKPaint
        {
            Color = new SKColor(22, 163, 74, 235),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };

        using var typeface = SKTypeface.FromFamilyName(
            "Arial",
            SKFontStyleWeight.Bold,
            SKFontStyleWidth.Normal,
            SKFontStyleSlant.Upright) ?? SKTypeface.Default;

        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            TextSize = textSize,
            Typeface = typeface,
            IsAntialias = true
        };

        var fontMetrics = textPaint.FontMetrics;
        float textHeight = fontMetrics.Descent - fontMetrics.Ascent;
        float horizontalPadding = Math.Max(6f, textSize * 0.4f);
        float verticalPadding = Math.Max(4f, textSize * 0.22f);

        foreach (var face in faces)
        {
            var boxRect = new SKRect(
                face.X,
                face.Y,
                face.X + face.Width,
                face.Y + face.Height);

            canvas.DrawRect(boxRect, boxPaint);

            string label = face.Label;
            float textWidth = textPaint.MeasureText(label);
            float badgeWidth = textWidth + (horizontalPadding * 2f);
            float badgeHeight = textHeight + (verticalPadding * 2f);

            float badgeLeft = Math.Clamp(face.X, 0f, Math.Max(0f, bgraMat.Width - badgeWidth));
            float badgeTop = face.Y >= badgeHeight + 4f
                ? face.Y - badgeHeight - 2f
                : Math.Min(face.Y + 2f, Math.Max(0f, bgraMat.Height - badgeHeight));

            var badgeRect = new SKRect(
                badgeLeft,
                badgeTop,
                badgeLeft + badgeWidth,
                badgeTop + badgeHeight);

            canvas.DrawRoundRect(badgeRect, 4f, 4f, badgeBackgroundPaint);

            float textX = badgeLeft + horizontalPadding;
            float textY = badgeTop + verticalPadding - fontMetrics.Ascent;
            canvas.DrawText(label, textX, textY, textPaint);
        }

        canvas.Flush();
    }

    private static string ResolveCascadePath(string? customPath)
    {
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(customPath))
        {
            candidates.Add(customPath);
        }

        string normalizedRelative = DefaultCascadeRelativePath.Replace('/', Path.DirectorySeparatorChar);
        candidates.Add(Path.Combine(AppContext.BaseDirectory, normalizedRelative));
        candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), normalizedRelative));
        candidates.Add(Path.Combine(
            Directory.GetCurrentDirectory(),
            "src",
            "YMH219.FaceRecognition",
            normalizedRelative));

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        throw new FileNotFoundException(
            $"Haar Cascade dosyası bulunamadı. Aranan birincil yol: '{Path.Combine(AppContext.BaseDirectory, normalizedRelative)}'.",
            DefaultCascadeRelativePath);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        lock (_detectLock)
        {
            _cascadeClassifier.Dispose();
            _disposed = true;
        }
    }
}
