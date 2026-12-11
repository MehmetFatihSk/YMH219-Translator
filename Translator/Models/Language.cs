namespace Translator.Models;

/// <summary>
/// Ceviri servisine gonderilen dil kodu ve arayuzde gosterilen dil adi bir arada tutuldu.
/// </summary>
public sealed class Language
{
    /// <summary>
    /// Kaynak dilin servis tarafindan algilanmasi icin kullanilan ozel kod tanimlandi.
    /// </summary>
    public const string AutoDetectCode = "autodetect";

    public string Code { get; }
    public string Name { get; }

    public bool IsAutoDetect => Code == AutoDetectCode;

    public Language(string code, string name)
    {
        Code = code;
        Name = name;
    }

    public static Language AutoDetect { get; } = new(AutoDetectCode, "Otomatik Algıla");

    /// <summary>
    /// Arayuzde secilebilen hazir dil listesi olusturuldu.
    /// </summary>
    public static IReadOnlyList<Language> All { get; } = new List<Language>
    {
        new("tr", "Türkçe"),
        new("en", "İngilizce"),
        new("de", "Almanca"),
        new("fr", "Fransızca"),
        new("es", "İspanyolca"),
        new("it", "İtalyanca"),
        new("pt", "Portekizce"),
        new("nl", "Felemenkçe"),
        new("ru", "Rusça"),
        new("ar", "Arapça"),
        new("fa", "Farsça"),
        new("el", "Yunanca"),
        new("ja", "Japonca"),
        new("ko", "Korece"),
        new("zh-CN", "Çince (Basitleştirilmiş)")
    };

    /// <summary>
    /// Servisten gelen dil kodu listedeki dile cevrildi; listede yoksa kodun kendisi ad olarak kullanildi.
    /// </summary>
    public static Language FromCode(string code)
    {
        if (string.Equals(code, AutoDetectCode, StringComparison.OrdinalIgnoreCase))
        {
            return AutoDetect;
        }

        return All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase))
            ?? All.FirstOrDefault(l => code.StartsWith(l.Code + "-", StringComparison.OrdinalIgnoreCase))
            ?? new Language(code, code.ToUpperInvariant());
    }

    public override string ToString() => Name;
}
