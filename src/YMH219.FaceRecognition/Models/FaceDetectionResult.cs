using System;
using System.Collections.Generic;

namespace YMH219.FaceRecognition.Models;

/// <summary>
/// Tek bir yüz tespitini koordinat ve etiket bilgisiyle temsil eden model.
/// </summary>
/// <param name="Index">1 tabanlı yüz numarası.</param>
/// <param name="X">Sınırlayıcı kutunun sol X koordinatı (piksel).</param>
/// <param name="Y">Sınırlayıcı kutunun üst Y koordinatı (piksel).</param>
/// <param name="Width">Sınırlayıcı kutu genişliği (piksel).</param>
/// <param name="Height">Sınırlayıcı kutu yüksekliği (piksel).</param>
public sealed record DetectedFace(int Index, int X, int Y, int Width, int Height)
{
    /// <summary>
    /// Yüz üzerinde gösterilecek standart etiket.
    /// </summary>
    public string Label => $"Yüz #{Index}";
}

/// <summary>
/// Tek bir görüntü karesindeki yüz tespiti sonucunu temsil eden veri modeli.
/// </summary>
public sealed class FaceDetectionResult
{
    public FaceDetectionResult(
        IReadOnlyList<DetectedFace> faces,
        double processingTimeMs,
        int imageWidth,
        int imageHeight)
    {
        Faces = faces ?? throw new ArgumentNullException(nameof(faces));
        ProcessingTimeMs = processingTimeMs;
        ImageWidth = imageWidth;
        ImageHeight = imageHeight;
        Timestamp = DateTime.Now;
    }

    /// <summary>
    /// Tespit edilen yüzlerin salt okunur listesi.
    /// </summary>
    public IReadOnlyList<DetectedFace> Faces { get; }

    /// <summary>
    /// Toplam tespit edilen yüz sayısı.
    /// </summary>
    public int FaceCount => Faces.Count;

    /// <summary>
    /// Algılama işleminin milisaniye cinsinden süresi.
    /// </summary>
    public double ProcessingTimeMs { get; }

    /// <summary>
    /// İşlenen görüntünün genişliği (piksel).
    /// </summary>
    public int ImageWidth { get; }

    /// <summary>
    /// İşlenen görüntünün yüksekliği (piksel).
    /// </summary>
    public int ImageHeight { get; }

    /// <summary>
    /// Tespit işleminin tamamlandığı zaman damgası.
    /// </summary>
    public DateTime Timestamp { get; }
}
