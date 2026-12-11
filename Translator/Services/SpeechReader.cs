using System.Globalization;
using System.Speech.Synthesis;

namespace Translator.Services;

/// <summary>
/// Cevrilen metnin sistemde kurulu seslerle okunmasi bu sinifta kapsullendi.
/// </summary>
public sealed class SpeechReader : IDisposable
{
    private readonly SpeechSynthesizer _synthesizer = new();

    public bool IsSpeaking => _synthesizer.State == SynthesizerState.Speaking;

    /// <summary>
    /// Okuma bittiginde veya durduruldugunda arayuzun bilgilendirilmesi icin olay tanimlandi.
    /// </summary>
    public event EventHandler? SpeakCompleted;

    public SpeechReader()
    {
        _synthesizer.SetOutputToDefaultAudioDevice();
        _synthesizer.SpeakCompleted += (_, _) => SpeakCompleted?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Metin, hedef dile uygun bir ses varsa o sesle okundu.
    /// Uygun ses bulunamazsa varsayilan sesle okunup false donduruldu.
    /// </summary>
    public bool Speak(string text, string languageCode)
    {
        Stop();

        bool voiceFound = TrySelectVoice(languageCode);
        _synthesizer.SpeakAsync(text);
        return voiceFound;
    }

    public void Stop()
    {
        if (_synthesizer.State != SynthesizerState.Ready)
        {
            _synthesizer.SpeakAsyncCancelAll();
        }
    }

    private bool TrySelectVoice(string languageCode)
    {
        string twoLetter = languageCode.Split('-')[0];

        foreach (InstalledVoice voice in _synthesizer.GetInstalledVoices())
        {
            CultureInfo culture = voice.VoiceInfo.Culture;
            if (voice.Enabled && string.Equals(culture.TwoLetterISOLanguageName, twoLetter, StringComparison.OrdinalIgnoreCase))
            {
                _synthesizer.SelectVoice(voice.VoiceInfo.Name);
                return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        Stop();
        _synthesizer.Dispose();
    }
}
