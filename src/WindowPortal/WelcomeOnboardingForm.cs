namespace WindowPortal;

/// <summary>
/// Minimalist first-run welcome card matching the borderless modern theme so
/// new users immediately know PierceView lives in the tray and how to hold F8.
/// </summary>
internal sealed class WelcomeOnboardingForm : Form
{
    private readonly UiPalette _palette;
    private readonly Bitmap? _logo;
    private readonly float _scale;
    private readonly Font _fontBase;
    private readonly Font _fontTitle;
    private readonly Font _fontHint;
    private readonly Font _fontPrimary;

    private readonly Label _title = new();
    private readonly Label _subtitle = new();
    private readonly Label _step1 = new();
    private readonly Label _step2 = new();
    private readonly Label _step3 = new();
    private readonly Label _gameNote = new();
    private readonly ModernButton _settingsBtn;
    private readonly ModernButton _startBtn;
    private readonly ModernLanguageSwitch _languageSwitch;

    internal WelcomeOnboardingForm(
        string language,
        Icon applicationIcon,
        Action openSettingsAction,
        Action<string>? onLanguageChanged = null)
    {
        _palette = UiPalette.Create(NativeMethods.ShouldUseDarkMode());
        _logo = BrandResources.LoadLogoBitmap();

        AutoScaleMode = AutoScaleMode.None;
        _scale = Math.Max(1f, DeviceDpi / 96f);

        _fontBase = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular, GraphicsUnit.Point);
        _fontTitle = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Point);
        _fontHint = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Regular, GraphicsUnit.Point);
        _fontPrimary = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold, GraphicsUnit.Point);

        _settingsBtn = new ModernButton(_palette, ModernButtonKind.Secondary);
        _startBtn = new ModernButton(_palette, ModernButtonKind.Primary);
        _languageSwitch = new ModernLanguageSwitch(_palette);

        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        BackColor = _palette.WindowBg;
        ForeColor = _palette.TextPrimary;
        Font = _fontBase;
        Icon = applicationIcon;
        ClientSize = new Size(S(520), S(380));

        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.BeginWindowDrag(Handle);
            }
        };

        var closeBtn = new ModernButton(_palette, ModernButtonKind.CloseIcon)
        {
            Bounds = new Rectangle(ClientSize.Width - S(46), S(10), S(34), S(30))
        };
        closeBtn.Click += (_, _) => Close();

        _languageSwitch.Font = _fontHint;
        _languageSwitch.Bounds = new Rectangle(closeBtn.Left - S(92), S(11), S(82), S(28));
        _languageSwitch.IsEnglish = Localizer.NormalizeLanguage(language) == Localizer.English;
        _languageSwitch.LanguageChanged += (_, _) =>
        {
            var nextLang = _languageSwitch.SelectedLanguage;
            ApplyLanguageTexts(nextLang);
            onLanguageChanged?.Invoke(nextLang);
        };

        var logoBadge = new RoundedLogoBadge(_logo, _palette.WindowBg)
        {
            Bounds = new Rectangle(S(26), S(24), S(42), S(42))
        };

        _title.Font = _fontTitle;
        _title.ForeColor = _palette.TextPrimary;
        _title.AutoSize = true;
        _title.Location = new Point(S(80), S(22));

        _subtitle.Font = _fontHint;
        _subtitle.ForeColor = _palette.TextMuted;
        _subtitle.AutoSize = false;
        _subtitle.Bounds = new Rectangle(S(80), S(48), ClientSize.Width - S(224), S(36));

        var stepsCard = new ModernCardPanel(_palette)
        {
            Bounds = new Rectangle(S(26), S(96), ClientSize.Width - S(52), S(156))
        };

        var stepW = stepsCard.Width - S(36);
        _step1.Font = _fontBase;
        _step1.ForeColor = _palette.TextPrimary;
        _step1.AutoSize = false;
        _step1.Bounds = new Rectangle(S(18), S(16), stepW, S(40));

        _step2.Font = _fontBase;
        _step2.ForeColor = _palette.TextPrimary;
        _step2.AutoSize = false;
        _step2.Bounds = new Rectangle(S(18), S(60), stepW, S(42));

        _step3.Font = _fontHint;
        _step3.ForeColor = _palette.TextMuted;
        _step3.AutoSize = false;
        _step3.Bounds = new Rectangle(S(18), S(108), stepW, S(36));
        stepsCard.Controls.AddRange([_step1, _step2, _step3]);

        _gameNote.Font = _fontHint;
        _gameNote.ForeColor = _palette.Accent;
        _gameNote.AutoSize = false;
        _gameNote.Bounds = new Rectangle(S(26), S(266), ClientSize.Width - S(52), S(40));

        _settingsBtn.Font = _fontBase;
        _settingsBtn.Bounds = new Rectangle(S(26), ClientSize.Height - S(56), S(124), S(36));
        _settingsBtn.Click += (_, _) =>
        {
            Close();
            openSettingsAction();
        };

        _startBtn.Font = _fontPrimary;
        _startBtn.Bounds = new Rectangle(ClientSize.Width - S(202), ClientSize.Height - S(56), S(176), S(36));
        _startBtn.Click += (_, _) => Close();

        Controls.AddRange([closeBtn, _languageSwitch, logoBadge, _title, _subtitle, stepsCard, _gameNote, _settingsBtn, _startBtn]);
        AcceptButton = _startBtn;
        CancelButton = _startBtn;

        ApplyLanguageTexts(language);
    }

    private void ApplyLanguageTexts(string language)
    {
        var text = Localizer.Get(language);
        Text = text.OnboardingTitle;
        _title.Text = text.OnboardingTitle;
        _subtitle.Text = text.OnboardingSubtitle;
        _step1.Text = text.OnboardingStep1;
        _step2.Text = text.OnboardingStep2;
        _step3.Text = text.OnboardingStep3;
        _gameNote.Text = text.OnboardingGameNote;
        _settingsBtn.Text = text.OnboardingOpenSettingsButton;
        _startBtn.Text = text.OnboardingStartButton;
    }

    private int S(int logicalPixels) => (int)Math.Round(logicalPixels * _scale);

    protected override CreateParams CreateParams
    {
        get
        {
            const int csDropShadow = 0x00020000;
            var cp = base.CreateParams;
            cp.ClassStyle |= csDropShadow;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.TryApplyModernWindowChrome(Handle, _palette.Dark, _palette.CardBorder);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(_palette.CardBorder, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _logo?.Dispose();
            _fontBase.Dispose();
            _fontTitle.Dispose();
            _fontHint.Dispose();
            _fontPrimary.Dispose();
        }

        base.Dispose(disposing);
    }
}
