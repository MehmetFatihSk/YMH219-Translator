using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Translator.Models;

namespace Translator.Services;

/// <summary>
/// Ceviri gecmisinin bellekte tutulmasi, JSON dosyasina kaydedilmesi ve metin olarak disa aktarilmasi saglandi.
/// </summary>
public sealed class HistoryStore
{
    /// <summary>
    /// Dosyanin asiri buyumemesi icin saklanan en fazla kayit sayisi tanimlandi.
    /// </summary>
    public const int MaxEntries = 200;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly List<HistoryEntry> _entries = new();

    public string FilePath { get; }

    /// <summary>
    /// Kayitlar en yeni kayit basta olacak sekilde disariya salt okunur olarak sunuldu.
    /// </summary>
    public IReadOnlyList<HistoryEntry> Entries => _entries;

    public HistoryStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(AppSettings.FolderPath, "history.json");
    }

    /// <summary>
    /// Gecmis dosyasi okundu. Dosya yoksa bos liste ile baslandi; bozuksa yedegi alinip bilgi mesaji donduruldu.
    /// </summary>
    public string? Load()
    {
        _entries.Clear();
        if (!File.Exists(FilePath))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(FilePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            List<HistoryEntry>? loaded = JsonSerializer.Deserialize<List<HistoryEntry>>(json, Options);
            if (loaded != null)
            {
                _entries.AddRange(loaded.Where(e => e != null).Take(MaxEntries));
            }

            return null;
        }
        catch (JsonException)
        {
            string backup = $"{FilePath}.bozuk-{DateTime.Now:yyyyMMdd-HHmmss}.bak";
            File.Copy(FilePath, backup, overwrite: true);
            return "Çeviri geçmişi dosyası bozuk olduğu için okunamadı. Dosyanın yedeği alındı:\n" + backup;
        }
    }

    /// <summary>
    /// Yeni kayit listenin basina eklendi ve sinir asildiginda en eski kayitlar silindi.
    /// </summary>
    public void Add(HistoryEntry entry)
    {
        _entries.Insert(0, entry);
        if (_entries.Count > MaxEntries)
        {
            _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
        }
    }

    public void Clear() => _entries.Clear();

    /// <summary>
    /// Gecmis once gecici dosyaya yazildi, ardindan asil dosyanin yerine tasindi.
    /// </summary>
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(_entries, Options), new UTF8Encoding(false));
        File.Move(tempPath, FilePath, overwrite: true);
    }

    /// <summary>
    /// Gecmis, okunabilir duz metin bicimde secilen dosyaya yazildi.
    /// </summary>
    public void ExportAsText(string path)
    {
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(true));
        writer.WriteLine("YMH219 Çeviri Geçmişi");
        writer.WriteLine($"Oluşturulma: {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
        writer.WriteLine($"Kayıt sayısı: {_entries.Count}");
        writer.WriteLine(new string('=', 60));

        foreach (HistoryEntry entry in _entries)
        {
            writer.WriteLine();
            writer.WriteLine($"[{entry.Time:dd.MM.yyyy HH:mm:ss}] {entry.LanguagePairText}");
            writer.WriteLine("Metin : " + entry.SourceText);
            writer.WriteLine("Çeviri: " + entry.TranslatedText);
        }
    }
}
