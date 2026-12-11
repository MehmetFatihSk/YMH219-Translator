# YMH219-Translator

**Ad Soyad:** Mehmet Fatih Şık  
**Öğrenci No:** 220541021

Nesne Tabanlı Programlama (YMH 219) dersi kapsamında geliştirilen, bir çeviri web servisine (API) bağlanarak kullanıcının girdiği metni başka bir dile çeviren çok dilli sözlük ve çeviri uygulamasıdır. Projenin odağı `HttpClient` ile dış servise istek göndermek, `async` / `await` ile arayüzü dondurmadan çalışmak ve servisten dönen JSON cevabını `System.Text.Json` ile çözümlemektir.

## Kullanılan Teknolojiler

- C# / .NET 8 (`net8.0-windows`)
- Windows Forms (`TextBox`, `ComboBox`, `Button`, `ListView`, `MenuStrip`, `StatusStrip`)
- `HttpClient` ile web API çağrısı
- `async` / `await` ve `CancellationToken` ile asenkron istek, iptal ve zaman aşımı
- `System.Text.Json` (`JsonDocument`) ile JSON cevabının çözümlenmesi ve geçmişin kaydedilmesi
- NuGet: [`System.Speech`](https://www.nuget.org/packages/System.Speech) 8.0.0 — çevrilen metnin sesli okunması

### Kullanılan Çeviri Servisi (API Tercihi)

Uygulamada **ücretsiz ve anahtarsız** [MyMemory Translation API](https://mymemory.translated.net/doc/spec.php) kullanılmıştır.

```
GET https://api.mymemory.translated.net/get?q=Merhaba&langpair=tr|en
```

- API anahtarı gerekmez; bu nedenle kaynak kodda veya repoda herhangi bir anahtar **bulunmaz**.
- İsteğe bağlı olarak günlük kotayı artırmak için e-posta veya MyMemory API anahtarı tanımlanabilir. Bu bilgiler kaynak koda yazılmaz; yalnızca kullanıcının bilgisayarındaki yerel ayar dosyasından okunur:

  `%LOCALAPPDATA%\YMH219-Translator\settings.local.json`

  ```json
  {
    "MyMemoryEmail": "ornek@ornek.com",
    "MyMemoryApiKey": ""
  }
  ```

  Dosya proje klasörünün dışında olduğu için repoya yüklenmez; ayrıca `.gitignore` dosyasında `*.local.json` kalıbı hariç tutulmuştur.

## Proje Yapısı

```
Translator/
  Program.cs                   Uygulama giriş noktası
  MainForm.cs                  Ana pencere: dil seçimi, metin alanları, sözlük ve geçmiş listeleri
  Models/
    Language.cs                Dil kodu ve adı, hazır dil listesi
    TranslationRequest.cs      Çeviri isteği (metin, kaynak dil, hedef dil)
    TranslationResult.cs       Çeviri sonucu ve alternatif çeviriler
    HistoryEntry.cs            Çeviri geçmişi kaydı
  Services/
    ICeviriServisi.cs          Çeviri servisi arayüzü
    CeviriServisi.cs           MyMemory API ile HttpClient üzerinden çeviri, JSON çözümleme, hata yönetimi
    CeviriHatasi.cs            Kullanıcıya gösterilecek mesajı taşıyan özel hata sınıfı
    AppSettings.cs             İsteğe bağlı e-posta / API anahtarının yerel dosyadan okunması
    HistoryStore.cs            Geçmişin JSON dosyasına kaydı ve .txt olarak dışa aktarımı
    SpeechReader.cs            Çevrilen metnin sesli okunması
```

## Nesne Tabanlı Tasarım

- **Servis sınıfında kapsülleme:** Çeviri işlemi `CeviriServisi` sınıfında kapsüllenmiştir. Form; URL oluşturma, HTTP isteği ve JSON çözümleme ayrıntılarını bilmez, yalnızca `TranslateAsync` metodunu çağırır.
- **Arayüz (interface) kullanımı:** Form, servise `ICeviriServisi` arayüzü üzerinden erişir; başka bir çeviri API'si eklemek için yalnızca bu arayüzü uygulayan yeni bir sınıf yazmak yeterlidir.
- **Özel hata sınıfı:** Ağ, zaman aşımı, kota ve girdi hataları `CeviriHatasi` sınıfı ve `CeviriHataTuru` enum'u ile ayrılır; arayüz her tür için anlaşılır bir başlık gösterir.
- **Değiştirilemez modeller:** İstek ve sonuç `record` türleriyle (`TranslationRequest`, `TranslationResult`) taşınır.
- **Tek `HttpClient` nesnesi:** Bağlantıların tekrar kullanılması için uygulama boyunca tek bir `HttpClient` örneği kullanılır.

## Kurulum ve Çalıştırma

1. .NET 8 SDK veya Visual Studio 2022 (".NET masaüstü geliştirme" iş yükü) kurulu olmalıdır.
2. Uygulama internet bağlantısı gerektirir.
3. Depo klonlanır:
   ```
   git clone https://github.com/MehmetFatihSk/YMH219-Translator.git
   ```
4. Visual Studio ile `YMH219-Translator.sln` açılır ve `F5` ile çalıştırılır. NuGet paketi otomatik olarak geri yüklenir.
5. Komut satırından çalıştırmak için:
   ```
   cd YMH219-Translator
   dotnet run --project Translator
   ```

## Kullanım

| İşlem | Yol | Kısayol |
| --- | --- | --- |
| Çevir | Çevir butonu / Çeviri menüsü | Ctrl+Enter |
| İsteği iptal et | İptal butonu | Esc |
| Dilleri yer değiştir | Değiştir butonu / Dil menüsü | Ctrl+D |
| Hazır dil çifti seç | Dil menüsü (Türkçe → İngilizce vb.) | - |
| Çeviriyi sesli oku / durdur | Sesli Oku butonu | - |
| Geçmişi .txt olarak dışa aktar | Dosya menüsü / Dışa Aktar butonu | Ctrl+E |
| Geçmişteki çeviriyi tekrar aç | Geçmiş listesinde çift tıklama | - |

## Temel Özellikler

- Kaynak ve hedef dilin seçilmesi (15 dil) ve kaynak dil için **Otomatik Algıla** seçeneği; algılanan dil durum çubuğunda gösterilir.
- Çeviri isteği asenkron gönderilir; istek sürerken arayüz donmaz, ilerleme çubuğu gösterilir ve istek **İptal** ile durdurulabilir.
- Servisten dönen JSON cevabı çözümlenir; ana çevirinin yanında çeviri hafızasından gelen **alternatif çeviriler** (sözlük karşılıkları) eşleşme oranı ve kaynağıyla listelenir.
- Karakter sayacı (servis sınırı: 500 karakter).
- Hata yönetimi (uygulama hiçbir durumda kapanmaz, hata çeviri alanının üstünde kırmızı bilgi kutusunda gösterilir):
  - İnternet bağlantısı yoksa veya servise ulaşılamıyorsa bağlantı hatası
  - Servis 15 saniye içinde yanıt vermezse zaman aşımı
  - Boş metin, 500 karakterden uzun metin, aynı kaynak/hedef dil gibi girdi hataları istek gönderilmeden yakalanır
  - Servisin günlük ücretsiz kotası dolduğunda veya istek sınırına ulaşıldığında bilgilendirme
  - Servisin İngilizce hata mesajları Türkçe ve anlaşılır mesajlara dönüştürülür
- **İsteğe bağlı geliştirmeler:**
  - Çeviri geçmişinin tutulması ve listelenmesi
  - Geçmişin `%LOCALAPPDATA%\YMH219-Translator\history.json` dosyasına otomatik kaydedilmesi ve `.txt` olarak dışa aktarılması
  - Hazır dil listesi ve sık kullanılan dil çiftleri için menü
  - Çevrilen metnin sesli okunması

### JSON Cevabının Çözümlenmesi

MyMemory servisi hata durumlarında da HTTP 200 döndürür ve hata mesajını `translatedText` alanına yazar. Ayrıca bazı alanların türü cevaptan cevaba değişir (`responseStatus` bazen sayı, bazen metin; `matches` başarılı cevapta dizi, hatalı cevapta boş metin). Bu nedenle cevap doğrudan bir sınıfa dönüştürülmek yerine `JsonDocument` ile alan alan kontrol edilerek okunur ve önce `responseStatus` değeri kontrol edilir. Böylece servis hata mesajı çeviri sonucu olarak gösterilmez.

## Ekran Görüntüleri

**Türkçe → İngilizce çeviri** (alternatif çeviriler ve çeviri geçmişi)

![Çeviri ekranı](docs/screenshots/01-ceviri.png)

**Otomatik dil algılama** (Fransızca metin algılandı ve Türkçeye çevrildi)

![Otomatik dil algılama](docs/screenshots/02-otomatik-algilama.png)

**Çevrimdışı durumda hata mesajı** (servise ulaşılamadığında uygulama kapanmadan kullanıcı bilgilendirilir)

![Çevrimdışı hata mesajı](docs/screenshots/03-cevrimdisi-hata.png)

## Bilinen Sınırlamalar / Geliştirme Notları

- MyMemory ücretsiz sürümünde tek istekte en fazla 500 karakter çevrilebilir ve günlük kullanım kotası bulunur.
- Çeviri kalitesi servise bağlıdır; bazı dil çiftlerinde makine çevirisi kullanılır.
- Sesli okuma, bilgisayarda kurulu masaüstü seslerini kullanır. Hedef dil için ses paketi kurulu değilse metin varsayılan sesle (genellikle İngilizce telaffuzla) okunur ve durum çubuğunda bilgi verilir.
- Otomatik algılama kısa metinlerde yanlış dil tahmin edebilir.
