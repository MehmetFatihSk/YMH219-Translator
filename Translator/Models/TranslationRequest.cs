namespace Translator.Models;

/// <summary>
/// Kullanicinin ceviri istegi (metin, kaynak dil, hedef dil) tek bir nesnede toplandi.
/// </summary>
public sealed record TranslationRequest(string Text, Language Source, Language Target)
{
    /// <summary>
    /// Ucretsiz servisin tek istekte kabul ettigi en fazla karakter sayisi tanimlandi.
    /// </summary>
    public const int MaxLength = 500;
}
