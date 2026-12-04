using System.Drawing.Drawing2D;

namespace WindowPortal;

internal sealed class SettingsForm : Form
{
    private readonly Func<UserSettings, bool> _saveSettings;
    private readonly Func<string, Task>? _checkUpdatesAction;
    private readonly Action<string>? _openFeedbackAction;
    private readonly Func<string, string>? _getBackendStatusLabel;
    private readonly Func<UserSettings, string>? _buildDiagnosticsText;

    private readonly UiPalette _palette;
    private readonly Bitmap? _logoBitmap;
    private readonly float _scale;

    // Fonts (Point-based so GDI+ scales them crisply at any DPI)
    private readonly Font _fontBase;
    private readonly Font _fontBrand;
    private readonly Font _fontPageTitle;
    private readonly Font _fontCardTitle;
    private readonly Font _fontHint;
    private readonly Font _fontButtonPrimary;

    // Chrome & Navigation
    private readonly Panel _sidebar = new();
    private readonly RoundedLogoBadge _logoBadge;
    private readonly Label _brandTitle = new();
    private readonly Label _brandSubtitle = new();
    private readonly ModernNavItem _navPortal;
    private readonly ModernNavItem _navHotkeySafety;
    private readonly ModernNavItem _navAboutUpdates;
    private readonly StatusPill _sidebarBackendPill;

    private readonly Panel _rightShell = new();
    private readonly Panel _topDragBar = new();
    private readonly Label _pageHeaderTitle = new();
    private readonly ModernLanguageSwitch _quickLanguageSwitch;
    private readonly ModernButton _closeButton;

    private readonly Panel _contentHost = new();
    private readonly Panel _pagePortal = new();
    private readonly Panel _pageHotkeySafety = new();
    private readonly Panel _pageAboutUpdates = new();

    // Page 0: Portal Appearance
    private readonly ModernCardPanel _sizeCard;
    private readonly Label _sizeCardTitle = new();
    private readonly Label _rectangleSizeLabel = new();
    private readonly Label _rectangleSizeHint = new();
    private readonly ModernStepper _rectangleWidthInput;
    private readonly ModernStepper _rectangleHeightInput;
    private readonly Label _featherWidthLabel = new();
    private readonly Label _featherWidthHint = new();
    private readonly ModernSlider _featherSlider;
    private readonly ModernStepper _featherWidthInput;

    private readonly ModernCardPanel _previewCard;
    private readonly Label _previewCardTitle = new();
    private readonly Label _previewHintLabel = new();
    private readonly PortalPreviewPanel _previewPanel;

    // Page 1: Hotkey & Game Safety
    private readonly ModernCardPanel _hotkeyCard;
    private readonly Label _hotkeyCardTitle = new();
    private readonly Label _hotkeyLabel = new();
    private readonly ModernSelect _hotkeySelect;
    private readonly ModernButton _captureHotkeyButton;
    private readonly Label _hotkeyHint = new();
    private readonly Label _activationModeLabel = new();
    private readonly ModernSelect _activationModeSelect;
    private readonly Label _activationModeHint = new();

    private readonly ModernCardPanel _gameSafetyCard;
    private readonly Label _gameSafetyCardTitle = new();
    private readonly Label _gameSafetyModeLabel = new();
    private readonly ModernSelect _gameSafetyModeSelect;
    private readonly Label _gameSafetyHint = new();

    // Page 2: General, Updates & Feedback
    private readonly ModernCardPanel _generalCard;
    private readonly Label _generalCardTitle = new();
    private readonly Label _languageLabel = new();
    private readonly ModernSelect _languageSelect;
    private readonly Label _showReadyTipLabel = new();
    private readonly ModernToggleSwitch _showReadyTipToggle;
    private readonly Label _checkUpdatesStartupLabel = new();
    private readonly ModernToggleSwitch _checkUpdatesStartupToggle;
    private readonly ModernButton _openStartupFolderButton;
    private readonly Label _openStartupFolderHint = new();

    private readonly ModernCardPanel _updatesCard;
    private readonly Label _updatesCardTitle = new();
    private readonly Label _versionStatusLabel = new();
    private readonly Label _backendStatusLabel = new();
    private readonly ModernButton _checkUpdatesButton;
    private readonly ModernButton _feedbackButton;
    private readonly ModernButton _copyDiagnosticsButton;
    private readonly Label _feedbackStatusLabel = new();

    // Footer
    private readonly Panel _footerBar = new();
    private readonly ModernButton _saveButton;
    private readonly ModernButton _cancelButton;

    private readonly List<int> _hotkeyValues = [];
    private UserSettings _initialSettings;
    private int _selectedHotkeyVk;
    private int _activePageIndex;
    private bool _capturingHotkey;
    private bool _updatingUi;

    internal SettingsForm(
        UserSettings settings,
        Icon applicationIcon,
        Func<UserSettings, bool> saveSettings,
        Func<string, Task>? checkUpdatesAction = null,
        Action<string>? openFeedbackAction = null,
        Func<string, string>? getBackendStatusLabel = null,
        Func<UserSettings, string>? buildDiagnosticsText = null)
    {
        _initialSettings = settings.Normalize();
        _saveSettings = saveSettings;
        _checkUpdatesAction = checkUpdatesAction;
        _openFeedbackAction = openFeedbackAction;
        _getBackendStatusLabel = getBackendStatusLabel;
        _buildDiagnosticsText = buildDiagnosticsText;
        _palette = UiPalette.Create(NativeMethods.ShouldUseDarkMode());
        _logoBitmap = BrandResources.LoadLogoBitmap();

        // Explicit DPI scaling avoids WinForms AutoScaleMode coordinate drift.
        AutoScaleMode = AutoScaleMode.None;
        _scale = Math.Max(1f, DeviceDpi / 96f);

        _fontBase = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        _fontBrand = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Point);
        _fontPageTitle = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold, GraphicsUnit.Point);
        _fontCardTitle = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold, GraphicsUnit.Point);
        _fontHint = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular, GraphicsUnit.Point);
        _fontButtonPrimary = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold, GraphicsUnit.Point);

        _logoBadge = new RoundedLogoBadge(_logoBitmap, _palette.SidebarBg);
        _navPortal = new ModernNavItem(_palette);
        _navHotkeySafety = new ModernNavItem(_palette);
        _navAboutUpdates = new ModernNavItem(_palette);
        _sidebarBackendPill = new StatusPill(_palette);
        _quickLanguageSwitch = new ModernLanguageSwitch(_palette);
        _closeButton = new ModernButton(_palette, ModernButtonKind.CloseIcon);

        _sizeCard = new ModernCardPanel(_palette);
        _rectangleWidthInput = new ModernStepper(_palette);
        _rectangleHeightInput = new ModernStepper(_palette);
        _featherSlider = new ModernSlider(_palette);
        _featherWidthInput = new ModernStepper(_palette);
        _previewCard = new ModernCardPanel(_palette);
        _previewPanel = new PortalPreviewPanel(_palette);

        _hotkeyCard = new ModernCardPanel(_palette);
        _hotkeySelect = new ModernSelect(_palette);
        _captureHotkeyButton = new ModernButton(_palette, ModernButtonKind.Secondary);
        _activationModeSelect = new ModernSelect(_palette);
        _gameSafetyCard = new ModernCardPanel(_palette);
        _gameSafetyModeSelect = new ModernSelect(_palette);

        _generalCard = new ModernCardPanel(_palette);
        _languageSelect = new ModernSelect(_palette);
        _showReadyTipToggle = new ModernToggleSwitch(_palette);
        _checkUpdatesStartupToggle = new ModernToggleSwitch(_palette);
        _openStartupFolderButton = new ModernButton(_palette, ModernButtonKind.Secondary);
        _updatesCard = new ModernCardPanel(_palette);
        _checkUpdatesButton = new ModernButton(_palette, ModernButtonKind.Primary);
        _feedbackButton = new ModernButton(_palette, ModernButtonKind.Secondary);
        _copyDiagnosticsButton = new ModernButton(_palette, ModernButtonKind.Secondary);

        _saveButton = new ModernButton(_palette, ModernButtonKind.Primary);
        _cancelButton = new ModernButton(_palette, ModernButtonKind.Secondary);

        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = _palette.WindowBg;
        ForeColor = _palette.TextPrimary;
        Font = _fontBase;
        Icon = applicationIcon;
        ClientSize = new Size(S(780), S(568));

        BuildLayout();
        ApplySettings(_initialSettings);
        SelectPage(0);
    }

    private int S(int logicalPixels) => (int)Math.Round(logicalPixels * _scale);

    internal void SelectPageForPreview(int index) => SelectPage(index);

    internal void ShowAndActivate()
    {
        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        UpdateBackendStatusText();
        Activate();
        BringToFront();
    }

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

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // Prevent initial blue selection highlight inside the first numeric stepper.
        ActiveControl = null;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.TryApplyModernWindowChrome(Handle, _palette.Dark, _palette.CardBorder);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // Subtle 1px outer frame for Windows 10 where DWMWA_BORDER_COLOR is ignored.
        using var pen = new Pen(_palette.CardBorder, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _logoBitmap?.Dispose();
            _fontBase.Dispose();
            _fontBrand.Dispose();
            _fontPageTitle.Dispose();
            _fontCardTitle.Dispose();
            _fontHint.Dispose();
            _fontButtonPrimary.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_capturingHotkey)
        {
            var keyCode = (int)(keyData & Keys.KeyCode);
            if (keyCode == (int)Keys.Escape)
            {
                EndHotkeyCapture();
                return true;
            }

            if (HotkeyCatalog.IsSupportedVirtualKey(keyCode))
            {
                SelectHotkeyValue(keyCode);
                EndHotkeyCapture();
                return true;
            }
        }
        else if (keyData == Keys.Escape)
        {
            Close();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (_capturingHotkey)
        {
            if (e.Button == MouseButtons.XButton1)
            {
                SelectHotkeyValue(NativeMethods.VkXButton1);
                EndHotkeyCapture();
                return;
            }

            if (e.Button == MouseButtons.XButton2)
            {
                SelectHotkeyValue(NativeMethods.VkXButton2);
                EndHotkeyCapture();
                return;
            }
        }

        base.OnMouseDown(e);
    }

    private string Language =>
        _languageSelect.SelectedIndex == 1 ? Localizer.English : Localizer.Chinese;

    private string ActivationMode =>
        _activationModeSelect.SelectedIndex == 1
            ? UserSettings.ToggleActivationMode
            : UserSettings.HoldActivationMode;

    private string GameSafetyMode => _gameSafetyModeSelect.SelectedIndex switch
    {
        1 => GameSafetyGuard.AutoPauseMode,
        2 => GameSafetyGuard.NotifyOnlyMode,
        _ => GameSafetyGuard.AutoExitMode,
    };

    private void WireWindowDrag(Control control)
    {
        control.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.BeginWindowDrag(Handle);
            }
        };
    }

    private void BuildLayout()
    {
        var sidebarWidth = S(204);
        var contentWidth = ClientSize.Width - sidebarWidth;

        // ── Left Sidebar (full height, seamlessly merged) ──
        _sidebar.Bounds = new Rectangle(1, 1, sidebarWidth - 1, ClientSize.Height - 2);
        _sidebar.BackColor = _palette.SidebarBg;
        _sidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(_palette.Divider, 1f);
            e.Graphics.DrawLine(pen, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);
        };
        WireWindowDrag(_sidebar);

        _logoBadge.Bounds = new Rectangle(S(20), S(24), S(36), S(36));
        WireWindowDrag(_logoBadge);

        _brandTitle.Text = "寸镜";
        _brandTitle.Font = _fontBrand;
        _brandTitle.ForeColor = _palette.TextPrimary;
        _brandTitle.AutoSize = true;
        _brandTitle.Location = new Point(S(66), S(21));
        WireWindowDrag(_brandTitle);

        _brandSubtitle.Text = $"PierceView v{Program.GetProductVersion()}";
        _brandSubtitle.Font = _fontHint;
        _brandSubtitle.ForeColor = _palette.TextMuted;
        _brandSubtitle.AutoSize = true;
        _brandSubtitle.Location = new Point(S(67), S(45));
        WireWindowDrag(_brandSubtitle);

        ConfigureNavItem(_navPortal, 0, S(86));
        ConfigureNavItem(_navHotkeySafety, 1, S(132));
        ConfigureNavItem(_navAboutUpdates, 2, S(178));

        _sidebarBackendPill.Bounds = new Rectangle(S(16), _sidebar.Height - S(48), sidebarWidth - S(34), S(30));
        _sidebarBackendPill.Font = _fontHint;

        _sidebar.Controls.AddRange(
        [
            _logoBadge, _brandTitle, _brandSubtitle,
            _navPortal, _navHotkeySafety, _navAboutUpdates,
            _sidebarBackendPill
        ]);

        // ── Right Main Shell ──
        _rightShell.Bounds = new Rectangle(sidebarWidth, 1, contentWidth - 1, ClientSize.Height - 2);
        _rightShell.BackColor = _palette.WindowBg;

        // Seamless Top Bar (drag + current section title + crisp close button)
        var topBarHeight = S(50);
        _topDragBar.Bounds = new Rectangle(0, 0, _rightShell.Width, topBarHeight);
        _topDragBar.BackColor = _palette.WindowBg;
        WireWindowDrag(_topDragBar);

        _pageHeaderTitle.Font = _fontPageTitle;
        _pageHeaderTitle.ForeColor = _palette.TextPrimary;
        _pageHeaderTitle.AutoSize = true;
        _pageHeaderTitle.Location = new Point(S(24), S(16));
        WireWindowDrag(_pageHeaderTitle);

        _closeButton.Bounds = new Rectangle(_topDragBar.Width - S(46), S(10), S(34), S(30));
        _closeButton.Click += (_, _) => Close();

        _quickLanguageSwitch.Font = _fontHint;
        _quickLanguageSwitch.Bounds = new Rectangle(_closeButton.Left - S(92), S(11), S(82), S(28));
        _quickLanguageSwitch.AccessibleName = "Language / 界面语言";
        _quickLanguageSwitch.LanguageChanged += (_, _) =>
        {
            if (!_updatingUi)
            {
                _updatingUi = true;
                _languageSelect.SelectedIndex = _quickLanguageSwitch.IsEnglish ? 1 : 0;
                _updatingUi = false;
                UpdateTexts();
            }
        };

        _topDragBar.Controls.Add(_pageHeaderTitle);
        _topDragBar.Controls.Add(_quickLanguageSwitch);
        _topDragBar.Controls.Add(_closeButton);

        // Bottom Footer Bar
        var footerHeight = S(64);
        _footerBar.Bounds = new Rectangle(0, _rightShell.Height - footerHeight, _rightShell.Width, footerHeight);
        _footerBar.BackColor = _palette.WindowBg;
        _footerBar.Paint += (_, e) =>
        {
            using var pen = new Pen(_palette.Divider, 1f);
            e.Graphics.DrawLine(pen, S(24), 0, _footerBar.Width - S(24), 0);
        };

        _saveButton.Font = _fontButtonPrimary;
        _saveButton.Bounds = new Rectangle(_footerBar.Width - S(134), S(14), S(110), S(36));
        _saveButton.Click += (_, _) => SaveAndClose();

        _cancelButton.Font = _fontBase;
        _cancelButton.Bounds = new Rectangle(_footerBar.Width - S(234), S(14), S(90), S(36));
        _cancelButton.Click += (_, _) => Close();

        _footerBar.Controls.Add(_saveButton);
        _footerBar.Controls.Add(_cancelButton);
        AcceptButton = _saveButton;
        CancelButton = _cancelButton;

        // Content Host between top bar and footer
        _contentHost.Bounds = new Rectangle(
            0,
            topBarHeight,
            _rightShell.Width,
            _rightShell.Height - topBarHeight - footerHeight);
        _contentHost.BackColor = _palette.WindowBg;

        var pageW = _contentHost.Width;
        var pageH = _contentHost.Height;
        BuildPortalPage(pageW, pageH);
        BuildHotkeySafetyPage(pageW, pageH);
        BuildAboutUpdatesPage(pageW, pageH);

        _contentHost.Controls.AddRange([_pagePortal, _pageHotkeySafety, _pageAboutUpdates]);
        _rightShell.Controls.AddRange([_topDragBar, _contentHost, _footerBar]);

        Controls.Add(_rightShell);
        Controls.Add(_sidebar);
    }

    private void ConfigureNavItem(ModernNavItem item, int pageIndex, int top)
    {
        item.Bounds = new Rectangle(S(14), top, _sidebar.Width - S(28), S(38));
        item.Font = _fontBase;
        item.Click += (_, _) => SelectPage(pageIndex);
    }

    private void SelectPage(int index)
    {
        _activePageIndex = index;
        _pagePortal.Visible = index == 0;
        _pageHotkeySafety.Visible = index == 1;
        _pageAboutUpdates.Visible = index == 2;

        _navPortal.Selected = index == 0;
        _navHotkeySafety.Selected = index == 1;
        _navAboutUpdates.Selected = index == 2;
        UpdatePageHeaderTitle();
        if (index != 1 && _capturingHotkey)
        {
            EndHotkeyCapture();
        }
    }

    private void UpdatePageHeaderTitle()
    {
        var text = Localizer.Get(Language);
        _pageHeaderTitle.Text = _activePageIndex switch
        {
            1 => text.NavHotkeyAndSafetyLabel,
            2 => text.NavAboutAndUpdatesLabel,
            _ => text.NavPortalLabel,
        };
    }

    private void BuildPortalPage(int pageW, int pageH)
    {
        _pagePortal.Bounds = new Rectangle(0, 0, pageW, pageH);
        _pagePortal.BackColor = _palette.WindowBg;

        var marginX = S(24);
        var cardW = pageW - (marginX * 2);
        var innerW = cardW - S(40);

        // Card 1: Size & Feather
        var card1H = S(196);
        _sizeCard.Bounds = new Rectangle(marginX, S(4), cardW, card1H);

        StyleCardTitle(_sizeCardTitle, S(20), S(16));

        StyleFieldLabel(_rectangleSizeLabel, S(20), S(54));

        var stepperW = S(112);
        var stepperH = S(32);
        var rightEdge = cardW - S(20);
        _rectangleHeightInput.Bounds = new Rectangle(rightEdge - stepperW, S(48), stepperW, stepperH);
        _rectangleHeightInput.Minimum = UserSettings.MinimumRectangleHeight;
        _rectangleHeightInput.Maximum = UserSettings.MaximumRectangleHeight;
        _rectangleHeightInput.Increment = 10;
        _rectangleHeightInput.Font = _fontBase;

        var timesLabel = new Label
        {
            Text = "×",
            Font = _fontBase,
            ForeColor = _palette.TextMuted,
            TextAlign = ContentAlignment.MiddleCenter,
            Bounds = new Rectangle(_rectangleHeightInput.Left - S(24), S(48), S(24), stepperH)
        };

        _rectangleWidthInput.Bounds = new Rectangle(timesLabel.Left - stepperW, S(48), stepperW, stepperH);
        _rectangleWidthInput.Minimum = UserSettings.MinimumRectangleWidth;
        _rectangleWidthInput.Maximum = UserSettings.MaximumRectangleWidth;
        _rectangleWidthInput.Increment = 10;
        _rectangleWidthInput.Font = _fontBase;

        _rectangleWidthInput.ValueChanged += (_, _) => OnGeometryInputChanged();
        _rectangleHeightInput.ValueChanged += (_, _) => OnGeometryInputChanged();

        StyleHintLabel(_rectangleSizeHint, S(20), S(86), innerW, S(28));

        StyleFieldLabel(_featherWidthLabel, S(20), S(128));

        _featherWidthInput.Bounds = new Rectangle(rightEdge - S(104), S(122), S(104), stepperH);
        _featherWidthInput.Minimum = UserSettings.MinimumFeatherWidth;
        _featherWidthInput.Maximum = UserSettings.MaximumFeatherWidth;
        _featherWidthInput.Increment = 2;
        _featherWidthInput.Font = _fontBase;

        _featherSlider.Bounds = new Rectangle(_featherWidthInput.Left - S(156), S(124), S(144), S(28));
        _featherSlider.Minimum = UserSettings.MinimumFeatherWidth;
        _featherSlider.Maximum = UserSettings.MaximumFeatherWidth;

        _featherSlider.ValueChanged += (_, _) =>
        {
            if (!_updatingUi)
            {
                _featherWidthInput.Value = _featherSlider.Value;
            }
        };
        _featherWidthInput.ValueChanged += (_, _) =>
        {
            if (!_updatingUi)
            {
                _featherSlider.Value = _featherWidthInput.Value;
            }
            RefreshPreview();
        };

        StyleHintLabel(_featherWidthHint, S(20), S(160), innerW, S(26));

        _sizeCard.Controls.AddRange(
        [
            _sizeCardTitle,
            _rectangleSizeLabel, _rectangleWidthInput, timesLabel, _rectangleHeightInput, _rectangleSizeHint,
            _featherWidthLabel, _featherSlider, _featherWidthInput, _featherWidthHint
        ]);

        // Card 2: Live Preview
        var card2Top = _sizeCard.Bottom + S(14);
        var card2H = pageH - card2Top - S(12);
        _previewCard.Bounds = new Rectangle(marginX, card2Top, cardW, card2H);

        StyleCardTitle(_previewCardTitle, S(20), S(14));
        _previewHintLabel.Font = _fontHint;
        _previewHintLabel.ForeColor = _palette.TextMuted;
        _previewHintLabel.AutoSize = false;
        _previewHintLabel.Bounds = new Rectangle(S(20), S(38), innerW, S(20));

        var previewTop = S(64);
        _previewPanel.Bounds = new Rectangle(S(20), previewTop, innerW, Math.Max(S(100), card2H - previewTop - S(16)));

        _previewCard.Controls.AddRange([_previewCardTitle, _previewHintLabel, _previewPanel]);
        _pagePortal.Controls.AddRange([_sizeCard, _previewCard]);
    }

    private void BuildHotkeySafetyPage(int pageW, int pageH)
    {
        _pageHotkeySafety.Bounds = new Rectangle(0, 0, pageW, pageH);
        _pageHotkeySafety.BackColor = _palette.WindowBg;

        var marginX = S(24);
        var cardW = pageW - (marginX * 2);
        var innerW = cardW - S(40);
        var rightEdge = cardW - S(20);
        var ctrlH = S(34);

        // Card 1: Hotkey & Activation
        var card1H = S(218);
        _hotkeyCard.Bounds = new Rectangle(marginX, S(4), cardW, card1H);

        StyleCardTitle(_hotkeyCardTitle, S(20), S(16));
        StyleFieldLabel(_hotkeyLabel, S(20), S(56));

        _captureHotkeyButton.Font = _fontBase;
        _captureHotkeyButton.Bounds = new Rectangle(rightEdge - S(92), S(50), S(92), ctrlH);
        _captureHotkeyButton.Click += (_, _) => ToggleHotkeyCapture();

        _hotkeySelect.Font = _fontBase;
        _hotkeySelect.Bounds = new Rectangle(_captureHotkeyButton.Left - S(216), S(50), S(206), ctrlH);
        _hotkeySelect.SelectedIndexChanged += (_, _) =>
        {
            if (!_updatingUi &&
                _hotkeySelect.SelectedIndex >= 0 &&
                _hotkeySelect.SelectedIndex < _hotkeyValues.Count)
            {
                _selectedHotkeyVk = _hotkeyValues[_hotkeySelect.SelectedIndex];
            }
        };

        StyleHintLabel(_hotkeyHint, S(20), S(90), innerW, S(30));

        StyleFieldLabel(_activationModeLabel, S(20), S(136));
        _activationModeSelect.Font = _fontBase;
        _activationModeSelect.Bounds = new Rectangle(rightEdge - S(308), S(130), S(308), ctrlH);
        StyleHintLabel(_activationModeHint, S(20), S(170), innerW, S(34));

        _hotkeyCard.Controls.AddRange(
        [
            _hotkeyCardTitle,
            _hotkeyLabel, _hotkeySelect, _captureHotkeyButton, _hotkeyHint,
            _activationModeLabel, _activationModeSelect, _activationModeHint
        ]);

        // Card 2: Game & Anti-Cheat Safety Guard
        var card2Top = _hotkeyCard.Bottom + S(14);
        var card2H = pageH - card2Top - S(12);
        _gameSafetyCard.Bounds = new Rectangle(marginX, card2Top, cardW, card2H);

        StyleCardTitle(_gameSafetyCardTitle, S(20), S(16));
        StyleFieldLabel(_gameSafetyModeLabel, S(20), S(58));
        _gameSafetyModeSelect.Font = _fontBase;
        _gameSafetyModeSelect.Bounds = new Rectangle(rightEdge - S(338), S(52), S(338), ctrlH);
        StyleHintLabel(_gameSafetyHint, S(20), S(98), innerW, card2H - S(112));

        _gameSafetyCard.Controls.AddRange(
        [
            _gameSafetyCardTitle,
            _gameSafetyModeLabel, _gameSafetyModeSelect, _gameSafetyHint
        ]);

        _pageHotkeySafety.Controls.AddRange([_hotkeyCard, _gameSafetyCard]);
    }

    private void BuildAboutUpdatesPage(int pageW, int pageH)
    {
        _pageAboutUpdates.Bounds = new Rectangle(0, 0, pageW, pageH);
        _pageAboutUpdates.BackColor = _palette.WindowBg;

        var marginX = S(24);
        var cardW = pageW - (marginX * 2);
        var innerW = cardW - S(40);
        var rightEdge = cardW - S(20);
        var ctrlH = S(34);

        // Card 1: General Preferences
        var card1H = S(234);
        _generalCard.Bounds = new Rectangle(marginX, S(4), cardW, card1H);

        StyleCardTitle(_generalCardTitle, S(20), S(16));
        StyleFieldLabel(_languageLabel, S(20), S(56));

        _languageSelect.Font = _fontBase;
        _languageSelect.Bounds = new Rectangle(rightEdge - S(172), S(50), S(172), ctrlH);
        _languageSelect.SelectedIndexChanged += (_, _) =>
        {
            if (!_updatingUi)
            {
                UpdateTexts();
            }
        };

        var toggleW = S(46);
        var toggleH = S(26);
        _showReadyTipLabel.Font = _fontBase;
        _showReadyTipLabel.ForeColor = _palette.TextSecondary;
        _showReadyTipLabel.AutoSize = false;
        _showReadyTipLabel.TextAlign = ContentAlignment.MiddleLeft;
        _showReadyTipLabel.Bounds = new Rectangle(S(20), S(96), innerW - toggleW - S(14), toggleH);
        _showReadyTipToggle.Bounds = new Rectangle(rightEdge - toggleW, S(96), toggleW, toggleH);

        _checkUpdatesStartupLabel.Font = _fontBase;
        _checkUpdatesStartupLabel.ForeColor = _palette.TextSecondary;
        _checkUpdatesStartupLabel.AutoSize = false;
        _checkUpdatesStartupLabel.TextAlign = ContentAlignment.MiddleLeft;
        _checkUpdatesStartupLabel.Bounds = new Rectangle(S(20), S(132), innerW - toggleW - S(14), S(32));
        _checkUpdatesStartupToggle.Bounds = new Rectangle(rightEdge - toggleW, S(135), toggleW, toggleH);

        _openStartupFolderButton.Font = _fontBase;
        _openStartupFolderButton.Bounds = new Rectangle(S(20), S(182), S(168), S(34));
        _openStartupFolderButton.Click += (_, _) => _ = FeedbackHelper.TryOpenStartupFolder();

        StyleHintLabel(_openStartupFolderHint, S(198), S(182), rightEdge - S(198), S(38));

        _generalCard.Controls.AddRange(
        [
            _generalCardTitle,
            _languageLabel, _languageSelect,
            _showReadyTipLabel, _showReadyTipToggle,
            _checkUpdatesStartupLabel, _checkUpdatesStartupToggle,
            _openStartupFolderButton, _openStartupFolderHint
        ]);

        // Card 2: Updates & Feedback
        var card2Top = _generalCard.Bottom + S(14);
        var card2H = pageH - card2Top - S(12);
        _updatesCard.Bounds = new Rectangle(marginX, card2Top, cardW, card2H);

        StyleCardTitle(_updatesCardTitle, S(20), S(16));

        _versionStatusLabel.Font = _fontBase;
        _versionStatusLabel.ForeColor = _palette.TextPrimary;
        _versionStatusLabel.AutoSize = false;
        _versionStatusLabel.Bounds = new Rectangle(S(20), S(48), innerW, S(24));

        _backendStatusLabel.Font = _fontHint;
        _backendStatusLabel.ForeColor = _palette.TextMuted;
        _backendStatusLabel.AutoSize = false;
        _backendStatusLabel.Bounds = new Rectangle(S(20), S(74), innerW, S(22));

        var btnY = S(106);
        var btnH = S(36);
        _checkUpdatesButton.Font = _fontButtonPrimary;
        _checkUpdatesButton.Bounds = new Rectangle(S(20), btnY, S(126), btnH);
        _checkUpdatesButton.Click += async (_, _) => await RunManualUpdateCheckAsync();

        _feedbackButton.Font = _fontBase;
        _feedbackButton.Bounds = new Rectangle(_checkUpdatesButton.Right + S(10), btnY, S(116), btnH);
        _feedbackButton.Click += (_, _) => OnFeedbackClicked();

        _copyDiagnosticsButton.Font = _fontBase;
        _copyDiagnosticsButton.Bounds = new Rectangle(_feedbackButton.Right + S(10), btnY, S(116), btnH);
        _copyDiagnosticsButton.Click += (_, _) => OnCopyDiagnosticsClicked();

        StyleHintLabel(_feedbackStatusLabel, S(20), S(150), innerW, S(34));

        _updatesCard.Controls.AddRange(
        [
            _updatesCardTitle,
            _versionStatusLabel, _backendStatusLabel,
            _checkUpdatesButton, _feedbackButton, _copyDiagnosticsButton,
            _feedbackStatusLabel
        ]);

        _pageAboutUpdates.Controls.AddRange([_generalCard, _updatesCard]);
    }

    private void StyleCardTitle(Label label, int x, int y)
    {
        label.Font = _fontCardTitle;
        label.ForeColor = _palette.TextPrimary;
        label.AutoSize = true;
        label.Location = new Point(x, y);
    }

    private void StyleFieldLabel(Label label, int x, int y)
    {
        label.Font = _fontBase;
        label.ForeColor = _palette.TextSecondary;
        label.AutoSize = true;
        label.Location = new Point(x, y);
    }

    private void StyleHintLabel(Label label, int x, int y, int width, int height)
    {
        label.Font = _fontHint;
        label.ForeColor = _palette.TextMuted;
        label.AutoSize = false;
        label.Bounds = new Rectangle(x, y, width, height);
    }

    private void ApplySettings(UserSettings settings)
    {
        var normalized = settings.Normalize();
        _initialSettings = normalized;
        _selectedHotkeyVk = normalized.HotkeyVirtualKey;

        _updatingUi = true;
        _rectangleWidthInput.Value = normalized.RectangleWidth;
        _rectangleHeightInput.Value = normalized.RectangleHeight;
        UpdateFeatherMaximum();
        var feather = Math.Min(normalized.FeatherWidth, _featherWidthInput.Maximum);
        _featherWidthInput.Value = feather;
        _featherSlider.Value = Math.Clamp(feather, _featherSlider.Minimum, _featherSlider.Maximum);

        _showReadyTipToggle.Checked = normalized.ShowReadyNotification;
        _checkUpdatesStartupToggle.Checked = normalized.CheckUpdatesOnStartup;

        _languageSelect.SetItems(
            [
                Localizer.Get(Localizer.Chinese).ChineseLanguage,
                Localizer.Get(Localizer.English).EnglishLanguage
            ],
            normalized.Language == Localizer.English ? 1 : 0);
        _quickLanguageSwitch.IsEnglish = normalized.Language == Localizer.English;

        _activationModeSelect.SetItems(
            [string.Empty, string.Empty],
            normalized.ActivationMode == UserSettings.ToggleActivationMode ? 1 : 0);

        var gameSafetyIndex = normalized.GameSafetyMode switch
        {
            GameSafetyGuard.AutoPauseMode => 1,
            GameSafetyGuard.NotifyOnlyMode => 2,
            _ => 0,
        };
        _gameSafetyModeSelect.SetItems([string.Empty, string.Empty, string.Empty], gameSafetyIndex);

        _updatingUi = false;
        UpdateTexts();
        RefreshPreview();
    }

    private void UpdateTexts()
    {
        var text = Localizer.Get(Language);
        var isEnglish = Language == Localizer.English;
        var selectedActivationIndex = Math.Max(0, _activationModeSelect.SelectedIndex);
        var selectedGameSafetyIndex = Math.Max(0, _gameSafetyModeSelect.SelectedIndex);

        Text = text.SettingsTitle;
        _brandTitle.Text = isEnglish ? "PierceView" : "寸镜";
        _brandSubtitle.Text = isEnglish
            ? $"v{Program.GetProductVersion()} · GPU"
            : $"PierceView v{Program.GetProductVersion()}";
        _navPortal.Text = text.NavPortalLabel;
        _navHotkeySafety.Text = text.NavHotkeyAndSafetyLabel;
        _navAboutUpdates.Text = text.NavAboutAndUpdatesLabel;
        UpdatePageHeaderTitle();

        _sizeCardTitle.Text = text.CardPortalSizeTitle;
        _previewCardTitle.Text = text.CardPreviewTitle;
        _hotkeyCardTitle.Text = text.CardHotkeyTitle;
        _gameSafetyCardTitle.Text = text.CardGameSafetyTitle;
        _generalCardTitle.Text = text.CardGeneralTitle;
        _updatesCardTitle.Text = text.CardUpdatesTitle;

        _rectangleSizeLabel.Text = text.RectangleSizeLabel;
        _rectangleSizeHint.Text = text.RectangleSizeHint;
        _featherWidthLabel.Text = text.FeatherWidthLabel;
        _featherWidthHint.Text = text.FeatherWidthHint;
        _previewHintLabel.Text = text.PreviewHint;

        _hotkeyLabel.Text = text.HotkeyLabel;
        _captureHotkeyButton.Text = _capturingHotkey
            ? text.HotkeyCapturingButton
            : text.HotkeyCaptureButton;
        _hotkeyHint.Text = text.HotkeyHint;
        _activationModeLabel.Text = text.ActivationModeLabel;
        _activationModeHint.Text = text.ActivationModeHint;

        _gameSafetyModeLabel.Text = text.GameSafetyModeLabel;
        _gameSafetyHint.Text = text.GameSafetyHint;

        _updatingUi = true;
        _quickLanguageSwitch.IsEnglish = isEnglish;
        _activationModeSelect.SetItems(
            [text.HoldModeOption, text.ToggleModeOption],
            selectedActivationIndex);
        _gameSafetyModeSelect.SetItems(
            [
                text.GameSafetyAutoExitOption,
                text.GameSafetyAutoPauseOption,
                text.GameSafetyNotifyOnlyOption
            ],
            selectedGameSafetyIndex);
        RebuildHotkeyDropdown();
        _updatingUi = false;

        _languageLabel.Text = text.LanguageLabel;
        _showReadyTipLabel.Text = text.ShowReadyTipOption;
        _checkUpdatesStartupLabel.Text = text.CheckUpdatesStartupOption;
        _openStartupFolderButton.Text = text.OpenStartupFolderButton;
        _openStartupFolderHint.Text = text.OpenStartupFolderHint;
        _previewPanel.IsEnglish = isEnglish;
        _previewPanel.Invalidate();

        _versionStatusLabel.Text = $"{text.CurrentVersionPrefix}v{Program.GetProductVersion()}";
        UpdateBackendStatusText();
        _checkUpdatesButton.Text = text.CheckUpdatesButton;
        _feedbackButton.Text = text.FeedbackButton;
        _copyDiagnosticsButton.Text = text.CopyDiagnosticsButton;

        _saveButton.Text = text.Save;
        _cancelButton.Text = text.Cancel;

        _rectangleWidthInput.AccessibleName = text.RectangleSizeLabel + " width";
        _rectangleHeightInput.AccessibleName = text.RectangleSizeLabel + " height";
        _featherWidthInput.AccessibleName = text.FeatherWidthLabel;
        _hotkeySelect.AccessibleName = text.HotkeyLabel;
        _activationModeSelect.AccessibleName = text.ActivationModeLabel;
        _gameSafetyModeSelect.AccessibleName = text.GameSafetyModeLabel;
        _languageSelect.AccessibleName = text.LanguageLabel;
    }

    private void RebuildHotkeyDropdown()
    {
        _hotkeyValues.Clear();
        var labels = new List<string>();
        var matchedIndex = -1;
        foreach (var preset in HotkeyCatalog.Presets)
        {
            if (preset.VirtualKey == _selectedHotkeyVk)
            {
                matchedIndex = _hotkeyValues.Count;
            }

            _hotkeyValues.Add(preset.VirtualKey);
            labels.Add(
                Language == Localizer.English
                    ? preset.EnglishLabel
                    : preset.ChineseLabel);
        }

        if (matchedIndex < 0)
        {
            matchedIndex = _hotkeyValues.Count;
            _hotkeyValues.Add(_selectedHotkeyVk);
            labels.Add(HotkeyCatalog.FormatVirtualKey(_selectedHotkeyVk, Language));
        }

        _hotkeySelect.SetItems(labels, matchedIndex);
    }

    private void SelectHotkeyValue(int virtualKey)
    {
        _selectedHotkeyVk = virtualKey;
        _updatingUi = true;
        RebuildHotkeyDropdown();
        _updatingUi = false;
    }

    private void ToggleHotkeyCapture()
    {
        if (_capturingHotkey)
        {
            EndHotkeyCapture();
            return;
        }

        _capturingHotkey = true;
        _captureHotkeyButton.Text = Localizer.Get(Language).HotkeyCapturingButton;
    }

    private void EndHotkeyCapture()
    {
        _capturingHotkey = false;
        _captureHotkeyButton.Text = Localizer.Get(Language).HotkeyCaptureButton;
    }

    private void UpdateBackendStatusText()
    {
        var text = Localizer.Get(Language);
        var fullLabel = _getBackendStatusLabel?.Invoke(Language) ?? text.BackendGpuReady;
        _backendStatusLabel.Text = $"{text.CurrentBackendPrefix}{fullLabel}";

        var isCpu = fullLabel.Contains("CPU", StringComparison.OrdinalIgnoreCase);
        var compactLabel = Language == Localizer.English
            ? (isCpu ? "CPU Fallback" : "GPU 4-Layer Ready")
            : (isCpu ? "CPU 单层回退" : "GPU 四层就绪");
        _sidebarBackendPill.SetStatus(compactLabel, !isCpu);
    }

    private void OnGeometryInputChanged()
    {
        UpdateFeatherMaximum();
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        _previewPanel.PortalWidth = _rectangleWidthInput.Value;
        _previewPanel.PortalHeight = _rectangleHeightInput.Value;
        _previewPanel.FeatherWidth = _featherWidthInput.Value;
        _previewPanel.IsEnglish = Language == Localizer.English;
        _previewPanel.Invalidate();
    }

    private void UpdateFeatherMaximum()
    {
        var geometryLimit = Math.Min(
            (_rectangleWidthInput.Value - 1) / 2,
            (_rectangleHeightInput.Value - 1) / 2);
        var maximum = Math.Min(UserSettings.MaximumFeatherWidth, geometryLimit);
        _featherWidthInput.Maximum = maximum;
        _featherSlider.Maximum = Math.Max(UserSettings.MinimumFeatherWidth + 1, maximum);
    }

    private async Task RunManualUpdateCheckAsync()
    {
        var text = Localizer.Get(Language);
        _checkUpdatesButton.Enabled = false;
        _checkUpdatesButton.Text = text.CheckingUpdatesButton;
        try
        {
            if (_checkUpdatesAction is not null)
            {
                await _checkUpdatesAction(Language);
            }
            else
            {
                _ = FeedbackHelper.TryOpenOfficialUrl(UpdateChecker.ReleasesPageUrl);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                _checkUpdatesButton.Text = Localizer.Get(Language).CheckUpdatesButton;
                _checkUpdatesButton.Enabled = true;
            }
        }
    }

    private void OnFeedbackClicked()
    {
        if (_openFeedbackAction is not null)
        {
            _openFeedbackAction(Language);
            return;
        }

        var draft = BuildDraftSettings();
        var url = FeedbackHelper.BuildFeedbackIssueUrl(
            Program.GetProductVersion(),
            _getBackendStatusLabel?.Invoke(Language) ?? "GPU/WGC",
            draft,
            Language);
        _ = FeedbackHelper.TryOpenOfficialUrl(url);
    }

    private void OnCopyDiagnosticsClicked()
    {
        var draft = BuildDraftSettings();
        var diagnostics = _buildDiagnosticsText?.Invoke(draft) ??
                          FeedbackHelper.BuildSanitizedDiagnostics(
                              Program.GetProductVersion(),
                              _getBackendStatusLabel?.Invoke(Language) ?? "GPU/WGC",
                              draft);
        try
        {
            Clipboard.SetText(diagnostics);
            _feedbackStatusLabel.Text = Localizer.Get(Language).DiagnosticsCopiedStatus;
        }
        catch
        {
            // Clipboard may be locked by another application.
        }
    }

    private UserSettings BuildDraftSettings() =>
        _initialSettings with
        {
            Language = Language,
            PortalMode = UserSettings.RectangleMode,
            RectangleWidth = _rectangleWidthInput.Value,
            RectangleHeight = _rectangleHeightInput.Value,
            FeatherWidth = _featherWidthInput.Value,
            HotkeyVirtualKey = _selectedHotkeyVk,
            ActivationMode = ActivationMode,
            ShowReadyNotification = _showReadyTipToggle.Checked,
            CheckUpdatesOnStartup = _checkUpdatesStartupToggle.Checked,
            GameSafetyMode = GameSafetyMode
        };

    private void SaveAndClose()
    {
        EndHotkeyCapture();
        var settings = BuildDraftSettings();
        if (!_saveSettings(settings))
        {
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed class StatusPill : Control
    {
        private readonly UiPalette _palette;
        private string _label = string.Empty;
        private bool _healthy = true;

        internal StatusPill(UiPalette palette)
        {
            _palette = palette;
            DoubleBuffered = true;
        }

        internal void SetStatus(string label, bool healthy)
        {
            _label = label;
            _healthy = healthy;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_palette.SidebarBg);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiPalette.CreateRoundedPath(rect, Height * 0.45f);
            using var bg = new SolidBrush(_palette.ControlBg);
            using var border = new Pen(_palette.Divider, 1f);
            g.FillPath(bg, path);
            g.DrawPath(border, path);

            var dotSize = 7f;
            var dotY = (Height - dotSize) * 0.5f;
            using var dotBrush = new SolidBrush(_healthy ? _palette.StatusOk : _palette.StatusWarn);
            g.FillEllipse(dotBrush, 12f, dotY, dotSize, dotSize);

            TextRenderer.DrawText(
                g,
                _label,
                Font,
                new Rectangle(24, 0, Width - 30, Height),
                _palette.TextSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    private sealed class PortalPreviewPanel : Panel
    {
        private readonly UiPalette _palette;

        internal PortalPreviewPanel(UiPalette palette)
        {
            _palette = palette;
            DoubleBuffered = true;
        }

        internal int PortalWidth { get; set; } = UserSettings.DefaultRectangleWidth;

        internal int PortalHeight { get; set; } = UserSettings.DefaultRectangleHeight;

        internal int FeatherWidth { get; set; } = UserSettings.DefaultFeatherWidth;

        internal bool IsEnglish { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_palette.CardBg);

            var bgRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var bgPath = UiPalette.CreateRoundedPath(bgRect, 10f);
            using var bgBrush = new LinearGradientBrush(
                ClientRectangle,
                Color.FromArgb(24, 23, 20),
                Color.FromArgb(14, 13, 12),
                20f);
            g.FillPath(bgBrush, bgPath);

            // Subtle simulated foreground workspace lines
            using var linePen = new Pen(Color.FromArgb(22, 255, 255, 255), 2f);
            for (var y = 18; y < Height - 18; y += 18)
            {
                g.DrawLine(linePen, 16, y, 74 + ((y * 5) % 44), y);
                g.DrawLine(linePen, Width - 88, y, Width - 18, y);
            }

            // Reserve comfortable vertical room for bottom badge
            var badgeBand = 32f;
            var availableW = Math.Max(60f, Width - 48f);
            var availableH = Math.Max(48f, Height - badgeBand - 24f);
            var aspect = (float)PortalWidth / Math.Max(1, PortalHeight);
            var sizeFactor = Math.Clamp(
                Math.Max(
                    (float)PortalWidth / UserSettings.MaximumRectangleWidth,
                    (float)PortalHeight / UserSettings.MaximumRectangleHeight),
                0.35f,
                1f);
            var maxBoxW = availableW * (0.48f + 0.44f * sizeFactor);
            var maxBoxH = availableH * (0.52f + 0.44f * sizeFactor);

            var drawW = maxBoxW;
            var drawH = drawW / aspect;
            if (drawH > maxBoxH)
            {
                drawH = maxBoxH;
                drawW = drawH * aspect;
            }

            if (drawW > availableW)
            {
                drawW = availableW;
                drawH = drawW / aspect;
            }

            var x = (Width - drawW) * 0.5f;
            var yPos = ((Height - badgeBand) - drawH) * 0.5f + 4f;
            var radius = Math.Clamp(Math.Min(drawW, drawH) / 6f, 6f, Math.Min(drawW, drawH) * 0.42f);
            var featherSteps = FeatherWidth > 0 ? 6 : 1;
            var maxGlow = Math.Min(14f, FeatherWidth * 0.18f);

            for (var step = featherSteps; step >= 1; step--)
            {
                var expand = maxGlow * (step / (float)featherSteps);
                var alpha = FeatherWidth > 0
                    ? (int)(22 + (178f * (1f - (step - 1f) / featherSteps)))
                    : 230;
                var rect = new RectangleF(x - expand * 0.5f, yPos - expand * 0.5f, drawW + expand, drawH + expand);
                using var path = UiPalette.CreateRoundedPath(rect, radius);
                using var brush = new SolidBrush(Color.FromArgb(
                    Math.Clamp(alpha, 16, 235),
                    244, 239, 228));
                g.FillPath(brush, path);
            }

            var portalRect = new RectangleF(x, yPos, drawW, drawH);
            using var portalPath = UiPalette.CreateRoundedPath(portalRect, radius);
            var oldClip = g.Clip;
            g.SetClip(portalPath);

            // Simulated -3 / -2 / -1 multilayer stack inside the portal
            using (var l3 = new SolidBrush(Color.FromArgb(245, 236, 216)))
            {
                g.FillRectangle(l3, portalRect);
            }

            using (var l2 = new SolidBrush(Color.FromArgb(38, 44, 56)))
            {
                g.FillRectangle(l2, x + drawW * 0.46f, yPos, drawW * 0.56f, drawH * 0.62f);
            }

            using (var l1 = new SolidBrush(Color.FromArgb(250, 248, 242)))
            {
                g.FillRectangle(l1, x, yPos + drawH * 0.22f, drawW * 0.66f, drawH * 0.80f);
            }

            using (var l1Bar = new SolidBrush(Color.FromArgb(236, 231, 220)))
            {
                g.FillRectangle(l1Bar, x, yPos + drawH * 0.22f, drawW * 0.66f, Math.Max(8f, drawH * 0.14f));
            }

            g.Clip = oldClip;

            using var portalBorder = new Pen(Color.FromArgb(170, _palette.Accent), 1.25f);
            g.DrawPath(portalBorder, portalPath);

            // Dimension badge cleanly centered at bottom
            var label = IsEnglish
                ? $"{PortalWidth} × {PortalHeight} px  ·  Feather {FeatherWidth} px"
                : $"{PortalWidth} × {PortalHeight} px  ·  羽化 {FeatherWidth} px";
            using var badgeFont = new Font("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Point);
            var measured = TextRenderer.MeasureText(label, badgeFont);
            var badgeW = Math.Min(Width - 20, measured.Width + 24);
            var badgeH = Math.Max(20, measured.Height + 6);
            var badgeRect = new Rectangle((Width - badgeW) / 2, Height - badgeH - 6, badgeW, badgeH);
            using var badgeBg = new SolidBrush(Color.FromArgb(196, 20, 19, 17));
            using var badgePath = UiPalette.CreateRoundedPath(badgeRect, badgeH * 0.5f);
            g.FillPath(badgeBg, badgePath);
            TextRenderer.DrawText(
                g,
                label,
                badgeFont,
                badgeRect,
                Color.FromArgb(240, 214, 158),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
