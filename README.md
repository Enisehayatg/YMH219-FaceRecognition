# YMH219-FaceRecognition

**OpenCV tabanlı Yüz Tespiti ve Tanıma masaüstü uygulaması.**

YMH219 Nesne Tabanlı Programlama dersi kapsamında **C#** ve **.NET 8** kullanılarak geliştirilen; hem **macOS** (Apple Silicon & Intel) hem de **Windows** platformlarında çalışabilen **Avalonia UI** tabanlı masaüstü uygulamasıdır. Uygulama, **OpenCvSharp4** ve **Haar Cascade** (`haarcascade_frontalface_default.xml`) kullanarak canlı kamera akışından ve seçilen görsel dosyalarından gerçek zamanlı çoklu yüz tespiti gerçekleştirir.

---

## Kullanılan Teknoloji ve NuGet Paketleri

| Bileşen / Paket | Sürüm | Açıklama |
| --- | --- | --- |
| **.NET / C#** | `.NET 8.0` | Hedef çalışma zamanı ve dil altyapısı |
| **Avalonia** | `11.3.12` | Cross-platform XAML tabanlı masaüstü UI çatısı |
| **Avalonia.Desktop** | `11.3.12` | Windows ve macOS masaüstü platform entegrasyonu |
| **Avalonia.Themes.Fluent** | `11.3.12` | Modern Fluent tasarım teması |
| **Avalonia.Fonts.Inter** | `11.3.12` | Varsayılan arayüz yazı tipi |
| **OpenCvSharp4** | `4.13.0.20260627` | OpenCV C# sarmalayıcı (wrapper) kütüphanesi |
| **OpenCvSharp4.runtime.win** | `4.13.0.20260627` | Windows yerel OpenCV çalışma zamanı |
| **OpenCvSharp4.runtime.osx.arm64** | `4.13.0.20260627` | macOS Apple Silicon (ARM64) yerel çalışma zamanı |
| **OpenCvSharp4.runtime.osx.x64** | `4.13.0.20260627` | macOS Intel (x64) yerel çalışma zamanı |

### Proje ve OOP Mimarisi

```text
YMH219-FaceRecognition/
├── YMH219.FaceRecognition.sln
├── screenshots/
│   ├── ss1.png
│   └── ss2.png
└── src/YMH219.FaceRecognition/
    ├── Assets/Cascades/
    │   └── haarcascade_frontalface_default.xml
    ├── Helpers/
    │   └── MatBitmapConverter.cs
    ├── Models/
    │   └── FaceDetectionResult.cs          # DetectedFace & FaceDetectionResult modelleri
    ├── Services/
    │   ├── Interfaces/
    │   │   └── IFaceDetectorService.cs     # Yüz tespiti servis arayüzü
    │   ├── OpenCvFaceDetectorService.cs    # Haar Cascade tabanlı OpenCV tespit ve çizim servisi
    │   └── CameraCaptureService.cs         # VideoCapture tabanlı kamera yakalama servisi
    ├── Views/
    │   ├── MainWindow.axaml
    │   └── MainWindow.axaml.cs
    ├── App.axaml / App.axaml.cs
    ├── Program.cs
    └── YMH219.FaceRecognition.csproj
```

---

## Kurulum ve Çalıştırma Adımları

### Gereksinimler
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (veya uyumlu güncel .NET SDK)
- Görsel işleme için proje içerisindeki `haarcascade_frontalface_default.xml` dosyası derleme sırasında çıktı dizinine (`CopyToOutputDirectory=PreserveNewest`) otomatik olarak kopyalanır; ek yol ayarı gerektirmez.

### Adımlar

1. **Depoyu klonlayın ve proje dizinine geçin:**
   ```bash
   git clone <repo-url>
   cd YMH219-FaceRecognition
   ```

2. **NuGet paketlerini yükleyin:**
   ```bash
   dotnet restore
   ```

3. **Uygulamayı çalıştırın:**
   ```bash
   dotnet run --project src/YMH219.FaceRecognition/YMH219.FaceRecognition.csproj
   ```

---

## Uygulamanın Temel Özellikleri

- **Çift Görüntü Kaynağı Desteği:** Üst araç çubuğundaki **Kamerayı Başlat**, **Kamerayı Durdur**, **Fotoğraf Yükle (.jpg/.png)** ve **Görüntüyü Kaydet** butonları ile hem canlı web kamerasından hem de diskten seçilen görsellerden yüz tespiti yapılabilir.
- **Haar Cascade ile Çoklu Yüz Tespiti:** `CascadeClassifier` (`haarcascade_frontalface_default.xml`) kullanılarak gri tonlama ve histogram eşitleme sonrası görüntüdeki tüm yüzler algılanır.
- **Bounding Box ve Etiket Çizimi:** Tespit edilen her yüzün etrafına yeşil dikdörtgen çerçeve (bounding box) ve üzerine sırayla `Yüz #1`, `Yüz #2`... etiketleri çizilir.
- **Canlı İstatistik Paneli ve Durum Rozeti:** Sağ panelde algılanan toplam yüz sayacı, işlem süresi (`ms`), aktif kaynak/çözünürlük bilgisi, tespit edilen yüzlerin koordinat listesi ve renkli durum rozeti (`Hazır`, `Kamera Aktif`, `Analiz Tamamlandı`) görüntülenir.
- **Görüntü Dışa Aktarma:** Üzerine çerçeve ve etiketler işlenmiş mevcut kare **Görüntüyü Kaydet** butonu ile `.png` veya `.jpg` formatında kaydedilebilir.
- **Kapsamlı Hata Yönetimi:** Kamera erişim izni reddedildiğinde, cihazda kamera bulunamadığında veya bağlantı koptuğunda `try-catch` blokları ile uygulamanın çökmesi engellenir; alt durum çubuğunda uyarı gösterilir ve fotoğraf yükleme modu kesintisiz çalışmaya devam eder.

---

## Ekran Görüntüleri

### Ekran Görüntüsü 1
![YMH219-FaceRecognition Ekran Görüntüsü 1](screenshots/ss1.png)

### Ekran Görüntüsü 2
![YMH219-FaceRecognition Ekran Görüntüsü 2](screenshots/ss2.png)

---

## Bilinen Sınırlamalar / Geliştirme Notları

- **Cross-Platform UI Seçimi:** macOS geliştirme ortamı nedeniyle uygulamanın hem macOS hem de Windows sistemlerde tek kod tabanıyla sorunsuz çalışabilmesi için **Avalonia UI** ve platformlara özel `OpenCvSharp4.runtime.*` paketleri tercih edilmiştir.
- **macOS Kamera İzinleri:** Uygulama `dotnet run` ile terminal üzerinden çalıştırıldığında macOS kamera izni çalıştırılan terminal/IDE uygulamasına (`Terminal`, `iTerm`, `VS Code` vb.) bağlıdır; `CameraCaptureService`, AVFoundation izin diyaloğunun tetiklenebilmesi için `VideoCapture` başlatmasını macOS ana iş parçacığı üzerinde gerçekleştirir. İzin verilmemesi durumunda uygulama çökmeden fotoğraf yükleme moduyla kullanılabilir.
- **Haar Cascade Hassasiyeti:** Klasik Haar Cascade algoritması doğrudan öne bakan yüzlerde yüksek hız ve doğruluk sunar; aşırı yan profillerde veya çok düşük ışık koşullarında tespit başarımı düşebilir.
- **Gelecek Geliştirmeler:** Sonraki aşamalarda `IFaceDetectorService` mimarisi genişletilerek yüz tanıma (kimlik eşleştirme / embedding karşılaştırma) veya DNN/YuNet tabanlı modeller kolayca entegre edilebilir.

---

## Öğrenci Bilgileri

- **Ad Soyad:** Enise Hayat Göğebakan
- **Öğrenci Numarası:** 220541065
- **Ders:** YMH219 - Nesne Tabanlı Programlama
