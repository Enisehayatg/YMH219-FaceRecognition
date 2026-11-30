using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenCvSharp;
using YMH219.FaceRecognition.Helpers;
using YMH219.FaceRecognition.Models;
using YMH219.FaceRecognition.Services;
using YMH219.FaceRecognition.Services.Interfaces;

namespace YMH219.FaceRecognition.Views;

public partial class MainWindow : Avalonia.Controls.Window
{
    private readonly CameraCaptureService _cameraService;
    private readonly IFaceDetectorService? _faceDetectorService;
    private readonly object _imageLock = new();

    private Mat? _currentAnnotatedMat;
    private int _isProcessingFrame;
    private bool _isClosing;

    public MainWindow()
    {
        InitializeComponent();

        _cameraService = new CameraCaptureService();
        _cameraService.FrameCaptured += CameraService_FrameCaptured;
        _cameraService.CameraError += CameraService_CameraError;

        try
        {
            _faceDetectorService = new OpenCvFaceDetectorService();
            SetStatusBadge(AppStatusState.Ready);
            SetStatusMessage(
                $"Haar Cascade modeli yüklendi. Hazır: Canlı kamera veya fotoğraf seçebilirsiniz.",
                isWarning: false);
        }
        catch (Exception ex)
        {
            SetStatusBadge(AppStatusState.Ready);
            SetStatusMessage($"Model yükleme hatası: {ex.Message}", isWarning: true);
            StartCameraButton.IsEnabled = false;
            LoadImageButton.IsEnabled = false;
        }
    }

    private async void StartCameraButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_faceDetectorService is null)
        {
            SetStatusMessage("Yüz tespiti servisi hazır değil.", isWarning: true);
            return;
        }

        StartCameraButton.IsEnabled = false;
        SetStatusMessage("Kamera başlatılıyor, lütfen bekleyin...", isWarning: false);

        try
        {
            bool started = await _cameraService.StartAsync();
            if (started)
            {
                StopCameraButton.IsEnabled = true;
                SetStatusBadge(AppStatusState.CameraActive);
                SetStatusMessage("Canlı kamera akışı aktif. Yüz tespiti gerçek zamanlı çalışıyor.", isWarning: false);
            }
            else
            {
                StartCameraButton.IsEnabled = true;
                StopCameraButton.IsEnabled = false;
                SetStatusBadge(AppStatusState.Ready);
            }
        }
        catch (Exception ex)
        {
            StartCameraButton.IsEnabled = true;
            StopCameraButton.IsEnabled = false;
            SetStatusBadge(AppStatusState.Ready);
            SetStatusMessage(
                $"Kamera başlatılamadı ({ex.Message}). 'Fotoğraf Yükle (.jpg/.png)' butonunu kullanabilirsiniz.",
                isWarning: true);
        }
    }

    private async void StopCameraButton_Click(object? sender, RoutedEventArgs e)
    {
        await StopCameraInternalAsync();
        SetStatusBadge(AppStatusState.Ready);
        SetStatusMessage("Kamera durduruldu. Fotoğraf yükleyebilir veya kamerayı yeniden başlatabilirsiniz.", isWarning: false);
    }

    private async void LoadImageButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_faceDetectorService is null)
        {
            SetStatusMessage("Yüz tespiti servisi hazır değil.", isWarning: true);
            return;
        }

        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel?.StorageProvider is null)
            {
                SetStatusMessage("Dosya seçici bu platformda başlatılamadı.", isWarning: true);
                return;
            }

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Yüz Tespiti İçin Fotoğraf Seçin",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Görsel Dosyaları (*.jpg, *.jpeg, *.png)")
                    {
                        Patterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.bmp" }
                    }
                }
            });

            if (files.Count == 0)
            {
                return;
            }

            string? localPath = files[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
            {
                SetStatusMessage("Seçilen dosya yoluna erişilemedi.", isWarning: true);
                return;
            }

            if (_cameraService.IsRunning)
            {
                await StopCameraInternalAsync();
            }

            SetStatusMessage($"Görsel analiz ediliyor: {Path.GetFileName(localPath)}...", isWarning: false);

            byte[] fileBytes = await File.ReadAllBytesAsync(localPath);
            using var sourceMat = Cv2.ImDecode(fileBytes, ImreadModes.Color);

            if (sourceMat.Empty())
            {
                SetStatusMessage("Seçilen dosya geçerli bir görsel olarak okunamadı.", isWarning: true);
                return;
            }

            var (result, annotatedMat, bitmap) = await Task.Run(() =>
            {
                var detection = _faceDetectorService.DetectFaces(sourceMat);
                var annotated = _faceDetectorService.AnnotateFaces(sourceMat, detection);
                var wb = MatBitmapConverter.ToWriteableBitmap(annotated);
                return (detection, annotated, wb);
            });

            UpdateDisplayedFrame(annotatedMat, bitmap, result, $"Dosya ({result.ImageWidth}×{result.ImageHeight})");
            SetStatusBadge(AppStatusState.AnalysisCompleted);
            SetStatusMessage(
                result.FaceCount > 0
                    ? $"Analiz tamamlandı: {result.FaceCount} yüz tespit edildi ({result.ProcessingTimeMs:F1} ms)."
                    : $"Analiz tamamlandı: Fotoğrafta yüz tespit edilmedi ({result.ProcessingTimeMs:F1} ms).",
                isWarning: false);
        }
        catch (Exception ex)
        {
            SetStatusMessage($"Fotoğraf yüklenirken hata oluştu: {ex.Message}", isWarning: true);
        }
    }

    private async void SaveImageButton_Click(object? sender, RoutedEventArgs e)
    {
        Mat? matToSave = null;
        lock (_imageLock)
        {
            if (_currentAnnotatedMat is not null && !_currentAnnotatedMat.Empty())
            {
                matToSave = _currentAnnotatedMat.Clone();
            }
        }

        if (matToSave is null)
        {
            SetStatusMessage("Kaydedilecek işlenmiş bir görüntü bulunmuyor.", isWarning: true);
            return;
        }

        try
        {
            using (matToSave)
            {
                var topLevel = TopLevel.GetTopLevel(this);
                if (topLevel?.StorageProvider is null)
                {
                    SetStatusMessage("Dosya kaydetme penceresi açılamadı.", isWarning: true);
                    return;
                }

                var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "İşlenmiş Görüntüyü Kaydet",
                    SuggestedFileName = $"yuz_tespiti_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExtension = "png",
                    FileTypeChoices = new[]
                    {
                        new FilePickerFileType("PNG Görseli (*.png)") { Patterns = new[] { "*.png" } },
                        new FilePickerFileType("JPEG Görseli (*.jpg)") { Patterns = new[] { "*.jpg", "*.jpeg" } }
                    }
                });

                if (file is null)
                {
                    return;
                }

                string? savePath = file.TryGetLocalPath();
                if (string.IsNullOrWhiteSpace(savePath))
                {
                    SetStatusMessage("Geçerli bir kayıt yolu seçilmedi.", isWarning: true);
                    return;
                }

                string ext = Path.GetExtension(savePath).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png")
                {
                    ext = ".png";
                    savePath += ".png";
                }

                Cv2.ImEncode(ext, matToSave, out byte[] encodedBytes);
                await File.WriteAllBytesAsync(savePath, encodedBytes);

                SetStatusMessage($"Görüntü başarıyla kaydedildi: {savePath}", isWarning: false);
            }
        }
        catch (Exception ex)
        {
            SetStatusMessage($"Görüntü kaydedilirken hata oluştu: {ex.Message}", isWarning: true);
        }
    }

    private void CameraService_FrameCaptured(object? sender, Mat capturedFrame)
    {
        if (_isClosing || _faceDetectorService is null)
        {
            capturedFrame.Dispose();
            return;
        }

        if (Interlocked.CompareExchange(ref _isProcessingFrame, 1, 0) != 0)
        {
            capturedFrame.Dispose();
            return;
        }

        _ = Task.Run(() =>
        {
            try
            {
                using (capturedFrame)
                {
                    var result = _faceDetectorService.DetectFaces(capturedFrame);
                    var annotated = _faceDetectorService.AnnotateFaces(capturedFrame, result);
                    var bitmap = MatBitmapConverter.ToWriteableBitmap(annotated);

                    Dispatcher.UIThread.Post(() =>
                    {
                        if (_isClosing || !_cameraService.IsRunning)
                        {
                            annotated.Dispose();
                            bitmap.Dispose();
                            return;
                        }

                        UpdateDisplayedFrame(
                            annotated,
                            bitmap,
                            result,
                            $"Kamera ({result.ImageWidth}×{result.ImageHeight})");
                    });
                }
            }
            catch (Exception ex)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!_isClosing)
                    {
                        SetStatusMessage($"Kare işleme hatası: {ex.Message}", isWarning: true);
                    }
                });
            }
            finally
            {
                Interlocked.Exchange(ref _isProcessingFrame, 0);
            }
        });
    }

    private void CameraService_CameraError(object? sender, string errorMessage)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_isClosing)
            {
                return;
            }

            StartCameraButton.IsEnabled = _faceDetectorService is not null;
            StopCameraButton.IsEnabled = false;
            SetStatusBadge(AppStatusState.Ready);
            SetStatusMessage(errorMessage, isWarning: true);
        });
    }

    private async Task StopCameraInternalAsync()
    {
        StopCameraButton.IsEnabled = false;
        await _cameraService.StopAsync();
        StartCameraButton.IsEnabled = _faceDetectorService is not null;
    }

    private void UpdateDisplayedFrame(
        Mat annotatedMat,
        Avalonia.Media.Imaging.WriteableBitmap bitmap,
        FaceDetectionResult result,
        string sourceInfo)
    {
        lock (_imageLock)
        {
            _currentAnnotatedMat?.Dispose();
            _currentAnnotatedMat = annotatedMat;
        }

        var oldBitmap = PreviewImage.Source as IDisposable;
        PreviewImage.Source = bitmap;
        oldBitmap?.Dispose();

        EmptyStatePanel.IsVisible = false;
        SaveImageButton.IsEnabled = true;

        FaceCountText.Text = result.FaceCount.ToString();
        ProcessingTimeText.Text = $"{result.ProcessingTimeMs:F1} ms";
        SourceInfoText.Text = sourceInfo;

        FacesListBox.ItemsSource = result.Faces.Count > 0
            ? result.Faces
                .Select(f => $"{f.Label}  •  {f.Width}×{f.Height} px  ({f.X}, {f.Y})")
                .ToList()
            : new List<string> { "Tespit edilen yüz yok" };
    }

    private void SetStatusBadge(AppStatusState state)
    {
        switch (state)
        {
            case AppStatusState.CameraActive:
                StatusBadgeText.Text = "Kamera Aktif";
                StatusBadgeBorder.Background = new SolidColorBrush(Color.Parse("#14532D"));
                StatusBadgeBorder.BorderBrush = new SolidColorBrush(Color.Parse("#22C55E"));
                StatusBadgeDot.Fill = new SolidColorBrush(Color.Parse("#4ADE80"));
                break;

            case AppStatusState.AnalysisCompleted:
                StatusBadgeText.Text = "Analiz Tamamlandı";
                StatusBadgeBorder.Background = new SolidColorBrush(Color.Parse("#1E3A8A"));
                StatusBadgeBorder.BorderBrush = new SolidColorBrush(Color.Parse("#38BDF8"));
                StatusBadgeDot.Fill = new SolidColorBrush(Color.Parse("#38BDF8"));
                break;

            default:
                StatusBadgeText.Text = "Hazır";
                StatusBadgeBorder.Background = new SolidColorBrush(Color.Parse("#1E293B"));
                StatusBadgeBorder.BorderBrush = new SolidColorBrush(Color.Parse("#3B82F6"));
                StatusBadgeDot.Fill = new SolidColorBrush(Color.Parse("#60A5FA"));
                break;
        }
    }

    private void SetStatusMessage(string message, bool isWarning)
    {
        StatusMessageText.Text = message;
        if (isWarning)
        {
            StatusBarBorder.Background = new SolidColorBrush(Color.Parse("#451A03"));
            StatusBarBorder.BorderBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
            StatusMessageText.Foreground = new SolidColorBrush(Color.Parse("#FDE68A"));
        }
        else
        {
            StatusBarBorder.Background = new SolidColorBrush(Color.Parse("#111827"));
            StatusBarBorder.BorderBrush = new SolidColorBrush(Color.Parse("#1F2937"));
            StatusMessageText.Foreground = new SolidColorBrush(Color.Parse("#CBD5E1"));
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _isClosing = true;

        _cameraService.FrameCaptured -= CameraService_FrameCaptured;
        _cameraService.CameraError -= CameraService_CameraError;
        _cameraService.Dispose();
        _faceDetectorService?.Dispose();

        lock (_imageLock)
        {
            _currentAnnotatedMat?.Dispose();
            _currentAnnotatedMat = null;
        }

        (PreviewImage.Source as IDisposable)?.Dispose();
        PreviewImage.Source = null;

        base.OnClosing(e);
    }

    private enum AppStatusState
    {
        Ready,
        CameraActive,
        AnalysisCompleted
    }
}
