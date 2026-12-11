using Translator.Models;

namespace Translator.Services;

/// <summary>
/// Ceviri servisleri icin ortak arayuz tanimlandi; form, kullanilan API'yi bilmeden bu arayuzu cagirir.
/// </summary>
public interface ICeviriServisi
{
    /// <summary>
    /// Servisin arayuzde ve README'de gosterilen adi tanimlandi.
    /// </summary>
    string ServiceName { get; }

    /// <summary>
    /// Metin asenkron olarak cevrildi; hata durumunda <see cref="CeviriHatasi"/> firlatildi.
    /// </summary>
    Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken = default);
}
