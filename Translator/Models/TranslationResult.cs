namespace Translator.Models;

/// <summary>
/// Servisten donen ceviri sonucu ve alternatif ceviriler bu kayitta tutuldu.
/// </summary>
public sealed record TranslationResult(
    TranslationRequest Request,
    string TranslatedText,
    Language? DetectedLanguage,
    double MatchScore,
    IReadOnlyList<TranslationAlternative> Alternatives)
{
    /// <summary>
    /// Otomatik algilamada servisin buldugu dil, aksi durumda secilen kaynak dil donduruldu.
    /// </summary>
    public Language EffectiveSource => Request.Source.IsAutoDetect && DetectedLanguage != null
        ? DetectedLanguage
        : Request.Source;
}

/// <summary>
/// Ceviri hafizasindan gelen alternatif ceviri (sozluk karsiligi) temsil edildi.
/// </summary>
public sealed record TranslationAlternative(string Segment, string Translation, double Match, string Origin);
