using System.Drawing.Drawing2D;

namespace WindowPortal;

internal readonly record struct UiPalette(
    bool Dark,
    Color WindowBg,
    Color SidebarBg,
    Color CardBg,
    Color CardBorder,
    Color TextPrimary,
    Color TextSecondary,
    Color TextMuted,
    Color Accent,
    Color AccentHover,
    Color AccentText,
    Color NavActiveBg,
    Color NavHoverBg,
    Color ControlBg,
    Color ControlHoverBg,
    Color ControlBorder,
    Color PopupBg,
    Color Divider,
    Color StatusOk,
    Color StatusWarn,
    Color CloseHoverBg)
{
    internal static UiPalette Create(bool dark) =>
        dark
            ? new UiPalette(
                Dark: true,
                WindowBg: Color.FromArgb(20, 19, 17),
                SidebarBg: Color.FromArgb(26, 25, 22),
                CardBg: Color.FromArgb(32, 30, 27),
                CardBorder: Color.FromArgb(48, 45, 40),
                TextPrimary: Color.FromArgb(244, 240, 232),
                TextSecondary: Color.FromArgb(206, 200, 190),
                TextMuted: Color.FromArgb(148, 142, 132),
                Accent: Color.FromArgb(224, 192, 132),
                AccentHover: Color.FromArgb(236, 206, 150),
                AccentText: Color.FromArgb(22, 20, 17),
                NavActiveBg: Color.FromArgb(44, 41, 35),
                NavHoverBg: Color.FromArgb(35, 33, 29),
                ControlBg: Color.FromArgb(40, 38, 34),
                ControlHoverBg: Color.FromArgb(52, 49, 44),
                ControlBorder: Color.FromArgb(64, 60, 53),
                PopupBg: Color.FromArgb(36, 34, 30),
                Divider: Color.FromArgb(42, 40, 35),
                StatusOk: Color.FromArgb(116, 224, 134),
                StatusWarn: Color.FromArgb(236, 176, 84),
                CloseHoverBg: Color.FromArgb(196, 56, 56))
            : new UiPalette(
                Dark: false,
                WindowBg: Color.FromArgb(247, 245, 240),
                SidebarBg: Color.FromArgb(239, 236, 229),
                CardBg: Color.FromArgb(255, 255, 255),
                CardBorder: Color.FromArgb(228, 223, 213),
                TextPrimary: Color.FromArgb(28, 26, 22),
                TextSecondary: Color.FromArgb(72, 68, 60),
                TextMuted: Color.FromArgb(124, 118, 108),
                Accent: Color.FromArgb(172, 124, 46),
                AccentHover: Color.FromArgb(188, 138, 56),
                AccentText: Color.FromArgb(255, 255, 255),
                NavActiveBg: Color.FromArgb(228, 222, 210),
                NavHoverBg: Color.FromArgb(233, 229, 220),
                ControlBg: Color.FromArgb(248, 246, 241),
                ControlHoverBg: Color.FromArgb(240, 236, 228),
                ControlBorder: Color.FromArgb(214, 208, 196),
                PopupBg: Color.FromArgb(255, 255, 255),
                Divider: Color.FromArgb(226, 221, 211),
                StatusOk: Color.FromArgb(32, 148, 72),
                StatusWarn: Color.FromArgb(196, 122, 24),
                CloseHoverBg: Color.FromArgb(214, 62, 62));

    internal static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Max(2f, Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height)));
        path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class ModernCardPanel : Panel
{
    private readonly UiPalette _palette;
    private readonly float _radius;

    internal ModernCardPanel(UiPalette palette, float radius = 12f)
    {
        _palette = palette;
        _radius = radius;
        DoubleBuffered = true;
        BackColor = palette.CardBg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.WindowBg);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = UiPalette.CreateRoundedPath(rect, _radius);
        using var fill = new SolidBrush(_palette.CardBg);
        using var border = new Pen(_palette.CardBorder, 1f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
    }
}

internal sealed class RoundedLogoBadge : Control
{
    private readonly Bitmap? _logo;
    private readonly Color _backdrop;

    internal RoundedLogoBadge(Bitmap? logo, Color backdrop)
    {
        _logo = logo;
        _backdrop = backdrop;
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(_backdrop);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = UiPalette.CreateRoundedPath(rect, Width * 0.24f);
        g.SetClip(path);
        if (_logo is not null)
        {
            g.DrawImage(_logo, 0, 0, Width, Height);
        }
        g.ResetClip();
        using var pen = new Pen(Color.FromArgb(40, 255, 255, 255), 1f);
        g.DrawPath(pen, path);
    }
}

internal sealed class ModernNavItem : Control
{
    private readonly UiPalette _palette;
    private bool _selected;
    private bool _hovered;

    internal ModernNavItem(UiPalette palette)
    {
        _palette = palette;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.Selectable, true);
    }

    internal bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.SidebarBg);

        if (_selected || _hovered)
        {
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiPalette.CreateRoundedPath(rect, 9f);
            using var fill = new SolidBrush(_selected ? _palette.NavActiveBg : _palette.NavHoverBg);
            g.FillPath(fill, path);
        }

        if (_selected)
        {
            var barH = Math.Max(14f, Height * 0.44f);
            var barY = (Height - barH) * 0.5f;
            using var pill = UiPalette.CreateRoundedPath(new RectangleF(5f, barY, 3f, barH), 1.5f);
            using var accent = new SolidBrush(_palette.Accent);
            g.FillPath(accent, pill);
        }

        using var font = new Font(Font, _selected ? FontStyle.Bold : FontStyle.Regular);
        var padLeft = (int)Math.Round(Width * 0.11);
        TextRenderer.DrawText(
            g,
            Text,
            font,
            new Rectangle(Math.Max(16, padLeft), 0, Width - 20, Height),
            _selected ? _palette.TextPrimary : _palette.TextMuted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}

internal enum ModernButtonKind
{
    Primary,
    Secondary,
    CloseIcon,
}

internal sealed class ModernButton : Button
{
    private readonly UiPalette _palette;
    private readonly ModernButtonKind _kind;
    private bool _hovered;

    internal ModernButton(UiPalette palette, ModernButtonKind kind)
    {
        _palette = palette;
        _kind = kind;
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        TabStop = kind != ModernButtonKind.CloseIcon;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.WindowBg);

        if (_kind == ModernButtonKind.CloseIcon)
        {
            if (_hovered)
            {
                using var bgPath = UiPalette.CreateRoundedPath(
                    new RectangleF(2, 2, Width - 5, Height - 5),
                    7f);
                using var bg = new SolidBrush(_palette.CloseHoverBg);
                g.FillPath(bg, bgPath);
            }

            var cx = Width * 0.5f;
            var cy = Height * 0.5f;
            var half = Math.Min(Width, Height) * 0.16f;
            using var pen = new Pen(_hovered ? Color.White : _palette.TextMuted, 1.5f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
            g.DrawLine(pen, cx + half, cy - half, cx - half, cy + half);
            return;
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = UiPalette.CreateRoundedPath(rect, 8f);

        Color fill;
        Color fg;
        if (!Enabled)
        {
            fill = _palette.ControlBg;
            fg = _palette.TextMuted;
        }
        else if (_kind == ModernButtonKind.Primary)
        {
            fill = _hovered ? _palette.AccentHover : _palette.Accent;
            fg = _palette.AccentText;
        }
        else
        {
            fill = _hovered ? _palette.ControlHoverBg : _palette.ControlBg;
            fg = _palette.TextPrimary;
        }

        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (_kind == ModernButtonKind.Secondary)
        {
            using var border = new Pen(_palette.ControlBorder, 1f);
            g.DrawPath(border, path);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            ClientRectangle,
            fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class ModernToggleSwitch : CheckBox
{
    private readonly UiPalette _palette;

    internal ModernToggleSwitch(UiPalette palette)
    {
        _palette = palette;
        AutoSize = false;
        Cursor = Cursors.Hand;
        Appearance = Appearance.Button;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Text = string.Empty;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.CardBg);

        var trackH = Math.Max(16f, Height - 4f);
        var trackY = (Height - trackH) * 0.5f;
        var trackRect = new RectangleF(1f, trackY, Width - 2f, trackH);
        using var trackPath = UiPalette.CreateRoundedPath(trackRect, trackH * 0.5f);
        using var trackBrush = new SolidBrush(Checked ? _palette.Accent : _palette.ControlBorder);
        g.FillPath(trackBrush, trackPath);

        var knobSize = trackH - 6f;
        var knobX = Checked ? Width - knobSize - 4f : 4f;
        var knobY = trackY + 3f;
        using var knobBrush = new SolidBrush(Checked ? _palette.AccentText : Color.White);
        g.FillEllipse(knobBrush, new RectangleF(knobX, knobY, knobSize, knobSize));
    }
}

/// <summary>
/// Sleek rounded numeric stepper replacing the dated Win32 NumericUpDown.
/// Supports direct typing, +/- click, mouse wheel, and Up/Down keys.
/// </summary>
internal sealed class ModernStepper : UserControl
{
    private readonly UiPalette _palette;
    private readonly TextBox _textBox = new();
    private int _minimum = 0;
    private int _maximum = 1000;
    private int _increment = 10;
    private int _value = 100;
    private int _hoverPart; // 0 none, -1 minus, 1 plus
    private bool _editing;

    internal event EventHandler? ValueChanged;

    internal ModernStepper(UiPalette palette)
    {
        _palette = palette;
        DoubleBuffered = true;
        BackColor = palette.CardBg;

        _textBox.BorderStyle = BorderStyle.None;
        _textBox.TextAlign = HorizontalAlignment.Center;
        _textBox.BackColor = palette.ControlBg;
        _textBox.ForeColor = palette.TextPrimary;
        _textBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                CommitText();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                Value += _increment;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Down)
            {
                Value -= _increment;
                e.SuppressKeyPress = true;
            }
        };
        _textBox.Leave += (_, _) => CommitText();
        _textBox.TextChanged += (_, _) =>
        {
            if (_editing && int.TryParse(_textBox.Text.Trim(), out var parsed) &&
                parsed >= _minimum && parsed <= _maximum && parsed != _value)
            {
                _value = parsed;
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        };
        _textBox.Enter += (_, _) => _editing = true;
        Controls.Add(_textBox);
        LayoutInnerBox();
    }

    internal int Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_value < _minimum) Value = _minimum;
        }
    }

    internal int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(_minimum, value);
            if (_value > _maximum) Value = _maximum;
        }
    }

    internal int Increment
    {
        get => _increment;
        set => _increment = Math.Max(1, value);
    }

    internal int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, _minimum, _maximum);
            var changed = clamped != _value;
            _value = clamped;
            _editing = false;
            var text = clamped.ToString();
            if (_textBox.Text != text)
            {
                _textBox.Text = text;
            }

            if (changed)
            {
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }

            Invalidate();
        }
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _textBox.Font = Font;
        LayoutInnerBox();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutInnerBox();
    }

    private int ButtonWidth => Math.Max(24, Height - 4);

    private void LayoutInnerBox()
    {
        var bw = ButtonWidth;
        var textH = _textBox.PreferredHeight;
        var innerW = Math.Max(28, Width - (bw * 2) - 4);
        _textBox.Bounds = new Rectangle(
            bw + 2,
            Math.Max(2, (Height - textH) / 2),
            innerW,
            textH);
    }

    private void CommitText()
    {
        _editing = false;
        if (int.TryParse(_textBox.Text.Trim(), out var parsed))
        {
            Value = parsed;
        }
        else
        {
            _textBox.Text = _value.ToString();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var part = e.X < ButtonWidth ? -1 : e.X > Width - ButtonWidth ? 1 : 0;
        if (part != _hoverPart)
        {
            _hoverPart = part;
            Cursor = part != 0 ? Cursors.Hand : Cursors.IBeam;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverPart = 0;
        Cursor = Cursors.Default;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            if (e.X < ButtonWidth)
            {
                Value -= _increment;
            }
            else if (e.X > Width - ButtonWidth)
            {
                Value += _increment;
            }
            else
            {
                _textBox.Focus();
            }
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        Value += e.Delta > 0 ? _increment : -_increment;
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.CardBg);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = UiPalette.CreateRoundedPath(rect, 8f);
        using var bg = new SolidBrush(_palette.ControlBg);
        g.FillPath(bg, path);

        var bw = ButtonWidth;
        if (_hoverPart == -1)
        {
            g.SetClip(path);
            using var hb = new SolidBrush(_palette.ControlHoverBg);
            g.FillRectangle(hb, 0, 0, bw, Height);
            g.ResetClip();
        }
        else if (_hoverPart == 1)
        {
            g.SetClip(path);
            using var hb = new SolidBrush(_palette.ControlHoverBg);
            g.FillRectangle(hb, Width - bw, 0, bw, Height);
            g.ResetClip();
        }

        using var border = new Pen(_palette.ControlBorder, 1f);
        g.DrawPath(border, path);

        using var divPen = new Pen(Color.FromArgb(70, _palette.ControlBorder), 1f);
        g.DrawLine(divPen, bw, 5, bw, Height - 6);
        g.DrawLine(divPen, Width - bw, 5, Width - bw, Height - 6);

        var cy = Height * 0.5f;
        var glyphHalf = Math.Max(3.5f, Height * 0.13f);
        using var minusPen = new Pen(_value > _minimum ? _palette.TextSecondary : _palette.TextMuted, 1.5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        var lcx = bw * 0.5f;
        g.DrawLine(minusPen, lcx - glyphHalf, cy, lcx + glyphHalf, cy);

        using var plusPen = new Pen(_value < _maximum ? _palette.TextSecondary : _palette.TextMuted, 1.5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        var rcx = Width - bw * 0.5f;
        g.DrawLine(plusPen, rcx - glyphHalf, cy, rcx + glyphHalf, cy);
        g.DrawLine(plusPen, rcx, cy - glyphHalf, rcx, cy + glyphHalf);
    }
}

/// <summary>
/// Minimalist accent-filled slider replacing the dated WinForms TrackBar.
/// </summary>
internal sealed class ModernSlider : Control
{
    private readonly UiPalette _palette;
    private int _minimum;
    private int _maximum = 80;
    private int _value = 24;
    private bool _dragging;
    private bool _hovered;

    internal event EventHandler? ValueChanged;

    internal ModernSlider(UiPalette palette)
    {
        _palette = palette;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    internal int Minimum
    {
        get => _minimum;
        set { _minimum = value; Invalidate(); }
    }

    internal int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(_minimum + 1, value);
            if (_value > _maximum) Value = _maximum;
            Invalidate();
        }
    }

    internal int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, _minimum, _maximum);
            if (clamped == _value) return;
            _value = clamped;
            ValueChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }
    }

    private float ThumbRadius => Math.Max(7f, Height * 0.28f);

    private void UpdateFromMouseX(int mouseX)
    {
        var pad = ThumbRadius + 2f;
        var span = Math.Max(1f, Width - pad * 2f);
        var ratio = Math.Clamp((mouseX - pad) / span, 0f, 1f);
        Value = _minimum + (int)Math.Round(ratio * (_maximum - _minimum));
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _dragging = true;
            UpdateFromMouseX(e.X);
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            UpdateFromMouseX(e.X);
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _dragging = false;
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.CardBg);

        var pad = ThumbRadius + 2f;
        var trackH = 4f;
        var trackY = (Height - trackH) * 0.5f;
        var trackW = Math.Max(4f, Width - pad * 2f);
        var ratio = _maximum > _minimum ? (float)(_value - _minimum) / (_maximum - _minimum) : 0f;
        var thumbX = pad + ratio * trackW;

        using (var bgPath = UiPalette.CreateRoundedPath(new RectangleF(pad, trackY, trackW, trackH), trackH * 0.5f))
        using (var bgBrush = new SolidBrush(_palette.ControlBorder))
        {
            g.FillPath(bgBrush, bgPath);
        }

        var activeW = Math.Max(trackH, thumbX - pad);
        using (var fgPath = UiPalette.CreateRoundedPath(new RectangleF(pad, trackY, activeW, trackH), trackH * 0.5f))
        using (var fgBrush = new SolidBrush(_palette.Accent))
        {
            g.FillPath(fgBrush, fgPath);
        }

        var r = _hovered || _dragging ? ThumbRadius + 1f : ThumbRadius;
        if (_hovered || _dragging)
        {
            using var halo = new SolidBrush(Color.FromArgb(44, _palette.Accent));
            g.FillEllipse(halo, thumbX - r - 3f, Height * 0.5f - r - 3f, (r + 3f) * 2f, (r + 3f) * 2f);
        }

        using var thumbFill = new SolidBrush(_palette.Accent);
        using var thumbRing = new Pen(_palette.CardBg, 2f);
        var thumbRect = new RectangleF(thumbX - r, Height * 0.5f - r, r * 2f, r * 2f);
        g.FillEllipse(thumbFill, thumbRect);
        g.DrawEllipse(thumbRing, thumbRect);
    }
}

/// <summary>
/// Custom dark/light rounded dropdown replacing the harsh system ComboBox.
/// </summary>
internal sealed class ModernSelect : Control
{
    private readonly UiPalette _palette;
    private readonly List<string> _items = [];
    private int _selectedIndex = -1;
    private bool _hovered;
    private bool _open;
    private ToolStripDropDown? _activeDropDown;

    internal event EventHandler? SelectedIndexChanged;

    internal ModernSelect(UiPalette palette)
    {
        _palette = palette;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.Selectable, true);
    }

    internal int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var clamped = _items.Count == 0 ? -1 : Math.Clamp(value, 0, _items.Count - 1);
            if (clamped == _selectedIndex)
            {
                Invalidate();
                return;
            }

            _selectedIndex = clamped;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void SetItems(IEnumerable<string> items, int selectedIndex)
    {
        _items.Clear();
        _items.AddRange(items);
        _selectedIndex = _items.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, _items.Count - 1);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (_open)
        {
            _activeDropDown?.Close();
            return;
        }

        ShowDropDown();
    }

    private void ShowDropDown()
    {
        if (_items.Count == 0)
        {
            return;
        }

        var rowHeight = Math.Max(32, Height + 2);
        var visibleCount = Math.Min(_items.Count, 8);
        var listPanel = new DropdownListPanel(
            _palette,
            _items,
            _selectedIndex,
            rowHeight,
            Font,
            chosen =>
            {
                _activeDropDown?.Close();
                SelectedIndex = chosen;
            });
        listPanel.Size = new Size(Width, (visibleCount * rowHeight) + 10);

        var host = new ToolStripControlHost(listPanel)
        {
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = false,
            Size = listPanel.Size
        };

        var dropDown = new ToolStripDropDown
        {
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = false,
            Size = listPanel.Size,
            BackColor = _palette.PopupBg,
            DropShadowEnabled = true
        };
        dropDown.Items.Add(host);
        dropDown.Closed += (_, _) =>
        {
            _open = false;
            _activeDropDown = null;
            Invalidate();
        };

        _open = true;
        _activeDropDown = dropDown;
        Invalidate();
        dropDown.Show(this, new Point(0, Height + 4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.CardBg);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = UiPalette.CreateRoundedPath(rect, 8f);
        using var fill = new SolidBrush(_hovered || _open ? _palette.ControlHoverBg : _palette.ControlBg);
        using var border = new Pen(_open ? _palette.Accent : _palette.ControlBorder, 1f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);

        var currentText = _selectedIndex >= 0 && _selectedIndex < _items.Count
            ? _items[_selectedIndex]
            : string.Empty;
        var chevronSpace = Math.Max(28, Height);
        TextRenderer.DrawText(
            g,
            currentText,
            Font,
            new Rectangle(12, 0, Width - chevronSpace - 10, Height),
            _palette.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

        // Crisp vector chevron
        var cx = Width - (chevronSpace * 0.5f);
        var cy = Height * 0.5f;
        var s = 4f;
        using var pen = new Pen(_palette.TextMuted, 1.5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        if (_open)
        {
            g.DrawLines(pen, [new PointF(cx - s, cy + 2f), new PointF(cx, cy - 2f), new PointF(cx + s, cy + 2f)]);
        }
        else
        {
            g.DrawLines(pen, [new PointF(cx - s, cy - 2f), new PointF(cx, cy + 2f), new PointF(cx + s, cy - 2f)]);
        }
    }

    private sealed class DropdownListPanel : Panel
    {
        private readonly UiPalette _palette;
        private readonly IReadOnlyList<string> _items;
        private readonly int _selectedIndex;
        private readonly int _rowHeight;
        private readonly Action<int> _onSelect;
        private int _hoverIndex = -1;
        private int _scrollOffset;

        internal DropdownListPanel(
            UiPalette palette,
            IReadOnlyList<string> items,
            int selectedIndex,
            int rowHeight,
            Font font,
            Action<int> onSelect)
        {
            _palette = palette;
            _items = items;
            _selectedIndex = selectedIndex;
            _rowHeight = rowHeight;
            _onSelect = onSelect;
            Font = font;
            DoubleBuffered = true;
            BackColor = palette.PopupBg;
            Cursor = Cursors.Hand;
        }

        private int MaxVisible => Math.Max(1, (Height - 10) / _rowHeight);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var idx = _scrollOffset + ((e.Y - 5) / _rowHeight);
            if (idx < 0 || idx >= _items.Count) idx = -1;
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
            }

            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (_items.Count > MaxVisible)
            {
                var maxScroll = _items.Count - MaxVisible;
                _scrollOffset = Math.Clamp(_scrollOffset + (e.Delta < 0 ? 1 : -1), 0, maxScroll);
                Invalidate();
            }

            base.OnMouseWheel(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var idx = _scrollOffset + ((e.Y - 5) / _rowHeight);
            if (idx >= 0 && idx < _items.Count)
            {
                _onSelect(idx);
            }

            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_palette.PopupBg);

            using var outerBorder = new Pen(_palette.ControlBorder, 1f);
            g.DrawRectangle(outerBorder, 0, 0, Width - 1, Height - 1);

            var visible = Math.Min(_items.Count - _scrollOffset, MaxVisible);
            for (var slot = 0; slot < visible; slot++)
            {
                var index = _scrollOffset + slot;
                var y = 5 + (slot * _rowHeight);
                var rowRect = new Rectangle(5, y, Width - 10, _rowHeight - 2);

                if (index == _hoverIndex || index == _selectedIndex)
                {
                    using var rowPath = UiPalette.CreateRoundedPath(rowRect, 6f);
                    using var rowFill = new SolidBrush(
                        index == _hoverIndex ? _palette.ControlHoverBg : _palette.NavActiveBg);
                    g.FillPath(rowFill, rowPath);
                }

                TextRenderer.DrawText(
                    g,
                    _items[index],
                    Font,
                    new Rectangle(rowRect.Left + 10, rowRect.Top, rowRect.Width - 32, rowRect.Height),
                    index == _selectedIndex ? _palette.Accent : _palette.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

                if (index == _selectedIndex)
                {
                    var cx = rowRect.Right - 14;
                    var cy = rowRect.Top + rowRect.Height / 2f;
                    using var checkPen = new Pen(_palette.Accent, 1.8f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                        LineJoin = LineJoin.Round
                    };
                    g.DrawLines(
                        checkPen,
                        [new PointF(cx - 4.5f, cy), new PointF(cx - 1.2f, cy + 3.2f), new PointF(cx + 4.5f, cy - 3.2f)]);
                }
            }
        }
    }
}

/// <summary>
/// Compact segmented CN / EN pill toggle placed in window headers for
/// instant one-click bilingual switching.
/// </summary>
internal sealed class ModernLanguageSwitch : Control
{
    private readonly UiPalette _palette;
    private bool _isEnglish;
    private int _hoverSide; // 0 none, 1 CN, 2 EN

    internal event EventHandler? LanguageChanged;

    internal ModernLanguageSwitch(UiPalette palette)
    {
        _palette = palette;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.Selectable, true);
    }

    internal bool IsEnglish
    {
        get => _isEnglish;
        set
        {
            if (_isEnglish == value)
            {
                return;
            }

            _isEnglish = value;
            Invalidate();
            LanguageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    internal string SelectedLanguage =>
        _isEnglish ? Localizer.English : Localizer.Chinese;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var side = e.X < Width / 2 ? 1 : 2;
        if (side != _hoverSide)
        {
            _hoverSide = side;
            Invalidate();
        }

        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverSide = 0;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        IsEnglish = e.X >= Width / 2;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? _palette.WindowBg);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var radius = (Height - 2f) * 0.5f;
        using var outerPath = UiPalette.CreateRoundedPath(rect, radius);
        using var bg = new SolidBrush(_palette.ControlBg);
        using var border = new Pen(_palette.ControlBorder, 1f);
        g.FillPath(bg, outerPath);
        g.DrawPath(border, outerPath);

        var pad = 3f;
        var halfW = (Width - (pad * 2f)) * 0.5f;
        var pillH = Height - (pad * 2f);
        var pillRadius = pillH * 0.5f;

        if (_hoverSide == 1 && _isEnglish)
        {
            using var hoverPath = UiPalette.CreateRoundedPath(new RectangleF(pad, pad, halfW, pillH), pillRadius);
            using var hoverBrush = new SolidBrush(_palette.ControlHoverBg);
            g.FillPath(hoverBrush, hoverPath);
        }
        else if (_hoverSide == 2 && !_isEnglish)
        {
            using var hoverPath = UiPalette.CreateRoundedPath(new RectangleF(pad + halfW, pad, halfW, pillH), pillRadius);
            using var hoverBrush = new SolidBrush(_palette.ControlHoverBg);
            g.FillPath(hoverBrush, hoverPath);
        }

        var activeRect = new RectangleF(_isEnglish ? pad + halfW : pad, pad, halfW, pillH);
        using var activePath = UiPalette.CreateRoundedPath(activeRect, pillRadius);
        using var activeBrush = new SolidBrush(_palette.Accent);
        g.FillPath(activeBrush, activePath);

        using var boldFont = new Font(Font, FontStyle.Bold);
        var cnRect = new Rectangle((int)pad, 0, (int)Math.Round(halfW), Height);
        var enRect = new Rectangle((int)Math.Round(pad + halfW), 0, (int)Math.Round(halfW), Height);

        TextRenderer.DrawText(
            g,
            "中",
            !_isEnglish ? boldFont : Font,
            cnRect,
            !_isEnglish ? _palette.AccentText : _palette.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        TextRenderer.DrawText(
            g,
            "EN",
            _isEnglish ? boldFont : Font,
            enRect,
            _isEnglish ? _palette.AccentText : _palette.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
