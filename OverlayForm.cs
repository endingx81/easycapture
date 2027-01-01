using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EasyCapture;

// 얼려둔 화면 스크린샷 위에 어둡게 덮고 구역 드래그 / 창 클릭 선택을 받는다.
// 오버레이 자체는 캡처에 들어가지 않는다 (스크린샷에서 잘라내거나 PrintWindow 사용).
internal sealed class OverlayForm : Form
{
    private readonly CaptureMode _mode;
    private readonly Bitmap _screenshot;
    private readonly Rectangle _virtualBounds;
    private readonly List<WindowInfo> _windows;

    private Point _dragStart;
    private Rectangle _selection; // client coords
    private bool _dragging;
    private WindowInfo? _hover;

    public Rectangle SelectedScreenRectangle { get; private set; }
    public WindowInfo? PickedWindow { get; private set; }

    private static readonly Color Accent = Color.FromArgb(0x25, 0x63, 0xEB); // 파랑 (clearMax 기준)
    private static readonly Color AccentDark = Color.FromArgb(0x1D, 0x4E, 0xD8); // 진한 파랑

    public OverlayForm(CaptureMode mode, Bitmap screenshot, Rectangle virtualBounds,
        List<WindowInfo>? windows = null)
    {
        _mode = mode;
        _screenshot = screenshot;
        _virtualBounds = virtualBounds;
        _windows = windows ?? new List<WindowInfo>();

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = virtualBounds;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        BackColor = Color.Black;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        Focus();
    }

    private Rectangle ToClient(Rectangle screen) => new(
        screen.X - _virtualBounds.X, screen.Y - _virtualBounds.Y,
        screen.Width, screen.Height);

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.DrawImage(_screenshot, 0, 0, Width, Height);
        using (var dim = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
            g.FillRectangle(dim, ClientRectangle);

        Rectangle highlight = Rectangle.Empty;
        string? label = null;
        if (_mode == CaptureMode.Region && _selection.Width > 0 && _selection.Height > 0)
        {
            highlight = _selection;
            label = $"{_selection.Width} x {_selection.Height}";
        }
        else if (_mode == CaptureMode.PickWindow && _hover != null)
        {
            highlight = ToClient(_hover.Bounds);
            label = _hover.Title;
        }

        if (!highlight.IsEmpty)
        {
            // 선택 영역만 원래 밝기로 다시 그린다.
            g.DrawImage(_screenshot, highlight, highlight, GraphicsUnit.Pixel);
            using var pen = new Pen(Accent, 2);
            g.DrawRectangle(pen, highlight.X, highlight.Y,
                Math.Max(0, highlight.Width - 1), Math.Max(0, highlight.Height - 1));
            if (!string.IsNullOrEmpty(label))
                DrawLabel(g, label, highlight.X, highlight.Y);
        }

        string hint = _mode == CaptureMode.Region
            ? "드래그해서 캡처할 구역을 선택하세요 · Esc 취소"
            : "캡처할 창을 클릭하세요 · Esc 취소";
        DrawHint(g, hint);
    }

    private void DrawLabel(Graphics g, string text, int x, int y)
    {
        using var font = new Font("Malgun Gothic", 10f, FontStyle.Bold);
        SizeF size = g.MeasureString(text, font);
        int labelY = y - (int)size.Height - 6;
        if (labelY < 0) labelY = y + 4;
        var rect = new RectangleF(x, labelY, size.Width + 12, size.Height + 6);
        using (var bg = new SolidBrush(AccentDark))
            g.FillRectangle(bg, rect);
        g.DrawString(text, font, Brushes.White, rect.X + 6, rect.Y + 3);
    }

    private void DrawHint(Graphics g, string text)
    {
        using var font = new Font("Malgun Gothic", 12f, FontStyle.Bold);
        SizeF size = g.MeasureString(text, font);
        // 주 모니터가 아닌 곳에 가상 화면이 시작될 수 있어 화면 중앙 상단에 둔다.
        float x = (Width - size.Width) / 2f;
        var rect = new RectangleF(x - 14, 18, size.Width + 28, size.Height + 14);
        using (var bg = new SolidBrush(Color.FromArgb(210, 0x1F, 0x29, 0x37)))
            g.FillRectangle(bg, rect);
        g.DrawString(text, font, Brushes.White, rect.X + 14, rect.Y + 7);
    }

    private WindowInfo? WindowAt(Point clientPoint)
    {
        var screen = new Point(clientPoint.X + _virtualBounds.X,
            clientPoint.Y + _virtualBounds.Y);
        foreach (var w in _windows) // Z-order 순이라 먼저 맞는 게 맨 위 창
            if (w.Bounds.Contains(screen)) return w;
        return null;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (_mode == CaptureMode.Region)
        {
            _dragging = true;
            _dragStart = e.Location;
            _selection = new Rectangle(e.Location, Size.Empty);
        }
        else
        {
            var picked = WindowAt(e.Location);
            if (picked != null)
            {
                PickedWindow = picked;
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_mode == CaptureMode.Region && _dragging)
        {
            _selection = Rectangle.FromLTRB(
                Math.Min(_dragStart.X, e.X), Math.Min(_dragStart.Y, e.Y),
                Math.Max(_dragStart.X, e.X), Math.Max(_dragStart.Y, e.Y));
            Invalidate();
        }
        else if (_mode == CaptureMode.PickWindow)
        {
            var hover = WindowAt(e.Location);
            if (!ReferenceEquals(hover, _hover))
            {
                _hover = hover;
                Invalidate();
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_mode != CaptureMode.Region || e.Button != MouseButtons.Left || !_dragging)
            return;
        _dragging = false;
        if (_selection.Width >= 3 && _selection.Height >= 3)
        {
            SelectedScreenRectangle = new Rectangle(
                _selection.X + _virtualBounds.X,
                _selection.Y + _virtualBounds.Y,
                _selection.Width, _selection.Height);
            DialogResult = DialogResult.OK;
        }
        else
        {
            DialogResult = DialogResult.Cancel;
        }
        Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
