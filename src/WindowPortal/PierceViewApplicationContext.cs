namespace WindowPortal;

internal sealed class PierceViewApplicationContext : ApplicationContext
{
    private const int DefaultPollMilliseconds = 16;
    private const int GameSafetyPollMilliseconds = 3000;

    private readonly UserSettingsStore _settingsStore;
    private readonly PortalRuntime _runtime = new();
    private readonly Control _uiDispatcher = new();
    private readonly Icon _applicationIcon;
    private readonly ContextMenuStrip _trayMenu = new();
    private readonly ToolStripMenuItem _backendStatusItem = new();
    private readonly ToolStripMenuItem _toggleItem = new();
    private readonly ToolStripMenuItem _restoreWindowsItem = new();
    private readonly ToolStripMenuItem _settingsItem = new();
    private readonly ToolStripMenuItem _checkUpdatesItem = new();
    private readonly ToolStripMenuItem _feedbackItem = new();
    private readonly ToolStripMenuItem _helpItem = new();
    private readonly ToolStripMenuItem _exitItem = new();
    private readonly NotifyIcon _notifyIcon;
    private readonly int _pollMilliseconds;
    private readonly EventWaitHandle? _showSettingsSignal;
    private readonly RegisteredWaitHandle? _showSettingsWaitHandle;
    private readonly CancellationTokenSource _lifetimeCts = new();
    private UserSettings _settings;
    private SettingsForm? _settingsForm;
    private WelcomeOnboardingForm? _onboardingForm;
    private System.Windows.Forms.Timer? _readyTipTimer;
    private System.Windows.Forms.Timer? _autoExitTimer;
    private System.Windows.Forms.Timer? _gameSafetyTimer;
    private ReleaseInfo? _pendingUpdateRelease;
    private bool _runtimeEnabled;
    private bool _pausedByGameSafety;
    private bool _gameSafetyCheckInFlight;
    private bool _residentAntiCheatWarned;
    private string? _lastNotifiedGameSource;
    private bool _exiting;

    internal PierceViewApplicationContext(
        UserSettingsStore settingsStore,
        UserSettings settings,
        bool firstRun,
        int pollMilliseconds = DefaultPollMilliseconds,
        int? autoExitMilliseconds = null,
        EventWaitHandle? showSettingsSignal = null)
    {
        _settingsStore = settingsStore;
        _settings = settings.Normalize();
        _pollMilliseconds = pollMilliseconds;
        _showSettingsSignal = showSettingsSignal;
        _applicationIcon = BrandResources.LoadApplicationIcon();

        _ = _uiDispatcher.Handle;
        _runtime.ErrorOccurred += OnRuntimeError;
        _runtime.GeometryResized += OnRuntimeGeometryResized;

        _backendStatusItem.Enabled = false;
        _toggleItem.Click += (_, _) => ToggleRuntime();
        _restoreWindowsItem.Click += (_, _) => RestoreAllWindowsNow();
        _settingsItem.Click += (_, _) => ShowSettings();
        _checkUpdatesItem.Click += async (_, _) => await CheckForUpdatesInteractiveAsync(_settings.Language);
        _feedbackItem.Click += (_, _) => OpenFeedback(_settings.Language);
        _helpItem.Click += (_, _) => ShowHelp();
        _exitItem.Click += (_, _) => ExitApplication();
        _trayMenu.Opening += (_, _) => UpdateBackendStatusMenu();
        _trayMenu.Items.AddRange(
        [
            _backendStatusItem,
            new ToolStripSeparator(),
            _toggleItem,
            _restoreWindowsItem,
            new ToolStripSeparator(),
            _settingsItem,
            _checkUpdatesItem,
            _feedbackItem,
            _helpItem,
            new ToolStripSeparator(),
            _exitItem
        ]);

        _notifyIcon = new NotifyIcon
        {
            Icon = _applicationIcon,
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => ShowSettings();
        _notifyIcon.BalloonTipClicked += (_, _) =>
        {
            if (_pendingUpdateRelease is not null)
            {
                ShowUpdateAvailableDialog(_pendingUpdateRelease, _settings.Language);
            }
        };

        if (_showSettingsSignal is not null)
        {
            _showSettingsWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _showSettingsSignal,
                (_, timedOut) =>
                {
                    if (!timedOut)
                    {
                        PostToUi(ShowSettings);
                    }
                },
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }

        ApplyLanguage();
        StartRuntime();

        if (firstRun)
        {
            PersistFirstRunDefaults();
        }

        if (autoExitMilliseconds is { } delay)
        {
            // Keep tray smoke test strictly headless with zero popups or network calls.
            ExitAfter(delay);
        }
        else
        {
            if (firstRun)
            {
                ShowOnboardingDelayed();
            }
            else if (_runtimeEnabled && _settings.ShowReadyNotification)
            {
                ShowReadyTip();
            }

            StartGameSafetyMonitor();
            if (_settings.CheckUpdatesOnStartup)
            {
                _ = RunStartupUpdateCheckAsync(_lifetimeCts.Token);
            }
        }
    }

    protected override void ExitThreadCore()
    {
        Cleanup();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Cleanup();
        }

        base.Dispose(disposing);
    }

    private void ToggleRuntime()
    {
        _pausedByGameSafety = false;
        if (_runtimeEnabled)
        {
            PauseRuntime();
        }
        else
        {
            StartRuntime();
            if (_runtimeEnabled && _settings.ShowReadyNotification)
            {
                ShowReadyTip();
            }
        }
    }

    private void RestoreAllWindowsNow()
    {
        var wasRunning = _runtimeEnabled;
        if (wasRunning)
        {
            _ = _runtime.Stop();
            _runtimeEnabled = false;
        }

        _ = SessionRecoveryLedger.RecoverOrphanedSessionIfAny();
        if (wasRunning && !_pausedByGameSafety)
        {
            StartRuntime();
        }
        else
        {
            ApplyLanguage();
        }

        var text = Localizer.Get(_settings.Language);
        _notifyIcon.ShowBalloonTip(
            3000,
            text.TrayRestoreWindows,
            text.RestoreWindowsDoneBody,
            ToolTipIcon.Info);
    }

    private void StartRuntime()
    {
        try
        {
            _runtime.Start(
                _settings.CreateMultilayerGeometry(),
                _pollMilliseconds,
                _settings.HotkeyVirtualKey,
                _settings.ActivationMode ?? UserSettings.HoldActivationMode);
            _runtimeEnabled = true;
        }
        catch (Exception exception)
        {
            _runtimeEnabled = false;
            ShowRuntimeError(exception.Message);
        }

        ApplyLanguage();
    }

    private void PauseRuntime()
    {
        _runtimeEnabled = !_runtime.Stop();
        ApplyLanguage();
    }

    private void ShowOnboardingDelayed()
    {
        var timer = new System.Windows.Forms.Timer { Interval = 250 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            if (_exiting)
            {
                return;
            }

            _onboardingForm = new WelcomeOnboardingForm(
                _settings.Language,
                _applicationIcon,
                ShowSettings,
                nextLang =>
                {
                    var updated = (_settings with { Language = nextLang }).Normalize();
                    _settings = updated;
                    try
                    {
                        _settingsStore.Save(updated);
                    }
                    catch
                    {
                        // Ignore transient save failures during onboarding.
                    }

                    ApplyLanguage();
                });
            _onboardingForm.FormClosed += (_, _) => _onboardingForm = null;
            _onboardingForm.Show();
            _onboardingForm.Activate();
        };
        timer.Start();
    }

    private void StartGameSafetyMonitor()
    {
        _gameSafetyTimer = new System.Windows.Forms.Timer
        {
            Interval = GameSafetyPollMilliseconds
        };
        _gameSafetyTimer.Tick += async (_, _) => await PollGameSafetyAsync();
        _gameSafetyTimer.Start();
    }

    private async Task PollGameSafetyAsync()
    {
        if (_exiting || _gameSafetyCheckInFlight)
        {
            return;
        }

        _gameSafetyCheckInFlight = true;
        try
        {
            var detection = await Task
                .Run(GameSafetyGuard.EvaluateEnvironment, _lifetimeCts.Token)
                .ConfigureAwait(false);
            PostToUi(() => ApplyGameSafetyDetection(detection));
        }
        catch
        {
            // Never let safety polling disrupt the tray app.
        }
        finally
        {
            _gameSafetyCheckInFlight = false;
        }
    }

    private void ApplyGameSafetyDetection(GameSafetyDetection detection)
    {
        if (_exiting)
        {
            return;
        }

        var text = Localizer.Get(_settings.Language);
        var mode = GameSafetyGuard.NormalizeMode(_settings.GameSafetyMode);

        if (detection.Kind == GameSafetyThreatKind.ResidentAntiCheat)
        {
            if (!_residentAntiCheatWarned)
            {
                _residentAntiCheatWarned = true;
                _notifyIcon.ShowBalloonTip(
                    4500,
                    text.GameResidentAntiCheatTitle,
                    string.Format(text.GameResidentAntiCheatBodyTemplate, detection.SourceName),
                    ToolTipIcon.Info);
            }

            if (_pausedByGameSafety)
            {
                ResumeAfterGameSafety(text);
            }

            _lastNotifiedGameSource = null;
            return;
        }

        if (!detection.RequiresActiveAvoidance)
        {
            _lastNotifiedGameSource = null;
            if (_pausedByGameSafety)
            {
                ResumeAfterGameSafety(text);
            }

            return;
        }

        if (mode == GameSafetyGuard.AutoExitMode)
        {
            _gameSafetyTimer?.Stop();
            _ = _runtime.Stop();
            _runtimeEnabled = false;
            _ = SessionRecoveryLedger.RecoverOrphanedSessionIfAny();
            ApplyLanguage();
            _notifyIcon.ShowBalloonTip(
                4500,
                text.GameAutoExitBalloonTitle,
                string.Format(text.GameAutoExitBalloonBodyTemplate, detection.SourceName),
                ToolTipIcon.Warning);
            ExitAfter(1600);
            return;
        }

        if (mode == GameSafetyGuard.AutoPauseMode)
        {
            if (_runtimeEnabled)
            {
                _ = _runtime.Stop();
                _runtimeEnabled = false;
                _pausedByGameSafety = true;
                ApplyLanguage();
            }

            if (!string.Equals(_lastNotifiedGameSource, detection.SourceName, StringComparison.OrdinalIgnoreCase))
            {
                _lastNotifiedGameSource = detection.SourceName;
                _notifyIcon.ShowBalloonTip(
                    4500,
                    text.GameAutoPauseBalloonTitle,
                    string.Format(text.GameAutoPauseBalloonBodyTemplate, detection.SourceName),
                    ToolTipIcon.Warning);
            }

            return;
        }

        // Notify-only mode (WindowRegionController still blocks editing game windows)
        if (!string.Equals(_lastNotifiedGameSource, detection.SourceName, StringComparison.OrdinalIgnoreCase))
        {
            _lastNotifiedGameSource = detection.SourceName;
            _notifyIcon.ShowBalloonTip(
                4500,
                text.GameAutoPauseBalloonTitle,
                string.Format(text.GameNotifyOnlyBodyTemplate, detection.SourceName),
                ToolTipIcon.Warning);
        }
    }

    private void ResumeAfterGameSafety(UiText text)
    {
        _pausedByGameSafety = false;
        StartRuntime();
        if (_runtimeEnabled)
        {
            _notifyIcon.ShowBalloonTip(
                3000,
                text.FirstRunTitle,
                text.GameResumedBalloonBody,
                ToolTipIcon.Info);
        }
    }

    private void ShowSettings()
    {
        if (_exiting)
        {
            return;
        }

        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.ShowAndActivate();
            return;
        }

        _settingsForm = new SettingsForm(
            _settings,
            _applicationIcon,
            SaveSettings,
            CheckForUpdatesInteractiveAsync,
            OpenFeedback,
            GetBackendStatusLabel,
            draft => FeedbackHelper.BuildSanitizedDiagnostics(
                Program.GetProductVersion(),
                GetBackendStatusLabel(draft.Language),
                draft));
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.ShowAndActivate();
    }

    private bool SaveSettings(UserSettings settings)
    {
        var normalized = settings.Normalize();
        var previous = _settings;
        try
        {
            _settingsStore.Save(normalized);
            _settings = normalized;
        }
        catch
        {
            _settings = previous;
            var text = Localizer.Get(normalized.Language);
            MessageBox.Show(
                text.SettingsSaveFailed,
                text.SettingsTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return false;
        }

        if (_runtimeEnabled)
        {
            _runtime.UpdateConfiguration(
                _settings.CreateMultilayerGeometry(),
                _settings.HotkeyVirtualKey,
                _settings.ActivationMode ?? UserSettings.HoldActivationMode);
        }

        ApplyLanguage();
        return true;
    }

    private void OnRuntimeGeometryResized(PortalGeometry resizedGeometry)
    {
        PostToUi(() =>
        {
            if (_exiting)
            {
                return;
            }

            var updated = (_settings with
            {
                PortalMode = UserSettings.RectangleMode,
                RectangleWidth = resizedGeometry.FrameWidth,
                RectangleHeight = resizedGeometry.FrameHeight,
                FeatherWidth = resizedGeometry.FeatherWidth
            }).Normalize();
            _settings = updated;
            try
            {
                _settingsStore.Save(updated);
            }
            catch
            {
                // Ignore transient file contention during live resize.
            }
        });
    }

    private string GetBackendStatusLabel(string? language)
    {
        var text = Localizer.Get(language);
        return _runtime.BackendState switch
        {
            1 => text.BackendGpuActive,
            2 => text.BackendCpuFallback,
            _ => text.BackendGpuReady,
        };
    }

    private void UpdateBackendStatusMenu()
    {
        var text = Localizer.Get(_settings.Language);
        _backendStatusItem.Text = $"{text.CurrentBackendPrefix}{GetBackendStatusLabel(_settings.Language)}";
    }

    private async Task RunStartupUpdateCheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), cancellationToken).ConfigureAwait(false);
            var currentVersion = Program.GetProductVersion();
            var result = await UpdateChecker
                .CheckLatestReleaseAsync(currentVersion, cancellationToken)
                .ConfigureAwait(false);
            if (!result.Succeeded || !result.UpdateAvailable || result.LatestRelease is null)
            {
                return;
            }

            var latest = result.LatestRelease;
            if (string.Equals(
                    _settings.IgnoredUpdateVersion,
                    latest.NormalizedVersion,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            PostToUi(() =>
            {
                if (_exiting)
                {
                    return;
                }

                _pendingUpdateRelease = latest;
                var text = Localizer.Get(_settings.Language);
                _notifyIcon.ShowBalloonTip(
                    5000,
                    text.UpdateBalloonTitle,
                    string.Format(
                        text.UpdateBalloonBodyTemplate,
                        latest.TagName,
                        $"v{currentVersion}"),
                    ToolTipIcon.Info);
            });
        }
        catch
        {
            // Startup update check is strictly silent on network errors.
        }
    }

    private async Task CheckForUpdatesInteractiveAsync(string language)
    {
        var currentVersion = Program.GetProductVersion();
        var result = await UpdateChecker.CheckLatestReleaseAsync(
            currentVersion,
            _lifetimeCts.Token);
        if (_exiting)
        {
            return;
        }

        var text = Localizer.Get(language);
        if (!result.Succeeded)
        {
            var openPage = MessageBox.Show(
                string.Format(text.UpdateFailedBodyTemplate, result.ErrorMessage ?? "Network error"),
                text.UpdateTitle,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (openPage == DialogResult.Yes)
            {
                _ = FeedbackHelper.TryOpenOfficialUrl(UpdateChecker.ReleasesPageUrl);
            }

            return;
        }

        if (!result.UpdateAvailable || result.LatestRelease is null)
        {
            MessageBox.Show(
                string.Format(text.UpdateUpToDateBodyTemplate, $"v{currentVersion}"),
                text.UpdateTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        _pendingUpdateRelease = result.LatestRelease;
        ShowUpdateAvailableDialog(result.LatestRelease, language);
    }

    private void ShowUpdateAvailableDialog(ReleaseInfo release, string language)
    {
        var text = Localizer.Get(language);
        var currentVersion = $"v{Program.GetProductVersion()}";
        var summary = string.IsNullOrWhiteSpace(release.ReleaseNotes)
            ? release.TagName
            : release.ReleaseNotes;
        var message = string.Format(
            text.UpdateAvailableBodyTemplate,
            release.TagName,
            currentVersion,
            summary);

        using var dialog = new Form
        {
            Text = text.UpdateAvailableTitle,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(460, 290),
            Icon = _applicationIcon,
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular)
        };

        var dark = NativeMethods.ShouldUseDarkMode();
        if (dark)
        {
            dialog.BackColor = Color.FromArgb(26, 25, 22);
            dialog.ForeColor = Color.FromArgb(244, 240, 230);
            dialog.HandleCreated += (_, _) =>
                NativeMethods.TryApplyImmersiveDarkTitleBar(dialog.Handle, true);
        }

        var box = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            Text = message.Replace("\n", Environment.NewLine),
            BackColor = dark ? Color.FromArgb(37, 35, 31) : SystemColors.Window,
            ForeColor = dark ? Color.FromArgb(244, 240, 230) : SystemColors.ControlText,
        };

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            Padding = new Padding(16)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(box, 0, 0);

        var buttonBar = new FlowLayoutPanel
        {
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            FlowDirection = FlowDirection.RightToLeft,
            Margin = new Padding(0, 12, 0, 0)
        };

        var openBtn = new Button { Text = text.UpdateOpenReleaseButton, AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
        var ignoreBtn = new Button { Text = text.UpdateIgnoreVersionButton, AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
        var closeBtn = new Button { Text = text.UpdateCloseButton, AutoSize = true, Padding = new Padding(10, 4, 10, 4), DialogResult = DialogResult.Cancel };

        openBtn.Click += (_, _) =>
        {
            _ = FeedbackHelper.TryOpenOfficialUrl(release.ReleaseUrl);
            dialog.Close();
        };
        ignoreBtn.Click += (_, _) =>
        {
            _settings = (_settings with { IgnoredUpdateVersion = release.NormalizedVersion }).Normalize();
            try
            {
                _settingsStore.Save(_settings);
            }
            catch
            {
                // Ignore save error for dismissed version preference.
            }

            _pendingUpdateRelease = null;
            dialog.Close();
        };

        buttonBar.Controls.Add(openBtn);
        buttonBar.Controls.Add(closeBtn);
        buttonBar.Controls.Add(ignoreBtn);
        panel.Controls.Add(buttonBar, 0, 1);
        dialog.Controls.Add(panel);
        dialog.AcceptButton = openBtn;
        dialog.CancelButton = closeBtn;
        dialog.ShowDialog();
    }

    private void OpenFeedback(string language)
    {
        var url = FeedbackHelper.BuildFeedbackIssueUrl(
            Program.GetProductVersion(),
            GetBackendStatusLabel(language),
            _settings,
            language);
        _ = FeedbackHelper.TryOpenOfficialUrl(url);
    }

    private void ShowHelp()
    {
        var text = Localizer.Get(_settings.Language);
        MessageBox.Show(
            text.HelpBody,
            text.HelpTitle,
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        ExitThread();
    }

    private void ApplyLanguage()
    {
        var text = Localizer.Get(_settings.Language);
        UpdateBackendStatusMenu();
        _toggleItem.Text = _runtimeEnabled ? text.TrayPause : text.TrayStart;
        _restoreWindowsItem.Text = text.TrayRestoreWindows;
        _settingsItem.Text = text.TraySettings;
        _checkUpdatesItem.Text = text.TrayCheckUpdates;
        _feedbackItem.Text = text.TrayFeedback;
        _helpItem.Text = text.TrayHelp;
        _exitItem.Text = text.TrayExit;
        _notifyIcon.Text = _pausedByGameSafety
            ? text.TrayPausedForGame
            : _runtimeEnabled
                ? text.TrayRunning
                : text.TrayPaused;
    }

    private void OnRuntimeError(string detail)
    {
        PostToUi(() => ShowRuntimeError(detail));
    }

    private void ShowRuntimeError(string detail)
    {
        if (_exiting)
        {
            return;
        }

        var text = Localizer.Get(_settings.Language);
        var body = string.IsNullOrWhiteSpace(detail)
            ? text.PreviewUnavailableBody
            : $"{text.PreviewUnavailableBody}\n\n{detail}";
        _notifyIcon.ShowBalloonTip(
            4000,
            text.PreviewUnavailableTitle,
            body,
            ToolTipIcon.Warning);
    }

    private void PostToUi(Action action)
    {
        if (_exiting || _uiDispatcher.IsDisposed)
        {
            return;
        }

        try
        {
            _uiDispatcher.BeginInvoke(action);
        }
        catch (ObjectDisposedException)
        {
            // The tray message loop is already shutting down.
        }
        catch (InvalidOperationException)
        {
            // The tray message loop is already shutting down.
        }
    }

    private void PersistFirstRunDefaults()
    {
        try
        {
            _settingsStore.Save(_settings);
        }
        catch
        {
            // Failure is reported only when the user explicitly saves settings.
        }
    }

    private void ShowReadyTip()
    {
        _readyTipTimer?.Stop();
        _readyTipTimer?.Dispose();
        _readyTipTimer = new System.Windows.Forms.Timer { Interval = 700 };
        _readyTipTimer.Tick += (_, _) =>
        {
            _readyTipTimer?.Stop();
            _readyTipTimer?.Dispose();
            _readyTipTimer = null;
            if (_exiting || !_runtimeEnabled)
            {
                return;
            }

            var text = Localizer.Get(_settings.Language);
            var keyLabel = HotkeyCatalog.FormatVirtualKey(
                _settings.HotkeyVirtualKey,
                _settings.Language);
            var actionPhrase = _settings.ActivationMode == UserSettings.ToggleActivationMode
                ? (_settings.Language == Localizer.English
                    ? $"press {keyLabel}"
                    : $"按一下 {keyLabel}")
                : (_settings.Language == Localizer.English
                    ? $"hold {keyLabel}"
                    : $"按住 {keyLabel}");
            _notifyIcon.ShowBalloonTip(
                4000,
                text.FirstRunTitle,
                string.Format(text.FirstRunBodyTemplate, actionPhrase),
                ToolTipIcon.Info);
        };
        _readyTipTimer.Start();
    }

    private void ExitAfter(int milliseconds)
    {
        _autoExitTimer?.Stop();
        _autoExitTimer?.Dispose();
        _autoExitTimer = new System.Windows.Forms.Timer { Interval = milliseconds };
        _autoExitTimer.Tick += (_, _) =>
        {
            _autoExitTimer?.Stop();
            _autoExitTimer?.Dispose();
            _autoExitTimer = null;
            ExitApplication();
        };
        _autoExitTimer.Start();
    }

    private void Cleanup()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _lifetimeCts.Cancel();
        _showSettingsWaitHandle?.Unregister(null);
        _gameSafetyTimer?.Stop();
        _gameSafetyTimer?.Dispose();
        _gameSafetyTimer = null;
        _runtime.ErrorOccurred -= OnRuntimeError;
        _runtime.GeometryResized -= OnRuntimeGeometryResized;
        _runtime.Dispose();
        _readyTipTimer?.Stop();
        _readyTipTimer?.Dispose();
        _readyTipTimer = null;
        _autoExitTimer?.Stop();
        _autoExitTimer?.Dispose();
        _autoExitTimer = null;
        _onboardingForm?.Close();
        _onboardingForm = null;
        _settingsForm?.Close();
        _settingsForm = null;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _trayMenu.Dispose();
        _applicationIcon.Dispose();
        _uiDispatcher.Dispose();
        _lifetimeCts.Dispose();
    }
}
