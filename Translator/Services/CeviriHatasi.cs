namespace Translator.Services;

/// <summary>
/// Ceviri sirasinda olusan hatanin turu siniflandirildi.
/// </summary>
public enum CeviriHataTuru
{
    GecersizGirdi,
    BaglantiYok,
    ZamanAsimi,
    ServisHatasi,
    KotaDoldu,
    GecersizCevap
}

/// <summary>
/// Kullaniciya gosterilebilecek anlasilir mesaji tasiyan ozel hata sinifi olusturuldu.
/// </summary>
public class CeviriHatasi : Exception
{
    public CeviriHataTuru Tur { get; }

    public CeviriHatasi(CeviriHataTuru tur, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Tur = tur;
    }
}
