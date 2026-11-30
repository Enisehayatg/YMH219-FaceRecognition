using System;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;

namespace YMH219.FaceRecognition.Services;

/// <summary>
/// OpenCV <see cref="VideoCapture"/> üzerinden platformdan bağımsız (macOS/Windows) kamera akışı yöneten servis sınıfı.
/// </summary>
public sealed class CameraCaptureService : IDisposable
{
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _captureTask;
    private bool _disposed;

    /// <summary>
    /// Kamera akışının aktif olup olmadığını belirtir.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Yeni bir kamera karesi yakalandığında tetiklenir. Abone, aldığı <see cref="Mat"/> nesnesini dispose etmelidir.
    /// </summary>
    public event EventHandler<Mat>? FrameCaptured;

    /// <summary>
    /// Kamera başlatılamadığında, izin reddedildiğinde veya akış kesildiğinde tetiklenir.
    /// </summary>
    public event EventHandler<string>? CameraError;

    /// <summary>
    /// Kamerayı başlatır. Kamera bulunamazsa veya erişim izni reddedilirse çökmeden <see langword="false"/> döner.
    /// </summary>
    /// <param name="cameraIndex">Varsayılan kamera indeksi (genellikle 0).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Kamera başarıyla başlatıldıysa <see langword="true"/>.</returns>
    public async Task<bool> StartAsync(int cameraIndex = 0, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _lifecycleLock.WaitAsync(cancellationToken);
        try
        {
            if (IsRunning)
            {
                return true;
            }

            VideoCapture? capture = null;
            try
            {
                // macOS AVFoundation kamera izin penceresini gösterebilmek için VideoCapture başlatması ana thread üzerinde yapılmalıdır.
                if (OperatingSystem.IsMacOS())
                {
                    capture = OpenVideoCapture(cameraIndex);
                }
                else
                {
                    capture = await Task.Run(() => OpenVideoCapture(cameraIndex), cancellationToken);
                }
            }
            catch (Exception ex)
            {
                capture?.Dispose();
                CameraError?.Invoke(
                    this,
                    $"Kamera başlatılırken hata oluştu ({ex.Message}). Kamera iznini kontrol edin veya 'Fotoğraf Yükle' modunu kullanın.");
                return false;
            }

            if (capture is null)
            {
                CameraError?.Invoke(
                    this,
                    "Kamera açılamadı: Cihazda kamera bulunamadı veya macOS/Windows kamera erişim izni reddedildi. Fotoğraf yükleme modunu kullanabilirsiniz.");
                return false;
            }

            // İlk karenin gelip gelmediğini kontrol et (macOS TCC izin reddi durumlarında boş kare dönebilir).
            bool firstFrameOk = await Task.Run(() =>
            {
                using var probeFrame = new Mat();
                for (int attempt = 0; attempt < 15; attempt++)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return false;
                    }

                    if (capture.Read(probeFrame) && !probeFrame.Empty())
                    {
                        FrameCaptured?.Invoke(this, probeFrame.Clone());
                        return true;
                    }

                    Thread.Sleep(50);
                }

                return false;
            }, cancellationToken).ConfigureAwait(false);

            if (!firstFrameOk)
            {
                capture.Dispose();
                CameraError?.Invoke(
                    this,
                    "Kameradan görüntü alınamadı (erişim izni verilmemiş veya kamera başka bir uygulama tarafından kullanılıyor olabilir). Fotoğraf yükleme modunu kullanabilirsiniz.");
                return false;
            }

            _capture = capture;
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            IsRunning = true;
            _captureTask = Task.Run(() => CaptureLoopAsync(_capture, _cts.Token), _cts.Token);

            return true;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <summary>
    /// Aktif kamera akışını güvenli şekilde durdurur.
    /// </summary>
    public async Task StopAsync()
    {
        await _lifecycleLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopInternalAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    private async Task CaptureLoopAsync(VideoCapture capture, CancellationToken token)
    {
        using var frame = new Mat();
        int consecutiveFailures = 0;

        try
        {
            while (!token.IsCancellationRequested)
            {
                bool readOk = false;
                try
                {
                    readOk = capture.Read(frame) && !frame.Empty();
                }
                catch (Exception ex)
                {
                    IsRunning = false;
                    CameraError?.Invoke(
                        this,
                        $"Kamera okuma hatası: {ex.Message}. Fotoğraf yükleme modunu kullanabilirsiniz.");
                    break;
                }

                if (readOk)
                {
                    consecutiveFailures = 0;
                    FrameCaptured?.Invoke(this, frame.Clone());
                }
                else
                {
                    consecutiveFailures++;
                    if (consecutiveFailures >= 30)
                    {
                        IsRunning = false;
                        CameraError?.Invoke(
                            this,
                            "Kamera bağlantısı kesildi veya görüntü akışı durdu. Fotoğraf yükleme modunu kullanabilirsiniz.");
                        break;
                    }
                }

                await Task.Delay(33, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal durdurma akışı.
        }
        finally
        {
            IsRunning = false;
        }
    }

    private static VideoCapture? OpenVideoCapture(int cameraIndex)
    {
        var vc = new VideoCapture(cameraIndex);
        if (!vc.IsOpened())
        {
            vc.Dispose();
            return null;
        }

        vc.Set(VideoCaptureProperties.FrameWidth, 960);
        vc.Set(VideoCaptureProperties.FrameHeight, 540);
        return vc;
    }

    private async Task StopInternalAsync()
    {
        IsRunning = false;

        if (_cts is not null)
        {
            try
            {
                await _cts.CancelAsync().ConfigureAwait(false);
            }
            catch
            {
                // İptal hatalarını yoksay.
            }
        }

        if (_captureTask is not null)
        {
            try
            {
                await _captureTask.ConfigureAwait(false);
            }
            catch
            {
                // Arka plan görevi kapanışını güvenli tamamla.
            }

            _captureTask = null;
        }

        _capture?.Release();
        _capture?.Dispose();
        _capture = null;

        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopInternalAsync().GetAwaiter().GetResult();
        _lifecycleLock.Dispose();
    }
}
