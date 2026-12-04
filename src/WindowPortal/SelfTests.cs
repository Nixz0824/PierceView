namespace WindowPortal;

internal static class SelfTests
{
    internal static int Run()
    {
        var failures = new List<string>();
        var total = 0;

        Check("默认参数", () =>
        {
            var options = PortalOptions.Parse([]);
            return options.Radius == 180 && options.PollMilliseconds == 16;
        }, failures, ref total);

        Check("参数覆盖", () =>
        {
            var options = PortalOptions.Parse(
                ["--radius", "240", "--poll-ms", "8"]);
            return options.Radius == 240 && options.PollMilliseconds == 8;
        }, failures, ref total);

        Check("GPU 探针独占模式", () =>
        {
            var options = PortalOptions.Parse(["--gpu-probe"]);
            return options.GpuProbe &&
                   Throws<ArgumentException>(() =>
                       PortalOptions.Parse(["--gpu-probe", "--self-test"]));
        }, failures, ref total);

        Check("GPU 闭环测试参数", () =>
        {
            var options = PortalOptions.Parse(
                ["--gpu-smoke-hwnd", "0x1234", "--probe-duration-ms", "900"]);
            return options.GpuSmokeWindow == 0x1234 &&
                   options.ProbeDurationMilliseconds == 900;
        }, failures, ref total);

        Check("GPU 透视渲染测试参数", () =>
        {
            var options = PortalOptions.Parse(
                ["--gpu-portal-smoke-hwnd", "4660"]);
            return options.GpuPortalSmokeWindow == 0x1234;
        }, failures, ref total);

        Check("GPU 固定虚拟屏幕坐标", () =>
        {
            var canvas = GpuPortalOverlay.CreateVirtualCanvasBounds(
                new System.Drawing.Rectangle(-1920, -240, 4480, 1680));
            var local = GpuPortalOverlay.ToCanvasCoordinates(
                canvas,
                new NativeMethods.Point(120, 860));
            return canvas == new NativeMethods.Rect(-1920, -240, 2560, 1440) &&
                   local == new NativeMethods.Point(2040, 1100);
        }, failures, ref total);

        Check("多层固定位置探测参数", () =>
        {
            var options = PortalOptions.Parse(
                ["--multilayer-probe-hwnd", "0x1234"]);
            return options.ProbeWindow == 0x1234 && options.MultilayerProbe;
        }, failures, ref total);

        Check("深层点击提升探测参数", () =>
        {
            var options = PortalOptions.Parse(
                ["--promotion-probe-hwnd", "0x1234"]);
            return options.ProbeWindow == 0x1234 &&
                   options.PromotionProbe &&
                   !options.MultilayerProbe;
        }, failures, ref total);

        Check("多层来源按 Z-order 截止到四层", () =>
        {
            var portal = new NativeMethods.Rect(100, 100, 500, 400);
            var candidates = Enumerable.Range(1, 6)
                .Select(index => new MultilayerWindowResolver.WindowCandidate(
                    index,
                    new NativeMethods.Rect(100, 100, 500, 400),
                    IsVisible: true,
                    IsMinimized: false,
                    IsCloaked: false,
                    IsToolWindow: false,
                    IsChildWindow: false));
            var selected = MultilayerWindowResolver.SelectCandidates(
                candidates,
                portal);
            return selected.Select(candidate => candidate.Handle)
                .SequenceEqual(new nint[] { 1, 2, 3, 4 });
        }, failures, ref total);

        Check("多层来源过滤不可见与不相交窗口", () =>
        {
            var portal = new NativeMethods.Rect(100, 100, 500, 400);
            var candidates = new[]
            {
                new MultilayerWindowResolver.WindowCandidate(
                    1, new NativeMethods.Rect(0, 0, 50, 50),
                    true, false, false, false, false),
                new MultilayerWindowResolver.WindowCandidate(
                    2, portal, true, true, false, false, false),
                new MultilayerWindowResolver.WindowCandidate(
                    3, portal, true, false, true, false, false),
                new MultilayerWindowResolver.WindowCandidate(
                    4, portal, true, false, false, true, false),
                new MultilayerWindowResolver.WindowCandidate(
                    5, portal, true, false, false, false, true),
                new MultilayerWindowResolver.WindowCandidate(
                    6, new NativeMethods.Rect(450, 350, 700, 600),
                    true, false, false, false, false),
            };
            var selected = MultilayerWindowResolver.SelectCandidates(
                candidates,
                portal);
            return selected.Count == 1 && selected[0].Handle == 6;
        }, failures, ref total);

        Check("深层来源提升为新 -1 且其余层顺序不变", () =>
        {
            var initial = new nint[] { 1, 2, 3, 4 };
            var reordered = MultilayerWindowResolver.PromoteToFront(
                initial,
                (nint)3);
            var returned = MultilayerWindowResolver.PromoteToFront(
                reordered,
                (nint)1);
            return reordered.SequenceEqual(new nint[] { 3, 1, 2, 4 }) &&
                   returned.SequenceEqual(new nint[] { 1, 3, 2, 4 }) &&
                   initial.SequenceEqual(new nint[] { 1, 2, 3, 4 });
        }, failures, ref total);

        Check("失效来源补位保留已提升顺序", () =>
        {
            var current = new nint[] { 3, 1, 2, 4 };
            var reconciled = MultilayerWindowResolver.ReconcileInvalidSources(
                current,
                new HashSet<nint> { 2 },
                new nint[] { 3, 1, 5, 6, 4 });
            return reconciled.SequenceEqual(new nint[] { 3, 1, 4, 5 });
        }, failures, ref total);

        Check("动态来源忽略单次可见性抖动", () =>
        {
            return !GpuPortalOverlay.ShouldReconcileInvalidSource(
                       windowExists: true,
                       minimized: false,
                       consecutiveInvalidProbeCount: 1) &&
                   GpuPortalOverlay.ShouldReconcileInvalidSource(
                       windowExists: true,
                       minimized: false,
                       consecutiveInvalidProbeCount: 3) &&
                   GpuPortalOverlay.ShouldReconcileInvalidSource(
                       windowExists: false,
                       minimized: false,
                       consecutiveInvalidProbeCount: 1) &&
                   GpuPortalOverlay.ShouldReconcileInvalidSource(
                       windowExists: true,
                       minimized: true,
                       consecutiveInvalidProbeCount: 1);
        }, failures, ref total);

        Check("置顶宿主保持普通来源在非置顶窗口带", () =>
        {
            var host = (nint)0x1234;
            return ForegroundZOrderGuard.ChooseSourceInsertAfter(
                       host,
                       protectedIsTopmost: true,
                       sourceIsTopmost: false) == NativeMethods.HwndTop &&
                   ForegroundZOrderGuard.ChooseSourceInsertAfter(
                       host,
                       protectedIsTopmost: true,
                       sourceIsTopmost: true) == host &&
                   ForegroundZOrderGuard.ChooseSourceInsertAfter(
                       host,
                       protectedIsTopmost: false,
                       sourceIsTopmost: false) == host;
        }, failures, ref total);

        Check("来源守卫按窗口家族而非共享进程匹配", () =>
        {
            var host = (nint)0x100;
            var explorerFolder = (nint)0x200;
            var explorerChild = (nint)0x201;
            var explorerOwnedPopup = (nint)0x202;
            var taskbarFromSameProcess = (nint)0x300;
            var sources = new nint[] { explorerFolder };
            return ForegroundZOrderGuard.BelongsToCapturedWindowFamily(
                       explorerFolder,
                       explorerFolder,
                       explorerFolder,
                       sources,
                       host) &&
                   ForegroundZOrderGuard.BelongsToCapturedWindowFamily(
                       explorerChild,
                       explorerFolder,
                       explorerFolder,
                       sources,
                       host) &&
                   ForegroundZOrderGuard.BelongsToCapturedWindowFamily(
                       explorerOwnedPopup,
                       explorerOwnedPopup,
                       explorerFolder,
                       sources,
                       host) &&
                   !ForegroundZOrderGuard.BelongsToCapturedWindowFamily(
                       taskbarFromSameProcess,
                       taskbarFromSameProcess,
                       taskbarFromSameProcess,
                       sources,
                       host) &&
                   !ForegroundZOrderGuard.BelongsToCapturedWindowFamily(
                       host,
                       host,
                       host,
                       sources,
                       host);
        }, failures, ref total);

        Check("深层交换等待被提升来源新帧", () =>
        {
            return GpuPortalOverlay.ShouldHoldCompositionOrderSwitch(
                       presentedOrderSerial: 2,
                       currentOrderSerial: 3,
                       captureSerial: 41,
                       orderStartCaptureSerial: 41,
                       currentPromotedSourceFrameSerial: 8,
                       orderStartPromotedSourceFrameSerial: 8,
                       holdDeadlineExpired: false) &&
                   GpuPortalOverlay.ShouldHoldCompositionOrderSwitch(
                       presentedOrderSerial: 2,
                       currentOrderSerial: 3,
                       captureSerial: 42,
                       orderStartCaptureSerial: 41,
                       currentPromotedSourceFrameSerial: 8,
                       orderStartPromotedSourceFrameSerial: 8,
                       holdDeadlineExpired: false) &&
                   !GpuPortalOverlay.ShouldHoldCompositionOrderSwitch(
                       presentedOrderSerial: 2,
                       currentOrderSerial: 3,
                       captureSerial: 42,
                       orderStartCaptureSerial: 41,
                       currentPromotedSourceFrameSerial: 9,
                       orderStartPromotedSourceFrameSerial: 8,
                       holdDeadlineExpired: false) &&
                   !GpuPortalOverlay.ShouldHoldCompositionOrderSwitch(
                       presentedOrderSerial: 2,
                       currentOrderSerial: 3,
                       captureSerial: 41,
                       orderStartCaptureSerial: 41,
                       currentPromotedSourceFrameSerial: 8,
                       orderStartPromotedSourceFrameSerial: 8,
                       holdDeadlineExpired: true) &&
                   !GpuPortalOverlay.ShouldHoldCompositionOrderSwitch(
                       presentedOrderSerial: 3,
                       currentOrderSerial: 3,
                       captureSerial: 41,
                       orderStartCaptureSerial: 41,
                       currentPromotedSourceFrameSerial: 8,
                       orderStartPromotedSourceFrameSerial: 8,
                       holdDeadlineExpired: false);
        }, failures, ref total);

        Check(
            "十六进制窗口句柄",
            () => PortalOptions.ParseWindowHandle("0x1234") == 0x1234,
            failures,
            ref total);

        Check(
            "坐标转换",
            () => WindowRegionController.ToWindowCoordinates(
                    new NativeMethods.Rect(100, 200, 1100, 1000),
                    new NativeMethods.Point(600, 600)) ==
                new NativeMethods.Point(500, 400),
            failures,
            ref total);

        Check(
            "圆形边界",
            () => WindowRegionController.CreateHoleBounds(
                    new NativeMethods.Point(500, 400),
                    180) ==
                new NativeMethods.Rect(320, 220, 681, 581),
            failures,
            ref total);

        Check("圆形与矩形几何", () =>
        {
            var center = new NativeMethods.Point(500, 400);
            var circle = PortalGeometry.Circle(180);
            var featheredCircle = PortalGeometry.Circle(204, 24);
            var rectangle = PortalGeometry.Rectangle(420, 280);
            var featheredRectangle = PortalGeometry.Rectangle(420, 280, 24);
            return circle.CreateFrameBounds(center) ==
                       new NativeMethods.Rect(320, 220, 681, 581) &&
                   circle.CreateHitBounds(center) ==
                       new NativeMethods.Rect(320, 220, 681, 581) &&
                   circle.EffectiveHitRadius == 180 &&
                   circle.EffectiveInteractionRadius == 32 &&
				   circle.InteractionReanchorDistance == 16 &&
                   featheredCircle.CreateFrameBounds(center) ==
                       new NativeMethods.Rect(296, 196, 705, 605) &&
                   featheredCircle.CreateHitBounds(center) ==
                       new NativeMethods.Rect(320, 220, 681, 581) &&
                   featheredCircle.EffectiveHitRadius == 180 &&
                   featheredCircle.EffectiveInteractionRadius == 32 &&
                   rectangle.CreateFrameBounds(center) ==
                       new NativeMethods.Rect(290, 260, 710, 540) &&
                   rectangle.CreateHitBounds(center) ==
                       new NativeMethods.Rect(290, 260, 710, 540) &&
                   rectangle.EffectiveCornerRadius == 46 &&
                   rectangle.EffectiveHitCornerRadius == 46 &&
                   featheredRectangle.CreateFrameBounds(center) ==
                       new NativeMethods.Rect(290, 260, 710, 540) &&
                   featheredRectangle.CreateHitBounds(center) ==
                       new NativeMethods.Rect(314, 284, 686, 516) &&
                   featheredRectangle.EffectiveCornerRadius == 46 &&
                   featheredRectangle.EffectiveHitCornerRadius == 22 &&
                   rectangle.EffectiveInteractionRadius == 32 &&
                   featheredRectangle.EffectiveInteractionRadius == 32;
        }, failures, ref total);

        Check("鼠标中心锚定交互孔", () =>
        {
            var geometry = PortalGeometry.Rectangle(420, 280, 24);
            var center = new NativeMethods.Point(210, 140);
            var bounds = WindowRegionController.CreateHoleBounds(
                center,
                geometry.EffectiveInteractionRadius);
            var region = NativeMethods.CreateEllipticRgn(
                bounds.Left,
                bounds.Top,
                bounds.Right,
                bounds.Bottom);
            if (region == nint.Zero)
            {
                return false;
            }

            try
            {
                return NativeMethods.PtInRegion(region, center.X, center.Y) &&
                       NativeMethods.PtInRegion(
                           region,
                           center.X + geometry.EffectiveInteractionRadius - 2,
                           center.Y) &&
                       !NativeMethods.PtInRegion(
                           region,
                           center.X + geometry.EffectiveInteractionRadius + 2,
                           center.Y);
            }
            finally
            {
                _ = NativeMethods.DeleteObject(region);
            }
        }, failures, ref total);

		Check(
			"交互孔锚定阈值",
			() => !WindowRegionController.ShouldReanchorAperture(
				      new NativeMethods.Point(100, 100),
				      new NativeMethods.Point(115, 100),
				      16) &&
			      WindowRegionController.ShouldReanchorAperture(
				      new NativeMethods.Point(100, 100),
				      new NativeMethods.Point(116, 100),
				      16),
			failures,
			ref total);

        Check(
            "非法半径被拒绝",
            () => Throws<ArgumentException>(
                () => PortalOptions.Parse(["--radius", "0"])),
            failures,
            ref total);

        Check("设置规范化", () =>
        {
            var normalized = new UserSettings(9999, "invalid").Normalize();
            return normalized.Radius == UserSettings.MaximumRadius &&
                   normalized.Language == Localizer.Chinese;
        }, failures, ref total);

        Check("新安装默认矩形", () =>
        {
            var defaults = UserSettings.CreateDefault().Normalize();
            var geometry = defaults.CreateGeometry();
            return defaults.PortalMode == UserSettings.RectangleMode &&
                   geometry == PortalGeometry.Rectangle(
                       UserSettings.DefaultRectangleWidth,
                       UserSettings.DefaultRectangleHeight,
                       UserSettings.DefaultFeatherWidth);
        }, failures, ref total);

        Check("旧设置迁移为圆形", () => WithTemporaryStore((store, path) =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"Radius\":230,\"Language\":\"en-US\"}");
            var migrated = store.Load();
            return migrated.PortalMode == UserSettings.CircleMode &&
                   migrated.FeatherWidth == UserSettings.DefaultFeatherWidth &&
                   migrated.CreateGeometry() == PortalGeometry.Circle(254, 24);
        }), failures, ref total);

        Check("2.0 矩形设置获得默认羽化", () => WithTemporaryStore((store, path) =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(
                path,
                "{\"Radius\":180,\"Language\":\"zh-CN\",\"PortalMode\":\"rectangle\",\"RectangleWidth\":420,\"RectangleHeight\":280}");
            var migrated = store.Load();
            return migrated.FeatherWidth == UserSettings.DefaultFeatherWidth &&
                   migrated.CreateGeometry() == PortalGeometry.Rectangle(420, 280, 24);
        }), failures, ref total);

        Check("矩形设置规范化", () =>
        {
            var normalized = new UserSettings(
                180,
                Localizer.English,
                UserSettings.RectangleMode,
                1,
                9999,
                80).Normalize();
            return normalized.RectangleWidth == UserSettings.MinimumRectangleWidth &&
                   normalized.RectangleHeight == UserSettings.MaximumRectangleHeight &&
                   normalized.FeatherWidth == 79 &&
                   normalized.CreateGeometry() == PortalGeometry.Rectangle(
                       UserSettings.MinimumRectangleWidth,
                       UserSettings.MaximumRectangleHeight,
                       79);
        }, failures, ref total);

        Check(
            "中英文切换",
            () => Localizer.Get(Localizer.Chinese).HelpBody.Contains("F8") &&
                  Localizer.Get(Localizer.English).HelpBody.Contains("F8") &&
                  Localizer.NormalizeLanguage("EN-us") == Localizer.English,
            failures,
            ref total);

        Check("托盘冒烟测试参数", () =>
        {
            var options = PortalOptions.Parse(["--tray-smoke-test-ms", "750"]);
            return options.TraySmokeTestMilliseconds == 750;
        }, failures, ref total);

        Check("品牌资源与新版现代设置窗口", () =>
        {
            using var logo = BrandResources.LoadLogoBitmap();
            using var icon = BrandResources.LoadApplicationIcon();
            using var chineseForm = new SettingsForm(
                new UserSettings(UserSettings.DefaultRadius, Localizer.Chinese),
                icon,
                _ => true);
            using var englishForm = new SettingsForm(
                new UserSettings(UserSettings.DefaultRadius, Localizer.English),
                icon,
                _ => true);
            using var welcome = new WelcomeOnboardingForm(
                Localizer.Chinese,
                icon,
                () => { });
            var controls = EnumerateControls(chineseForm).ToArray();
            var quickSwitch = controls.OfType<ModernLanguageSwitch>().Single();
            var switchedOk = !quickSwitch.IsEnglish;
            quickSwitch.IsEnglish = true;
            switchedOk &= englishForm.Text.Contains("PierceView", StringComparison.Ordinal) &&
                          chineseForm.Text == englishForm.Text;
            quickSwitch.IsEnglish = false;
            switchedOk &= chineseForm.Text.Contains("寸镜", StringComparison.Ordinal);

            return logo is { Width: > 0, Height: > 0 } &&
                   switchedOk &&
                   welcome.Text.Contains("寸镜", StringComparison.Ordinal) &&
                   controls.OfType<ModernLanguageSwitch>().Count() == 1 &&
                   controls.OfType<ModernStepper>().Count() == 3 &&
                   controls.OfType<ModernSelect>().Count() == 4 &&
                   controls.OfType<ModernSlider>().Count() == 1 &&
                   controls.OfType<ModernToggleSwitch>().Count() == 2 &&
                   controls.OfType<ModernButton>().Count() >= 8;
        }, failures, ref total);

        Check("设置保存与读取（含快捷键、更新与游戏避让偏好）", () => WithTemporaryStore((store, _) =>
        {
            var expected = new UserSettings(
                230,
                Localizer.English,
                UserSettings.RectangleMode,
                520,
                340,
                30,
                NativeMethods.VkXButton1,
                UserSettings.ToggleActivationMode,
                ShowReadyNotification: false,
                CheckUpdatesOnStartup: false,
                IgnoredUpdateVersion: "2.4.0",
                GameSafetyMode: GameSafetyGuard.AutoPauseMode);
            store.Save(expected);
            return store.Exists && store.Load() == expected.Normalize();
        }), failures, ref total);

        Check("游戏与反作弊智能避让分级识别", () =>
        {
            var normal = GameSafetyGuard.EvaluateSnapshot(
                ["explorer", "chrome", "Code", "steam"],
                isD3DFullScreen: false);
            var resident = GameSafetyGuard.EvaluateSnapshot(
                ["explorer", "vgtray", "vgc"],
                isD3DFullScreen: false);
            var activeGame = GameSafetyGuard.EvaluateSnapshot(
                ["explorer", "vgc", "VALORANT-Win64-Shipping"],
                isD3DFullScreen: false);
            var antiCheat = GameSafetyGuard.EvaluateSnapshot(
                ["explorer", "EasyAntiCheat_EOS"],
                isD3DFullScreen: false);
            var fullScreen = GameSafetyGuard.EvaluateSnapshot(
                ["explorer", "SomeIndieGame"],
                isD3DFullScreen: true);
            return !normal.HasThreat &&
                   resident.Kind == GameSafetyThreatKind.ResidentAntiCheat &&
                   !resident.RequiresActiveAvoidance &&
                   activeGame.Kind == GameSafetyThreatKind.ActiveAntiCheatOrGame &&
                   activeGame.RequiresActiveAvoidance &&
                   antiCheat.Kind == GameSafetyThreatKind.ActiveAntiCheatOrGame &&
                   antiCheat.RequiresActiveAvoidance &&
                   fullScreen.Kind == GameSafetyThreatKind.D3DFullScreen &&
                   fullScreen.RequiresActiveAvoidance;
        }, failures, ref total);

        Check("多层几何保留自定义宽高与羽化", () =>
        {
            var legacy = new UserSettings(
                220,
                Localizer.Chinese,
                PortalMode: null,
                RectangleWidth: 560,
                RectangleHeight: 360,
                FeatherWidth: 32);
            var geometry = legacy.CreateMultilayerGeometry();
            return geometry == PortalGeometry.Rectangle(560, 360, 32);
        }, failures, ref total);

        Check("GPU 设备丢失异常识别", () =>
        {
            var removed = new System.Runtime.InteropServices.COMException(
                "removed",
                unchecked((int)0x887A0005));
            var reset = new System.Runtime.InteropServices.COMException(
                "reset",
                unchecked((int)0x887A0007));
            var normal = new InvalidOperationException("transient");
            return GpuPortalOverlay.IsDeviceLostException(removed) &&
                   GpuPortalOverlay.IsDeviceLostException(reset) &&
                   !GpuPortalOverlay.IsDeviceLostException(normal);
        }, failures, ref total);

        Check("更新版本语义化比对", () =>
            UpdateChecker.IsNewerVersion("2.3.0", "2.4.0") &&
            UpdateChecker.IsNewerVersion("2.3.0", "v2.3.1") &&
            UpdateChecker.IsNewerVersion("2.3.0-alpha.9", "2.3.0") &&
            !UpdateChecker.IsNewerVersion("2.3.0", "2.3.0") &&
            !UpdateChecker.IsNewerVersion("2.3.0", "2.2.9") &&
            !UpdateChecker.IsNewerVersion("2.3.0", "2.3.0-alpha.9"),
            failures,
            ref total);

        Check("Release JSON 解析与官方域名兜底", () =>
        {
            var valid = UpdateChecker.TryParseLatestReleaseJson(
                "{\"tag_name\":\"v2.4.0\",\"html_url\":\"https://github.com/Nixz0824/PierceView/releases/tag/v2.4.0\",\"body\":\"Improved GPU swap chain\"}",
                out var release);
            var untrusted = UpdateChecker.TryParseLatestReleaseJson(
                "{\"tag_name\":\"v2.4.1\",\"html_url\":\"https://evil.example/fake\",\"body\":\"x\"}",
                out var sanitized);
            return valid &&
                   release is not null &&
                   release.NormalizedVersion == "2.4.0" &&
                   release.ReleaseUrl.EndsWith("/v2.4.0", StringComparison.Ordinal) &&
                   untrusted &&
                   sanitized is not null &&
                   sanitized.ReleaseUrl == UpdateChecker.ReleasesPageUrl;
        }, failures, ref total);

        Check("脱敏诊断与问题反馈链接", () =>
        {
            var settings = UserSettings.CreateDefault();
            var diagnostics = FeedbackHelper.BuildSanitizedDiagnostics("2.3.0", "GPU/WGC", settings);
            var url = FeedbackHelper.BuildFeedbackIssueUrl("2.3.0", "GPU/WGC", settings, Localizer.Chinese);
            return diagnostics.Contains("2.3.0", StringComparison.Ordinal) &&
                   diagnostics.Contains("GPU/WGC", StringComparison.Ordinal) &&
                   url.StartsWith(FeedbackHelper.NewIssueBaseUrl, StringComparison.Ordinal);
        }, failures, ref total);

        Check("崩溃恢复账本生命周期", () =>
        {
            var path = Path.Combine(
                Path.GetTempPath(),
                "PierceView.SelfTest",
                $"ledger-{Guid.NewGuid():N}.json");
            try
            {
                SessionRecoveryLedger.WriteActiveSession(
                    new SessionRecoveryLedger.ActiveSessionRecord(
                        Environment.ProcessId,
                        0,
                        0,
                        HostTopmostApplied: false,
                        HostRegionApplied: false,
                        Sources: []),
                    path);
                var existed = File.Exists(path);
                var recovered = SessionRecoveryLedger.RecoverOrphanedSessionIfAny(path);
                return existed && recovered == 0 && !File.Exists(path);
            }
            finally
            {
                SessionRecoveryLedger.ClearActiveSession(path);
            }
        }, failures, ref total);

        Check("非法参数与越界校验", () =>
            Throws<ArgumentException>(() => PortalOptions.Parse(["--poll-ms", "1"])) &&
            Throws<ArgumentException>(() => PortalOptions.Parse(["--probe-duration-ms", "999999"])) &&
            Throws<ArgumentException>(() => PortalOptions.ParseWindowHandle("0")) &&
            Throws<ArgumentException>(() => PortalOptions.ParseWindowHandle("not-a-handle")),
            failures,
            ref total);

        Check("中英双语文案完整性", () =>
        {
            var properties = typeof(UiText).GetProperties();
            return properties.All(p =>
                !string.IsNullOrWhiteSpace(p.GetValue(UiText.Chinese) as string) &&
                !string.IsNullOrWhiteSpace(p.GetValue(UiText.English) as string));
        }, failures, ref total);

        Check("损坏设置安全回退", () => WithTemporaryStore((store, path) =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{not-json");
            return store.Load() == UserSettings.CreateDefault();
        }), failures, ref total);

        if (failures.Count == 0)
        {
            Console.WriteLine($"自检通过：{total}/{total}。");
            return 0;
        }

        Console.Error.WriteLine($"自检失败：{failures.Count} 项。");
        foreach (var failure in failures)
        {
            Console.Error.WriteLine("- " + failure);
        }

        return 1;
    }

    private static bool WithTemporaryStore(
        Func<UserSettingsStore, string, bool> assertion)
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "PierceView.SelfTest",
            Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            return assertion(new UserSettingsStore(path), path);
        }
        finally
        {
            TryDelete(Path.Combine(directory, "settings.json.tmp"));
            TryDelete(path);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory);
            }

            var parent = Path.GetDirectoryName(directory);
            if (parent is not null &&
                Directory.Exists(parent) &&
                !Directory.EnumerateFileSystemEntries(parent).Any())
            {
                Directory.Delete(parent);
            }
        }
    }

    private static void TryDelete(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static IEnumerable<Control> EnumerateControls(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            yield return control;
            foreach (var descendant in EnumerateControls(control))
            {
                yield return descendant;
            }
        }
    }

    private static void Check(
        string name,
        Func<bool> assertion,
        ICollection<string> failures,
        ref int total)
    {
        total++;
        try
        {
            if (!assertion())
            {
                failures.Add(name);
            }
        }
        catch (Exception exception)
        {
            failures.Add(name + "：" + exception.Message);
        }
    }

    private static bool Throws<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (TException)
        {
            return true;
        }
    }
}
