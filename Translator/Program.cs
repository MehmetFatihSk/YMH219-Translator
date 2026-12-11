namespace Translator;

internal static class Program
{
    /// <summary>
    /// Uygulamanin giris noktasi tanimlandi.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        // Yuksek DPI ve varsayilan yazi tipi ayarlari uygulandi.
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
