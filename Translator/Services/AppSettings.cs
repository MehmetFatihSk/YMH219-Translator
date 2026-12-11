using System.Text.Json;

namespace Translator.Services;

/// <summary>
/// Istege bagli servis ayarlari kaynak kod disinda, kullanicinin yerel klasorundeki dosyadan okundu.
/// Boylece API anahtari veya e-posta gibi bilgiler repoya yuklenmedi.
/// </summary>
public sealed class AppSettings
{
    /// <summary>
    /// MyMemory'de gunluk ucretsiz kotayi artirmak icin kullanilabilen e-posta adresi (istege bagli).
    /// </summary>
    public string? MyMemoryEmail { get; set; }

    /// <summary>
    /// MyMemory hesabina ait API anahtari (istege bagli).
    /// </summary>
    public string? MyMemoryApiKey { get; set; }

    public static string FolderPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YMH219-Translator");

    public static string FilePath { get; } = Path.Combine(FolderPath, "settings.local.json");

    /// <summary>
    /// Ayar dosyasi okundu; dosya yoksa veya okunamazsa varsayilan (anahtarsiz) ayarlar kullanildi.
    /// </summary>
    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Bozuk veya erisilemeyen ayar dosyasinda uygulama anahtarsiz modda calistirildi.
        }

        return new AppSettings();
    }
}
