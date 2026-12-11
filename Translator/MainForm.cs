using Translator.Models;
using Translator.Services;

namespace Translator;

/// <summary>
/// Ceviri uygulamasinin ana penceresi olusturuldu.
/// </summary>
public class MainForm : Form
{
    // Arayuzde kullanilan renkler tek yerde toplandi.
    private static readonly Color PageBackColor = Color.FromArgb(243, 245, 248);
    private static readonly Color BorderColor = Color.FromArgb(220, 224, 230);
    private static readonly Color HoverBackColor = Color.FromArgb(241, 243, 246);
    private static readonly Color AccentColor = Color.FromArgb(37, 99, 235);
    private static readonly Color AccentHoverColor = Color.FromArgb(29, 78, 216);
    private static readonly Color TextColor = Color.FromArgb(31, 41, 55);
    private static readonly Color TitleColor = Color.FromArgb(55, 65, 81);
    private static readonly Color HintColor = Color.FromArgb(140, 148, 160);
    private static readonly Color ErrorBackColor = Color.FromArgb(253, 238, 236);
    private static readonly Color ErrorForeColor = Color.FromArgb(176, 32, 24);
    private static readonly Color CounterNormalColor = HintColor;
    private static readonly Pen BorderPen = new(BorderColor);

    private readonly ICeviriServisi _service = new CeviriServisi(AppSettings.Load());
    private readonly HistoryStore _history = new();
    private SpeechReader? _speechReader;

    /// <summary>
    /// Devam eden istegin iptal edilebilmesi icin iptal kaynagi saklandi.
    /// </summary>
    private CancellationTokenSource? _requestCancellation;
    private TranslationResult? _lastResult;

    // Menu
    private readonly MenuStrip _menu = new();

    // Dil secimi ve islem butonlari
    private readonly ComboBox _sourceLanguageBox = new();
    private readonly ComboBox _targetLanguageBox = new();
    private readonly Button _swapButton = new();
    private readonly Button _translateButton = new();
    private readonly Button _cancelButton = new();

    // Metin alanlari
    private readonly TextBox _sourceTextBox = new();
    private readonly Label _counterLabel = new();
    private readonly Button _clearButton = new();
    private readonly TextBox _resultTextBox = new();
    private readonly Label _errorLabel = new();
    private readonly Button _copyButton = new();
    private readonly Button _speakButton = new();

    // Sozluk ve gecmis listeleri
    private readonly ListView _alternativesList = new();
    private readonly ListView _historyList = new();
    private readonly Button _exportHistoryButton = new();
    private readonly Button _clearHistoryButton = new();

    // Durum cubugu
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusLabel = new();
    private readonly ToolStripStatusLabel _detectedLabel = new();
    private readonly ToolStripProgressBar _progressBar = new();

    public MainForm()
    {
        BuildLayout();
        RegisterEvents();
        LoadHistory();
        SetStatus($"Hazır. Servis: {_service.ServiceName}");
    }

    #region Arayuz olusturma

    /// <summary>
    /// Form uzerindeki kontroller olusturuldu ve yerlestirildi.
    /// </summary>
    private void BuildLayout()
    {
        Text = "YMH219 - Çok Dilli Sözlük ve Çeviri";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1100, 720);
        MinimumSize = new Size(900, 580);
        Font = new Font("Segoe UI", 9.5f);
        BackColor = PageBackColor;
        KeyPreview = true;

        BuildMenu();
        BuildStatusStrip();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(10, 8, 10, 8)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
        root.Controls.Add(BuildTextArea(), 0, 0);
        root.Controls.Add(BuildListArea(), 0, 1);

        Controls.Add(root);
        Controls.Add(BuildLanguageBar());
        Controls.Add(_statusStrip);
        Controls.Add(_menu);
        MainMenuStrip = _menu;
    }

    private void BuildMenu()
    {
        _menu.BackColor = Color.White;

        var fileMenu = new ToolStripMenuItem("&Dosya");
        fileMenu.DropDownItems.Add(new ToolStripMenuItem("Geçmişi .txt Olarak Dışa Aktar...", null, (_, _) => ExportHistory())
        {
            ShortcutKeys = Keys.Control | Keys.E
        });
        fileMenu.DropDownItems.Add(new ToolStripMenuItem("Geçmişi Temizle", null, (_, _) => ClearHistory()));
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(new ToolStripMenuItem("Çıkış", null, (_, _) => Close()));

        // Sik kullanilan dil ciftleri icin hazir menu olusturuldu.
        var languageMenu = new ToolStripMenuItem("D&il");
        AddPresetMenuItem(languageMenu, "tr", "en");
        AddPresetMenuItem(languageMenu, "en", "tr");
        AddPresetMenuItem(languageMenu, "tr", "de");
        AddPresetMenuItem(languageMenu, "de", "tr");
        AddPresetMenuItem(languageMenu, "tr", "fr");
        AddPresetMenuItem(languageMenu, "fr", "tr");
        AddPresetMenuItem(languageMenu, Language.AutoDetectCode, "tr");
        languageMenu.DropDownItems.Add(new ToolStripSeparator());
        languageMenu.DropDownItems.Add(new ToolStripMenuItem("Dilleri Yer Değiştir", null, (_, _) => SwapLanguages())
        {
            ShortcutKeys = Keys.Control | Keys.D
        });

        var translateMenu = new ToolStripMenuItem("Çe&viri");
        translateMenu.DropDownItems.Add(new ToolStripMenuItem("Çevir", null, async (_, _) => await TranslateAsync())
        {
            ShortcutKeyDisplayString = "Ctrl+Enter"
        });
        translateMenu.DropDownItems.Add(new ToolStripMenuItem("İsteği İptal Et", null, (_, _) => CancelRequest())
        {
            ShortcutKeyDisplayString = "Esc"
        });
        translateMenu.DropDownItems.Add(new ToolStripMenuItem("Çeviriyi Sesli Oku", null, (_, _) => ToggleSpeech()));

        var helpMenu = new ToolStripMenuItem("&Yardım");
        helpMenu.DropDownItems.Add(new ToolStripMenuItem("Servis Hakkında", null, (_, _) => ShowAbout()));

        _menu.Items.AddRange(new ToolStripItem[] { fileMenu, languageMenu, translateMenu, helpMenu });
    }

    private void AddPresetMenuItem(ToolStripMenuItem parent, string sourceCode, string targetCode)
    {
        Language source = Language.FromCode(sourceCode);
        Language target = Language.FromCode(targetCode);
        parent.DropDownItems.Add(new ToolStripMenuItem($"{source.Name} → {target.Name}", null,
            (_, _) => SelectLanguages(sourceCode, targetCode)));
    }

    private void BuildStatusStrip()
    {
        _statusStrip.BackColor = Color.White;
        _statusStrip.SizingGrip = false;
        _statusLabel.Spring = true;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _detectedLabel.ForeColor = AccentColor;
        _progressBar.Style = ProgressBarStyle.Marquee;
        _progressBar.MarqueeAnimationSpeed = 30;
        _progressBar.Size = new Size(140, 14);
        _progressBar.Visible = false;
        _statusStrip.Items.AddRange(new ToolStripItem[] { _statusLabel, _detectedLabel, _progressBar });
    }

    /// <summary>
    /// Dil secimi ve islem butonlari pencerenin ustunde beyaz bir serit icinde toplandi.
    /// </summary>
    private Control BuildLanguageBar()
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 58,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = Color.White,
            Padding = new Padding(14, 12, 14, 10)
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.Paint += (_, e) => e.Graphics.DrawLine(BorderPen, 0, bar.Height - 1, bar.Width, bar.Height - 1);

        ConfigureLanguageBox(_sourceLanguageBox, "Kaynak dil", includeAutoDetect: true);
        ConfigureLanguageBox(_targetLanguageBox, "Hedef dil", includeAutoDetect: false);
        SelectLanguages("tr", "en");

        _swapButton.Text = "Değiştir";
        _swapButton.AccessibleName = "Dilleri değiştir";
        _swapButton.Size = new Size(84, 30);
        _swapButton.Margin = new Padding(8, 0, 8, 0);
        StyleSecondaryButton(_swapButton);

        _translateButton.Text = "Çevir";
        _translateButton.AccessibleName = "Çevir";
        _translateButton.Size = new Size(120, 32);
        _translateButton.Margin = new Padding(8, 0, 0, 0);
        _translateButton.Font = new Font(Font, FontStyle.Bold);
        _translateButton.BackColor = AccentColor;
        _translateButton.ForeColor = Color.White;
        _translateButton.FlatStyle = FlatStyle.Flat;
        _translateButton.FlatAppearance.BorderSize = 0;
        _translateButton.FlatAppearance.MouseOverBackColor = AccentHoverColor;
        _translateButton.Cursor = Cursors.Hand;

        _cancelButton.Text = "İptal";
        _cancelButton.AccessibleName = "İptal";
        _cancelButton.Size = new Size(80, 32);
        _cancelButton.Enabled = false;
        StyleSecondaryButton(_cancelButton);

        bar.Controls.Add(_sourceLanguageBox, 0, 0);
        bar.Controls.Add(_swapButton, 1, 0);
        bar.Controls.Add(_targetLanguageBox, 2, 0);
        bar.Controls.Add(_cancelButton, 4, 0);
        bar.Controls.Add(_translateButton, 5, 0);
        return bar;
    }

    private static void ConfigureLanguageBox(ComboBox box, string accessibleName, bool includeAutoDetect)
    {
        box.DropDownStyle = ComboBoxStyle.DropDownList;
        box.Width = 210;
        box.Font = new Font("Segoe UI", 10.5f);
        box.AccessibleName = accessibleName;
        box.Margin = new Padding(0, 2, 0, 0);
        if (includeAutoDetect)
        {
            box.Items.Add(Language.AutoDetect);
        }

        foreach (Language language in Language.All)
        {
            box.Items.Add(language);
        }
    }

    private Control BuildTextArea()
    {
        var table = CreateTwoColumnTable(50, 50);

        // Kaynak metin bolumu
        ConfigureTextBox(_sourceTextBox, "Çevrilecek metin");
        _sourceTextBox.PlaceholderText = "Çevrilecek metni buraya yazın (Ctrl+Enter ile çevirin)";

        var sourceFooter = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Color.White };
        _counterLabel.AutoSize = true;
        _counterLabel.ForeColor = CounterNormalColor;
        _counterLabel.Location = new Point(0, 10);
        _clearButton.Text = "Temizle";
        _clearButton.AccessibleName = "Temizle";
        _clearButton.Size = new Size(84, 30);
        _clearButton.Dock = DockStyle.Right;
        StyleSecondaryButton(_clearButton);
        sourceFooter.Controls.Add(_counterLabel);
        sourceFooter.Controls.Add(_clearButton);

        // Ceviri sonucu bolumu
        ConfigureTextBox(_resultTextBox, "Çeviri sonucu");
        _resultTextBox.ReadOnly = true;

        _errorLabel.Dock = DockStyle.Top;
        _errorLabel.AutoSize = false;
        _errorLabel.Height = 52;
        _errorLabel.Padding = new Padding(10, 4, 8, 4);
        _errorLabel.BackColor = ErrorBackColor;
        _errorLabel.ForeColor = ErrorForeColor;
        _errorLabel.TextAlign = ContentAlignment.MiddleLeft;
        _errorLabel.Visible = false;
        _errorLabel.Paint += (_, e) =>
        {
            using var accent = new SolidBrush(ErrorForeColor);
            e.Graphics.FillRectangle(accent, 0, 0, 3, _errorLabel.Height);
        };

        var resultFooter = CreateButtonFooter(_copyButton, _speakButton);
        _copyButton.Text = "Kopyala";
        _copyButton.AccessibleName = "Kopyala";
        _copyButton.Size = new Size(84, 30);
        _speakButton.Text = "Sesli Oku";
        _speakButton.AccessibleName = "Sesli oku";
        _speakButton.Size = new Size(96, 30);

        table.Controls.Add(CreateCard("Çevrilecek metin", null, _sourceTextBox, sourceFooter), 0, 0);
        table.Controls.Add(CreateCard("Çeviri", null, _resultTextBox, resultFooter, _errorLabel), 1, 0);
        return table;
    }

    private Control BuildListArea()
    {
        var table = CreateTwoColumnTable(42, 58);

        ConfigureListView(_alternativesList, "Alternatif çeviriler");
        _alternativesList.Columns.Add("Çeviri", 200);
        _alternativesList.Columns.Add("Eşleşme", 70, HorizontalAlignment.Right);
        _alternativesList.Columns.Add("Kaynak", 110);

        ConfigureListView(_historyList, "Çeviri geçmişi");
        _historyList.Columns.Add("Zaman", 120);
        _historyList.Columns.Add("Diller", 150);
        _historyList.Columns.Add("Metin", 150);
        _historyList.Columns.Add("Çeviri", 150);

        _clearHistoryButton.Text = "Geçmişi Temizle";
        _clearHistoryButton.AccessibleName = "Geçmişi temizle";
        _clearHistoryButton.Size = new Size(124, 30);
        _exportHistoryButton.Text = "Dışa Aktar (.txt)";
        _exportHistoryButton.AccessibleName = "Geçmişi dışa aktar";
        _exportHistoryButton.Size = new Size(124, 30);
        var historyFooter = CreateButtonFooter(_clearHistoryButton, _exportHistoryButton);

        table.Controls.Add(CreateCard("Sözlük - alternatif çeviriler", "Çift tıklayarak kopyalayın", _alternativesList, null), 0, 0);
        table.Controls.Add(CreateCard("Çeviri geçmişi", "Çift tıklayarak tekrar açın", _historyList, historyFooter), 1, 0);
        return table;
    }

    private static TableLayoutPanel CreateTwoColumnTable(float leftPercent, float rightPercent)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, leftPercent));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, rightPercent));
        return table;
    }

    /// <summary>
    /// Baslik, icerik ve alt kisimdan olusan, ince kenarlikli beyaz bolum (kart) olusturuldu.
    /// </summary>
    private static Panel CreateCard(string title, string? hint, Control content, Control? footer, Control? banner = null)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(14, 8, 14, 10),
            Margin = new Padding(4)
        };
        card.Paint += (_, e) => e.Graphics.DrawRectangle(BorderPen, 0, 0, card.Width - 1, card.Height - 1);

        var header = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.White };
        var titleLabel = new Label
        {
            Text = title,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10f),
            ForeColor = TitleColor,
            Location = new Point(0, 4)
        };
        header.Controls.Add(titleLabel);

        if (hint != null)
        {
            var hintLabel = new Label
            {
                Text = hint,
                AutoSize = true,
                Dock = DockStyle.Right,
                ForeColor = HintColor,
                Padding = new Padding(0, 7, 0, 0)
            };
            header.Controls.Add(hintLabel);
        }

        content.Dock = DockStyle.Fill;
        card.Controls.Add(content);
        if (banner != null)
        {
            card.Controls.Add(banner);
        }

        if (footer != null)
        {
            card.Controls.Add(footer);
        }

        card.Controls.Add(header);
        return card;
    }

    private static FlowLayoutPanel CreateButtonFooter(params Button[] buttons)
    {
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 38,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = Color.White,
            Padding = new Padding(0, 6, 0, 0)
        };

        foreach (Button button in buttons)
        {
            StyleSecondaryButton(button);
            button.Margin = new Padding(6, 0, 0, 0);
            footer.Controls.Add(button);
        }

        return footer;
    }

    private static void ConfigureTextBox(TextBox box, string accessibleName)
    {
        box.Multiline = true;
        box.ScrollBars = ScrollBars.None;
        box.BorderStyle = BorderStyle.None;
        box.BackColor = Color.White;
        box.ForeColor = TextColor;
        box.Font = new Font("Segoe UI", 12f);
        box.AccessibleName = accessibleName;
        box.TextChanged += (_, _) => UpdateScrollBar(box);
        box.Resize += (_, _) => UpdateScrollBar(box);
    }

    /// <summary>
    /// Dikey kaydirma cubugu yalnizca metin kutuya sigmadiginda gosterildi.
    /// </summary>
    private static void UpdateScrollBar(TextBox box)
    {
        Size proposed = new(Math.Max(1, box.ClientSize.Width - SystemInformation.VerticalScrollBarWidth), int.MaxValue);
        int textHeight = TextRenderer.MeasureText(box.Text + " ", box.Font, proposed,
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
        ScrollBars needed = textHeight > box.ClientSize.Height ? ScrollBars.Vertical : ScrollBars.None;
        if (box.ScrollBars != needed)
        {
            box.ScrollBars = needed;
        }
    }

    private static void ConfigureListView(ListView list, string accessibleName)
    {
        list.View = View.Details;
        list.FullRowSelect = true;
        list.MultiSelect = false;
        list.HideSelection = false;
        list.BorderStyle = BorderStyle.None;
        list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        list.ForeColor = TextColor;
        list.AccessibleName = accessibleName;
    }

    /// <summary>
    /// Ikincil butonlara beyaz zeminli, ince kenarlikli ortak gorunum verildi.
    /// </summary>
    private static void StyleSecondaryButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = Color.White;
        button.ForeColor = TextColor;
        button.FlatAppearance.BorderColor = BorderColor;
        button.FlatAppearance.MouseOverBackColor = HoverBackColor;
        button.Cursor = Cursors.Hand;
    }

    #endregion

    #region Olaylar

    private void RegisterEvents()
    {
        _translateButton.Click += async (_, _) => await TranslateAsync();
        _cancelButton.Click += (_, _) => CancelRequest();
        _swapButton.Click += (_, _) => SwapLanguages();
        _clearButton.Click += (_, _) => ClearTexts();
        _copyButton.Click += (_, _) => CopyResult();
        _speakButton.Click += (_, _) => ToggleSpeech();
        _exportHistoryButton.Click += (_, _) => ExportHistory();
        _clearHistoryButton.Click += (_, _) => ClearHistory();

        _sourceTextBox.TextChanged += (_, _) => UpdateCounter();
        _alternativesList.DoubleClick += (_, _) => CopySelectedAlternative();
        _historyList.DoubleClick += (_, _) => OpenSelectedHistoryEntry();
        _historyList.Resize += (_, _) => FitHistoryColumns();
        _alternativesList.Resize += (_, _) => FitAlternativeColumns();

        KeyDown += OnFormKeyDown;
        FormClosing += (_, _) => OnClosing();
        UpdateCounter();
    }

    private async void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            await TranslateAsync();
        }
        else if (e.KeyCode == Keys.Escape && _requestCancellation != null)
        {
            e.SuppressKeyPress = true;
            CancelRequest();
        }
    }

    private void OnClosing()
    {
        _requestCancellation?.Cancel();
        _speechReader?.Dispose();
    }

    #endregion

    #region Ceviri islemleri

    /// <summary>
    /// Ceviri istegi asenkron olarak gonderildi; istek surerken arayuz kullanilabilir durumda birakildi.
    /// </summary>
    private async Task TranslateAsync()
    {
        if (_requestCancellation != null)
        {
            return;
        }

        if (_sourceLanguageBox.SelectedItem is not Language source || _targetLanguageBox.SelectedItem is not Language target)
        {
            ShowError("Girdi hatası", "Kaynak ve hedef dil seçilmelidir.");
            return;
        }

        var request = new TranslationRequest(_sourceTextBox.Text, source, target);

        _requestCancellation = new CancellationTokenSource();
        SetBusy(true);
        HideError();
        SetStatus($"Çevriliyor: {source.Name} → {target.Name} ...");

        try
        {
            TranslationResult result = await _service.TranslateAsync(request, _requestCancellation.Token);
            ShowResult(result);
            AddToHistory(result);
        }
        catch (OperationCanceledException)
        {
            SetStatus("Çeviri isteği kullanıcı tarafından iptal edildi.");
        }
        catch (CeviriHatasi ex)
        {
            ShowError(GetErrorTitle(ex.Tur), ex.Message);
        }
        catch (Exception ex)
        {
            // Beklenmeyen hatalarda da uygulamanin kapanmasi engellendi.
            ShowError("Beklenmeyen hata", ex.Message);
        }
        finally
        {
            _requestCancellation.Dispose();
            _requestCancellation = null;
            SetBusy(false);
        }
    }

    private void CancelRequest()
    {
        _requestCancellation?.Cancel();
    }

    private void ShowResult(TranslationResult result)
    {
        _lastResult = result;
        _resultTextBox.Text = result.TranslatedText;

        _alternativesList.BeginUpdate();
        _alternativesList.Items.Clear();
        foreach (TranslationAlternative alternative in result.Alternatives)
        {
            var item = new ListViewItem(alternative.Translation) { ToolTipText = alternative.Segment, Tag = alternative };
            item.SubItems.Add($"%{alternative.Match * 100:0}");
            item.SubItems.Add(alternative.Origin);
            _alternativesList.Items.Add(item);
        }
        _alternativesList.EndUpdate();
        FitAlternativeColumns();

        _detectedLabel.Text = result.Request.Source.IsAutoDetect && result.DetectedLanguage != null
            ? $"Algılanan dil: {result.DetectedLanguage.Name}"
            : "";

        SetStatus($"Çeviri tamamlandı: {result.EffectiveSource.Name} → {result.Request.Target.Name} " +
                  $"(eşleşme %{result.MatchScore * 100:0}, {result.Alternatives.Count} alternatif).");
    }

    private void AddToHistory(TranslationResult result)
    {
        _history.Add(HistoryEntry.FromResult(result));
        RefreshHistoryList();

        try
        {
            _history.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("Çeviri yapıldı ancak geçmiş dosyaya kaydedilemedi: " + ex.Message, isError: true);
        }
    }

    private static string GetErrorTitle(CeviriHataTuru tur) => tur switch
    {
        CeviriHataTuru.GecersizGirdi => "Girdi hatası",
        CeviriHataTuru.BaglantiYok => "Bağlantı hatası",
        CeviriHataTuru.ZamanAsimi => "Zaman aşımı",
        CeviriHataTuru.KotaDoldu => "Kullanım sınırı",
        CeviriHataTuru.GecersizCevap => "Servis cevabı okunamadı",
        _ => "Servis hatası"
    };

    #endregion

    #region Dil secimi

    private void SelectLanguages(string sourceCode, string targetCode)
    {
        SelectLanguage(_sourceLanguageBox, sourceCode);
        SelectLanguage(_targetLanguageBox, targetCode);
    }

    private static void SelectLanguage(ComboBox box, string code)
    {
        foreach (object item in box.Items)
        {
            if (item is Language language && string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedItem = item;
                return;
            }
        }
    }

    /// <summary>
    /// Kaynak ve hedef diller yer degistirildi; varsa ceviri sonucu kaynak metin alanina tasindi.
    /// </summary>
    private void SwapLanguages()
    {
        if (_sourceLanguageBox.SelectedItem is not Language source || _targetLanguageBox.SelectedItem is not Language target)
        {
            return;
        }

        if (source.IsAutoDetect)
        {
            if (_lastResult?.DetectedLanguage == null)
            {
                SetStatus("\"Otomatik Algıla\" hedef dil olamayacağı için önce bir çeviri yapılmalı veya kaynak dil seçilmelidir.", isError: true);
                return;
            }

            source = _lastResult.DetectedLanguage;
        }

        SelectLanguages(target.Code, source.Code);

        if (_resultTextBox.TextLength > 0)
        {
            _sourceTextBox.Text = _resultTextBox.Text;
            _resultTextBox.Clear();
            _alternativesList.Items.Clear();
            _detectedLabel.Text = "";
        }

        SetStatus($"Diller değiştirildi: {target.Name} → {source.Name}");
    }

    #endregion

    #region Yardimci islemler

    private void ClearTexts()
    {
        _sourceTextBox.Clear();
        _resultTextBox.Clear();
        _alternativesList.Items.Clear();
        _detectedLabel.Text = "";
        _lastResult = null;
        HideError();
        _sourceTextBox.Focus();
        SetStatus("Metin alanları temizlendi.");
    }

    private void CopyResult()
    {
        if (_resultTextBox.TextLength == 0)
        {
            SetStatus("Kopyalanacak bir çeviri bulunmuyor.", isError: true);
            return;
        }

        Clipboard.SetText(_resultTextBox.Text);
        SetStatus("Çeviri panoya kopyalandı.");
    }

    private void CopySelectedAlternative()
    {
        if (_alternativesList.SelectedItems.Count == 0)
        {
            return;
        }

        string text = _alternativesList.SelectedItems[0].Text;
        Clipboard.SetText(text);
        SetStatus($"\"{text}\" panoya kopyalandı.");
    }

    /// <summary>
    /// Ceviri sonucu, hedef dile uygun bir ses varsa o sesle okundu.
    /// </summary>
    private void ToggleSpeech()
    {
        try
        {
            _speechReader ??= CreateSpeechReader();
            if (_speechReader.IsSpeaking)
            {
                _speechReader.Stop();
                return;
            }

            if (_resultTextBox.TextLength == 0 || _lastResult == null)
            {
                SetStatus("Sesli okunacak bir çeviri bulunmuyor.", isError: true);
                return;
            }

            bool voiceFound = _speechReader.Speak(_resultTextBox.Text, _lastResult.Request.Target.Code);
            _speakButton.Text = "Durdur";
            SetStatus(voiceFound
                ? "Çeviri sesli okunuyor."
                : $"Bilgisayarda {_lastResult.Request.Target.Name} ses paketi bulunamadı; çeviri varsayılan sesle okunuyor.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or PlatformNotSupportedException or ArgumentException)
        {
            _speakButton.Text = "Sesli Oku";
            SetStatus("Sesli okuma başlatılamadı: " + ex.Message, isError: true);
        }
    }

    private SpeechReader CreateSpeechReader()
    {
        var reader = new SpeechReader();
        reader.SpeakCompleted += (_, _) =>
        {
            if (!IsDisposed)
            {
                BeginInvoke(() => _speakButton.Text = "Sesli Oku");
            }
        };
        return reader;
    }

    private void UpdateCounter()
    {
        int length = _sourceTextBox.TextLength;
        _counterLabel.Text = $"{length} / {TranslationRequest.MaxLength} karakter";
        _counterLabel.ForeColor = length > TranslationRequest.MaxLength ? ErrorForeColor : CounterNormalColor;
    }

    private void SetBusy(bool busy)
    {
        _translateButton.Enabled = !busy;
        _cancelButton.Enabled = busy;
        _progressBar.Visible = busy;
        _translateButton.Text = busy ? "Çevriliyor..." : "Çevir";
    }

    private void SetStatus(string text, bool isError = false)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = isError ? ErrorForeColor : SystemColors.ControlText;
    }

    private void ShowError(string title, string message)
    {
        // Onceki ceviri, yeni metnin cevirisi sanilmasin diye hata durumunda temizlendi.
        _resultTextBox.Clear();
        _alternativesList.Items.Clear();
        _detectedLabel.Text = "";
        _lastResult = null;

        _errorLabel.Text = $"{title}: {message}";
        _errorLabel.Visible = true;
        SetStatus($"{title}: {message.Replace('\n', ' ')}", isError: true);
    }

    private void HideError()
    {
        _errorLabel.Visible = false;
        _errorLabel.Text = "";
    }

    private void FitHistoryColumns()
    {
        int width = _historyList.ClientSize.Width - 270;
        if (width > 200 && _historyList.Columns.Count == 4)
        {
            _historyList.Columns[2].Width = width / 2;
            _historyList.Columns[3].Width = width - width / 2;
        }
    }

    private void FitAlternativeColumns()
    {
        int width = _alternativesList.ClientSize.Width - 190;
        if (width > 120 && _alternativesList.Columns.Count == 3)
        {
            _alternativesList.Columns[0].Width = width;
        }
    }

    private void ShowAbout()
    {
        MessageBox.Show(this,
            $"Kullanılan çeviri servisi: {_service.ServiceName}\n\n" +
            "Servis ücretsizdir ve API anahtarı gerektirmez. Tek istekte en fazla " +
            $"{TranslationRequest.MaxLength} karakter çevrilebilir; günlük ücretsiz kullanım sınırı bulunur.\n\n" +
            "İsteğe bağlı e-posta veya API anahtarı kaynak koda yazılmaz; aşağıdaki yerel dosyadan okunur:\n" +
            AppSettings.FilePath,
            "Servis Hakkında", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    #endregion

    #region Gecmis

    private void LoadHistory()
    {
        try
        {
            string? warning = _history.Load();
            if (warning != null)
            {
                MessageBox.Show(this, warning, "Geçmiş Dosyası", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Çeviri geçmişi okunamadı: " + ex.Message, "Geçmiş Dosyası",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        RefreshHistoryList();
    }

    private void RefreshHistoryList()
    {
        _historyList.BeginUpdate();
        _historyList.Items.Clear();
        foreach (HistoryEntry entry in _history.Entries)
        {
            var item = new ListViewItem(entry.Time.ToString("dd.MM.yyyy HH:mm")) { Tag = entry };
            item.SubItems.Add(entry.LanguagePairText);
            item.SubItems.Add(SingleLine(entry.SourceText));
            item.SubItems.Add(SingleLine(entry.TranslatedText));
            _historyList.Items.Add(item);
        }
        _historyList.EndUpdate();
        FitHistoryColumns();
    }

    private static string SingleLine(string text) => text.Replace("\r", " ").Replace("\n", " ");

    /// <summary>
    /// Gecmisten secilen kayit, dilleri ile birlikte tekrar metin alanlarina yuklendi.
    /// </summary>
    private void OpenSelectedHistoryEntry()
    {
        if (_historyList.SelectedItems.Count == 0 || _historyList.SelectedItems[0].Tag is not HistoryEntry entry)
        {
            return;
        }

        SelectLanguages(entry.SourceCode, entry.TargetCode);
        _sourceTextBox.Text = entry.SourceText;
        _resultTextBox.Text = entry.TranslatedText;
        _alternativesList.Items.Clear();
        _detectedLabel.Text = "";
        _lastResult = new TranslationResult(
            new TranslationRequest(entry.SourceText, Language.FromCode(entry.SourceCode), Language.FromCode(entry.TargetCode)),
            entry.TranslatedText, null, 0, Array.Empty<TranslationAlternative>());
        HideError();
        SetStatus($"Geçmişteki çeviri açıldı ({entry.Time:dd.MM.yyyy HH:mm}).");
    }

    private void ExportHistory()
    {
        if (_history.Entries.Count == 0)
        {
            SetStatus("Dışa aktarılacak geçmiş kaydı bulunmuyor.", isError: true);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Çeviri Geçmişini Dışa Aktar",
            Filter = "Metin dosyası (*.txt)|*.txt",
            FileName = $"ceviri-gecmisi-{DateTime.Now:yyyyMMdd-HHmm}.txt"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _history.ExportAsText(dialog.FileName);
            SetStatus("Geçmiş dışa aktarıldı: " + dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Dosya kaydedilemedi: " + ex.Message, "Dışa Aktarma Hatası",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ClearHistory()
    {
        if (_history.Entries.Count == 0)
        {
            return;
        }

        DialogResult answer = MessageBox.Show(this,
            $"{_history.Entries.Count} kayıtlık çeviri geçmişi silinsin mi?", "Geçmişi Temizle",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        _history.Clear();
        RefreshHistoryList();

        try
        {
            _history.Save();
            SetStatus("Çeviri geçmişi temizlendi.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("Geçmiş temizlendi ancak dosyaya yazılamadı: " + ex.Message, isError: true);
        }
    }

    #endregion
}
