using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using Translator.Models;

namespace Translator.Services;

/// <summary>
/// MyMemory ceviri API'si ile HttpClient uzerinden ceviri yapan servis sinifi olusturuldu.
/// Istek, cevap ve hata yonetimi bu sinifta kapsullendi.
/// </summary>
public sealed class CeviriServisi : ICeviriServisi
{
    private const string BaseUrl = "https://api.mymemory.translated.net/get";

    /// <summary>
    /// Tek bir istegin en fazla bekleyecegi sure tanimlandi.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Baglanti havuzunun tekrar kullanilmasi icin uygulama boyunca tek bir HttpClient nesnesi kullanildi.
    /// </summary>
    private static readonly HttpClient Http = CreateHttpClient();

    private readonly AppSettings _settings;

    public string ServiceName => "MyMemory (api.mymemory.translated.net)";

    public CeviriServisi(AppSettings settings)
    {
        _settings = settings;
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            // Zaman asimi CancellationToken ile yonetildigi icin HttpClient'in kendi siniri kapatildi.
            Timeout = Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("YMH219-Translator/1.0");
        return client;
    }

    public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request);

        if (!NetworkInterface.GetIsNetworkAvailable())
        {
            throw new CeviriHatasi(CeviriHataTuru.BaglantiYok,
                "İnternet bağlantısı bulunamadı. Bağlantınızı kontrol edip tekrar deneyin.");
        }

        string url = BuildUrl(request);

        // Kullanici iptali ile zaman asimi ayri ayri ayirt edilebilsin diye bagli bir iptal kaynagi olusturuldu.
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(RequestTimeout);

        string body;
        try
        {
            using HttpResponseMessage response = await Http.GetAsync(url, timeoutSource.Token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new CeviriHatasi(CeviriHataTuru.KotaDoldu,
                    "Çeviri servisinin istek sınırına ulaşıldı. Bir süre bekleyip tekrar deneyin.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new CeviriHatasi(CeviriHataTuru.ServisHatasi,
                    $"Çeviri servisi hata döndürdü (HTTP {(int)response.StatusCode}). Daha sonra tekrar deneyin.");
            }

            body = await response.Content.ReadAsStringAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Kullanici iptal ettiginde hata mesaji gosterilmemesi icin iptal istisnasi aynen iletildi.
            throw;
        }
        catch (OperationCanceledException ex)
        {
            throw new CeviriHatasi(CeviriHataTuru.ZamanAsimi,
                $"Çeviri servisi {RequestTimeout.TotalSeconds:0} saniye içinde yanıt vermedi. Bağlantınızı kontrol edip tekrar deneyin.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new CeviriHatasi(CeviriHataTuru.BaglantiYok,
                "Çeviri servisine bağlanılamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.", ex);
        }

        return ParseResponse(request, body);
    }

    /// <summary>
    /// Istek gonderilmeden once kullanici girdisi kontrol edildi.
    /// </summary>
    private static void Validate(TranslationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            throw new CeviriHatasi(CeviriHataTuru.GecersizGirdi, "Çevrilecek metin boş olamaz.");
        }

        if (request.Text.Length > TranslationRequest.MaxLength)
        {
            throw new CeviriHatasi(CeviriHataTuru.GecersizGirdi,
                $"Metin en fazla {TranslationRequest.MaxLength} karakter olabilir (şu an {request.Text.Length}).");
        }

        if (request.Target.IsAutoDetect)
        {
            throw new CeviriHatasi(CeviriHataTuru.GecersizGirdi, "Hedef dil olarak \"Otomatik Algıla\" seçilemez.");
        }

        if (request.Source.Code == request.Target.Code)
        {
            throw new CeviriHatasi(CeviriHataTuru.GecersizGirdi, "Kaynak ve hedef dil birbirinden farklı olmalıdır.");
        }
    }

    /// <summary>
    /// Metin ve dil cifti URL icin kodlanarak istek adresi olusturuldu.
    /// </summary>
    private string BuildUrl(TranslationRequest request)
    {
        string langPair = $"{request.Source.Code}|{request.Target.Code}";
        string url = $"{BaseUrl}?q={Uri.EscapeDataString(request.Text.Trim())}&langpair={Uri.EscapeDataString(langPair)}";

        if (!string.IsNullOrWhiteSpace(_settings.MyMemoryEmail))
        {
            url += "&de=" + Uri.EscapeDataString(_settings.MyMemoryEmail.Trim());
        }

        if (!string.IsNullOrWhiteSpace(_settings.MyMemoryApiKey))
        {
            url += "&key=" + Uri.EscapeDataString(_settings.MyMemoryApiKey.Trim());
        }

        return url;
    }

    /// <summary>
    /// Servisten donen JSON cevabi cozumlendi.
    /// Servis hatalarda da HTTP 200 dondurdugu ve bazi alanlarin turu (sayi / metin) degiskenlik gosterdigi icin
    /// cevap JsonDocument ile alan alan kontrol edilerek okundu.
    /// </summary>
    private static TranslationResult ParseResponse(TranslationRequest request, string body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            throw new CeviriHatasi(CeviriHataTuru.GecersizCevap, "Çeviri servisinden beklenmeyen bir cevap alındı.", ex);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new CeviriHatasi(CeviriHataTuru.GecersizCevap, "Çeviri servisinden beklenmeyen bir cevap alındı.");
            }

            int status = (int)ReadNumber(root, "responseStatus", 0);
            string details = ReadString(root, "responseDetails");

            if (root.TryGetProperty("quotaFinished", out JsonElement quota) && quota.ValueKind == JsonValueKind.True)
            {
                throw new CeviriHatasi(CeviriHataTuru.KotaDoldu,
                    "Çeviri servisinin günlük ücretsiz kullanım sınırı doldu. Yarın tekrar deneyin.");
            }

            if (status != 200)
            {
                throw TranslateServiceError(status, details);
            }

            if (!root.TryGetProperty("responseData", out JsonElement data) || data.ValueKind != JsonValueKind.Object)
            {
                throw new CeviriHatasi(CeviriHataTuru.GecersizCevap, "Çeviri servisinin cevabında çeviri bilgisi bulunamadı.");
            }

            string translated = WebUtility.HtmlDecode(ReadString(data, "translatedText")).Trim();
            if (translated.Length == 0)
            {
                throw new CeviriHatasi(CeviriHataTuru.GecersizCevap, "Çeviri servisi boş bir sonuç döndürdü.");
            }

            string detectedCode = ReadString(data, "detectedLanguage");
            Language? detected = detectedCode.Length > 0 ? Language.FromCode(detectedCode) : null;
            double match = ReadNumber(data, "match", 0);

            return new TranslationResult(request, translated, detected, match, ReadAlternatives(root, translated));
        }
    }

    /// <summary>
    /// Ceviri hafizasindaki diger eslesmeler, ana ceviriden farkli olanlar alinarak listelendi.
    /// </summary>
    private static List<TranslationAlternative> ReadAlternatives(JsonElement root, string mainTranslation)
    {
        var list = new List<TranslationAlternative>();

        // Hata durumunda "matches" alani dizi yerine bos metin olarak geldigi icin tur kontrolu yapildi.
        if (!root.TryGetProperty("matches", out JsonElement matches) || matches.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        var seen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (JsonElement item in matches.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string translation = WebUtility.HtmlDecode(ReadString(item, "translation")).Trim();
            if (translation.Length == 0 || !seen.Add(translation))
            {
                continue;
            }

            string createdBy = ReadString(item, "created-by");
            string origin = createdBy switch
            {
                "" => "Bilinmiyor",
                "MT!" => "Makine çevirisi",
                _ => createdBy
            };

            list.Add(new TranslationAlternative(
                WebUtility.HtmlDecode(ReadString(item, "segment")),
                translation,
                ReadNumber(item, "match", 0),
                origin));
        }

        // Ana ceviri listenin basinda kalacak sekilde siralama yapildi.
        return list
            .OrderByDescending(a => string.Equals(a.Translation, mainTranslation, StringComparison.CurrentCultureIgnoreCase))
            .ThenByDescending(a => a.Match)
            .ToList();
    }

    /// <summary>
    /// Servisin ingilizce hata metinleri kullanicinin anlayacagi Turkce mesajlara donusturuldu.
    /// </summary>
    private static CeviriHatasi TranslateServiceError(int status, string details)
    {
        string upper = details.ToUpperInvariant();

        if (upper.Contains("DISTINCT LANGUAGES"))
        {
            return new CeviriHatasi(CeviriHataTuru.GecersizGirdi, "Kaynak ve hedef dil birbirinden farklı olmalıdır.");
        }

        if (upper.Contains("LENGTH LIMIT"))
        {
            return new CeviriHatasi(CeviriHataTuru.GecersizGirdi,
                $"Metin çok uzun; servis tek seferde en fazla {TranslationRequest.MaxLength} karakter kabul ediyor.");
        }

        if (upper.Contains("INVALID") && upper.Contains("LANGUAGE"))
        {
            return new CeviriHatasi(CeviriHataTuru.GecersizGirdi, "Seçilen dil çifti çeviri servisi tarafından desteklenmiyor.");
        }

        if (upper.Contains("NO QUERY"))
        {
            return new CeviriHatasi(CeviriHataTuru.GecersizGirdi, "Çevrilecek metin boş olamaz.");
        }

        if (status == 429 || upper.Contains("QUOTA") || upper.Contains("FREE TRANSLATIONS"))
        {
            return new CeviriHatasi(CeviriHataTuru.KotaDoldu,
                "Çeviri servisinin günlük ücretsiz kullanım sınırı doldu. Yarın tekrar deneyin.");
        }

        string suffix = details.Length > 0 ? $"\nServis mesajı: {details}" : "";
        return new CeviriHatasi(CeviriHataTuru.ServisHatasi, $"Çeviri servisi isteği işleyemedi (durum {status}).{suffix}");
    }

    private static string ReadString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? "";
        }

        return "";
    }

    /// <summary>
    /// Sayi olarak veya metin icinde sayi olarak gelebilen alanlar ortak bir yardimci metotla okundu.
    /// </summary>
    private static double ReadNumber(JsonElement element, string name, double defaultValue)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
        {
            return defaultValue;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.String when double.TryParse(value.GetString(),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double parsed) => parsed,
            _ => defaultValue
        };
    }
}
