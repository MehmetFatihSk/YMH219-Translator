namespace Translator.Models;

/// <summary>
/// Ceviri gecmisindeki tek bir kayit tanimlandi.
/// </summary>
public sealed class HistoryEntry
{
    public DateTime Time { get; set; }
    public string SourceCode { get; set; } = "";
    public string TargetCode { get; set; } = "";
    public string SourceText { get; set; } = "";
    public string TranslatedText { get; set; } = "";

    /// <summary>
    /// Ceviri sonucundan gecmis kaydi olusturuldu.
    /// </summary>
    public static HistoryEntry FromResult(TranslationResult result) => new()
    {
        Time = DateTime.Now,
        SourceCode = result.EffectiveSource.Code,
        TargetCode = result.Request.Target.Code,
        SourceText = result.Request.Text,
        TranslatedText = result.TranslatedText
    };

    public string LanguagePairText =>
        $"{Language.FromCode(SourceCode).Name} → {Language.FromCode(TargetCode).Name}";
}
