using System;
using OpenCvSharp;
using YMH219.FaceRecognition.Models;

namespace YMH219.FaceRecognition.Services.Interfaces;

/// <summary>
/// Yüz tespiti ve tespit sonuçlarının görüntü üzerine işlenmesi için servis sözleşmesi.
/// </summary>
public interface IFaceDetectorService : IDisposable
{
    /// <summary>
    /// Haar Cascade model dosyasının başarıyla yüklenip yüklenmediğini belirtir.
    /// </summary>
    bool IsModelLoaded { get; }

    /// <summary>
    /// Kullanılan Haar Cascade XML dosyasının tam yolu.
    /// </summary>
    string CascadeFilePath { get; }

    /// <summary>
    /// Verilen OpenCV matrisindeki yüzleri algılar ve analiz sonucunu döndürür.
    /// </summary>
    /// <param name="image">BGR formatında kaynak görüntü.</param>
    /// <returns>Tespit edilen yüzler ve işlem süresi bilgisi.</returns>
    FaceDetectionResult DetectFaces(Mat image);

    /// <summary>
    /// Tespit edilen yüzlerin etrafına yeşil çerçeve ve etiket çizer.
    /// </summary>
    /// <param name="sourceImage">BGR formatında kaynak görüntü.</param>
    /// <param name="result">Yüz tespiti sonucu.</param>
    /// <returns>Üzerine işaretleme yapılmış yeni BGR görüntü.</returns>
    Mat AnnotateFaces(Mat sourceImage, FaceDetectionResult result);
}
