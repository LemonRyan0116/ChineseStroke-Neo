using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace T9StrokeNeo
{
    internal sealed class NeoPalette
    {
        private static readonly Color Graphite = Color.FromArgb(21, 30, 36);
        private static readonly Color Jade = Color.FromArgb(33, 50, 56);
        private static readonly Color Mint = Color.FromArgb(146, 229, 213);
        private static readonly Color Porcelain = Color.FromArgb(241, 245, 245);
        private static readonly NeoPalette Dark = new NeoPalette(Graphite, Jade, Porcelain, Mint,
            Color.FromArgb(113, 132, 138), Mint, Graphite);
        private static readonly NeoPalette Light = new NeoPalette(Porcelain, Color.White, Graphite,
            Color.FromArgb(23, 109, 98), Color.FromArgb(115, 134, 139), Mint, Graphite);
        internal readonly Color Base, Surface, Text, Accent, Border, Selection, OnSelection;
        internal Color Muted { get { return ReferenceEquals(this, Dark) ? Color.FromArgb(139, 154, 159) :
            ReferenceEquals(this, Light) ? Color.FromArgb(82, 100, 107) : Text; } }
        internal Color Sidebar { get { return ReferenceEquals(this, Dark) ? Color.FromArgb(16, 25, 29) : Base; } }
        internal Color Divider { get { return ReferenceEquals(this, Dark) ? Color.FromArgb(83, 101, 107) :
            ReferenceEquals(this, Light) ? Color.FromArgb(185, 197, 198) : Border; } }

        private NeoPalette(Color background, Color surface, Color text, Color accent, Color border,
            Color selection, Color onSelection)
        {
            Base = background; Surface = surface; Text = text; Accent = accent;
            Border = border; Selection = selection; OnSelection = onSelection;
        }

        internal static NeoPalette Current(bool dark)
        {
            if (SystemInformation.HighContrast)
                return new NeoPalette(SystemColors.Control, SystemColors.Window, SystemColors.WindowText,
                    SystemColors.WindowText, SystemColors.WindowFrame, SystemColors.Highlight, SystemColors.HighlightText);
            return dark ? Dark : Light;
        }

        internal static bool IsDark(int theme)
        {
            if (theme != 2) return theme == 1;
            try
            {
                return Equals(Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1), 0);
            }
            catch (System.Security.SecurityException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.IO.IOException) { return false; }
        }

        internal static Icon LoadIcon(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var icon = new Icon(stream))
                return (Icon)icon.Clone();
        }

        internal void Style(NeoButton button)
        {
            button.Style(this);
        }
    }

    internal static class NeoPaint
    {
        internal static class Radius
        {
            internal const int Window = 8, Control = 6, Candidate = 5, Badge = 4;
        }

        private static GraphicsPath Rounded(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 0f) { path.AddRectangle(bounds); return path; }
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Card(Graphics g, Rectangle bounds, int radius, Color fill, Color border, int thickness = 1)
        {
            if (bounds.Width < 1 || bounds.Height < 1) return;
            var previous = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var outer = Rounded(bounds, radius))
            {
                var innerBounds = RectangleF.Inflate(bounds, -thickness, -thickness);
                if (border.IsEmpty || innerBounds.Width <= 0 || innerBounds.Height <= 0)
                    Paint(g, outer, border.IsEmpty ? fill : border);
                else
                    using (var inner = Rounded(innerBounds, Math.Max(0, radius - thickness)))
                    {
                        if (fill.IsEmpty)
                        {
                            outer.FillMode = FillMode.Alternate;
                            outer.AddPath(inner, false);
                            Paint(g, outer, border);
                        }
                        else
                        {
                            Paint(g, outer, border);
                            Paint(g, inner, fill);
                        }
                    }
            }
            g.SmoothingMode = previous;
        }

        private static void Paint(Graphics graphics, GraphicsPath path, Color color)
        {
            if (color.IsEmpty) return;
            using (var brush = new SolidBrush(color)) graphics.FillPath(brush, path);
        }

        internal static int Dip(Graphics g, int value) { return (int)Math.Round(value * g.DpiX / 96f); }

        internal static void Arrow(Graphics g, Rectangle bounds, bool left, Color color)
        {
            int x = bounds.Left + bounds.Width / 2, y = bounds.Top + bounds.Height / 2;
            int dx = Dip(g, 4), dy = Dip(g, 6);
            if (left) dx = -dx;
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, Dip(g, 2)) {StartCap = LineCap.Round, EndCap = LineCap.Round})
            {
                g.DrawLine(pen, x - dx, y - dy, x + dx / 2, y);
                g.DrawLine(pen, x + dx / 2, y, x - dx, y + dy);
            }
            g.SmoothingMode = old;
        }

        internal static void Focus(Graphics g, Rectangle bounds, int radius, NeoPalette palette)
        {
            Card(g, bounds, radius, Color.Empty, palette.Accent, Math.Max(1, Dip(g, 2)));
        }

        internal static void CaptureClient(Form window, string output)
        {
            using (var bitmap = new Bitmap(window.Width, window.Height))
            {
                window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                var client = new Rectangle(window.PointToScreen(Point.Empty) - new Size(window.Location), window.ClientSize);
                client.Intersect(new Rectangle(Point.Empty, bitmap.Size));
                using (var cropped = bitmap.Clone(client, bitmap.PixelFormat))
                    cropped.Save(output, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        internal static void ClipCorners(Control control, int radius)
        {
            var previous = control.Region;
            if (radius > 0 && control.ClientSize.Width > 0 && control.ClientSize.Height > 0)
                using (var path = Rounded(control.ClientRectangle, radius)) control.Region = new Region(path);
            else control.Region = null;
            if (previous != null) previous.Dispose();
        }

        internal static void CapturePopup(Control control, string output)
        {
            using (var source = new Bitmap(control.Width, control.Height))
            {
                control.DrawToBitmap(source, new Rectangle(0, 0, source.Width, source.Height));
                if (control.Region == null)
                {
                    source.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                    return;
                }
                int radius;
                using (var screen = control.CreateGraphics()) radius = Dip(screen, Radius.Window);
                using (var bitmap = new Bitmap(source.Width, source.Height))
                using (var graphics = Graphics.FromImage(bitmap))
                using (var texture = new TextureBrush(source, WrapMode.Clamp))
                using (var path = Rounded(control.ClientRectangle, radius))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.FillPath(texture, path);
                    bitmap.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
    }

    internal sealed class NeoMenuStrip : ContextMenuStrip
    {
        private Size regionSize;
        private int regionRadius;
        internal NeoPalette Colors { get; set; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Colors == null || SystemInformation.HighContrast) base.OnPaintBackground(e);
            else e.Graphics.Clear(Colors.Surface);
        }

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            UpdateCorners();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Visible) UpdateCorners();
        }

        private void UpdateCorners()
        {
            int radius = 0;
            if (Colors != null && !SystemInformation.HighContrast)
                using (var g = CreateGraphics()) radius = NeoPaint.Dip(g, NeoPaint.Radius.Window);
            if (regionSize == ClientSize && regionRadius == radius) return;
            regionSize = ClientSize;
            regionRadius = radius;
            NeoPaint.ClipCorners(this, radius);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Region != null) NeoPaint.ClipCorners(this, 0);
            base.Dispose(disposing);
        }
    }

    internal sealed class NeoScrollRail : Control
    {
        private int extent, viewport, offset, grab = -1;
        internal NeoPalette Colors { get; set; }
        internal event Action<int> PositionRequested;

        internal NeoScrollRail(string label)
        {
            AccessibleName = label;
            AccessibleRole = AccessibleRole.ScrollBar;
            TabStop = true;
            Width = 13;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        }

        internal void SetRange(int extent, int viewport, int offset)
        {
            this.extent = extent;
            this.viewport = Math.Max(1, viewport);
            this.offset = Math.Max(0, Math.Min(offset, Limit));
            AccessibleDescription = Limit > 0 ? (this.offset * 100 / Limit) + "%" : "";
            Visible = extent > viewport;
            Invalidate();
        }

        private int Limit { get { return Math.Max(0, extent - viewport); } }

        private Rectangle Thumb
        {
            get
            {
                int height = Math.Min(Height, Math.Max(14, Height * viewport / Math.Max(1, extent)));
                return new Rectangle(3, (Height - height) * offset / Math.Max(1, Limit), Math.Max(1, Width - 6), height);
            }
        }

        private void ScrollTo(int target)
        {
            var requested = PositionRequested;
            if (requested != null) requested(Math.Max(0, Math.Min(target, Limit)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Colors == null) return;
            e.Graphics.Clear(Parent.BackColor);
            var thumb = Thumb;
            NeoPaint.Card(e.Graphics, thumb, NeoPaint.Dip(e.Graphics, NeoPaint.Radius.Badge),
                Colors.Border, Color.Empty);
            if (Focused && ShowFocusCues)
                NeoPaint.Focus(e.Graphics, thumb, NeoPaint.Dip(e.Graphics, NeoPaint.Radius.Badge), Colors);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            var thumb = Thumb;
            if (thumb.Contains(e.Location)) { grab = e.Y - thumb.Y; Capture = true; }
            else ScrollTo(offset + (e.Y < thumb.Top ? -viewport : viewport));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (grab >= 0 && Capture)
                ScrollTo((e.Y - grab) * Limit / Math.Max(1, Height - Thumb.Height));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            grab = -1;
            Capture = false;
        }

        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Up || key == Keys.Down || key == Keys.PageUp || key == Keys.PageDown ||
                key == Keys.Home || key == Keys.End || base.IsInputKey(key);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = Math.Max(1, viewport / 10);
            switch (e.KeyCode)
            {
                case Keys.Up: ScrollTo(offset - step); break;
                case Keys.Down: ScrollTo(offset + step); break;
                case Keys.PageUp: ScrollTo(offset - viewport); break;
                case Keys.PageDown: ScrollTo(offset + viewport); break;
                case Keys.Home: ScrollTo(0); break;
                case Keys.End: ScrollTo(Limit); break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    internal sealed class NeoPageViewport : Panel
    {
        private readonly Panel clip = new Panel();
        private readonly NeoScrollRail rail = new NeoScrollRail("設定頁垂直捲動");
        private int extent, offset;
        internal readonly FlowLayoutPanel Content;

        internal NeoPageViewport(FlowLayoutPanel content)
        {
            Content = content;
            rail.Visible = false;
            rail.Dock = DockStyle.Right;
            rail.PositionRequested += ScrollTo;
            clip.Dock = DockStyle.Fill;
            Controls.Add(clip);
            Controls.Add(rail);
            clip.Controls.Add(content);
            content.MouseWheel += ScrollWheel;
            clip.MouseWheel += ScrollWheel;
            rail.MouseWheel += ScrollWheel;
        }

        internal void Style(NeoPalette palette)
        {
            rail.Colors = palette;
            BackColor = palette.Base;
        }

        internal void TrackFocus(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child.TabStop) child.Enter += delegate { Reveal(child); };
                if (!(child is CandidatePopup)) TrackFocus(child);
            }
        }

        internal void Fit()
        {
            if (!Visible || ClientSize.Width < 1) return;
            int width = Math.Max(1, ClientSize.Width - rail.Width);
            extent = Content.GetPreferredSize(new Size(width, 0)).Height;
            Content.Size = new Size(width, Math.Max(extent, ClientSize.Height));
            ScrollTo(offset);
        }

        internal void ScrollTo(int position)
        {
            offset = Math.Max(0, Math.Min(position, Math.Max(0, extent - ClientSize.Height)));
            Content.Location = new Point(0, -offset);
            rail.SetRange(extent, ClientSize.Height, offset);
        }

        private void Reveal(Control child)
        {
            if (!Visible) return;
            int top = Content.PointToClient(child.PointToScreen(Point.Empty)).Y;
            if (top < offset) ScrollTo(top);
            else if (top + child.Height > offset + ClientSize.Height)
                ScrollTo(top + child.Height - ClientSize.Height);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollWheel(this, e);
        }

        private void ScrollWheel(object sender, MouseEventArgs e)
        {
            var handled = e as HandledMouseEventArgs;
            if (handled != null && handled.Handled) return;
            int lines = SystemInformation.MouseWheelScrollLines;
            if (lines == 0 || extent <= ClientSize.Height) return;
            int step = lines < 0 ? ClientSize.Height : Font.Height * lines;
            ScrollTo(offset - e.Delta * step / 120);
            if (handled != null) handled.Handled = true;
        }
    }

    internal sealed class NeoLookupResult : TextBox
    {
        internal event EventHandler ViewChanged;
        internal int LinesShown { get { return Math.Max(1, ClientSize.Height / Font.Height); } }
        internal int LineCount { get { return Message(0x00ba, 0); } }
        internal int FirstLine { get { return Message(0x00ce, 0); } }

        private int Message(int code, int value)
        {
            return IsHandleCreated ? SendMessage(Handle, code, IntPtr.Zero, new IntPtr(value)).ToInt32() : 0;
        }

        internal void ShowLine(int line) { Message(0x00b6, line - FirstLine); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x020a && Multiline)
            {
                int scroll = SystemInformation.MouseWheelScrollLines;
                int delta = unchecked((short)(m.WParam.ToInt64() >> 16));
                if (scroll != 0) ShowLine(FirstLine - delta * (scroll < 0 ? LinesShown : scroll) / 120);
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == 0x0005 || m.Msg == 0x000c || m.Msg == 0x0101 ||
                m.Msg == 0x0115 || m.Msg == 0x00b6 || m.Msg == 0x0202)
            {
                var changed = ViewChanged;
                if (changed != null) changed(this, EventArgs.Empty);
            }
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr value, IntPtr data);
    }

    internal sealed class NeoEditFrame : Panel
    {
        private NeoPalette colors;
        private readonly NeoScrollRail rail;
        internal NeoPalette Colors
        {
            get { return colors; }
            set { colors = value; if (rail != null) rail.Colors = value; }
        }
        internal readonly TextBox Edit;
        private readonly int preferredWidth;

        internal NeoEditFrame(TextBox edit)
        {
            Edit = edit;
            preferredWidth = edit.Width;
            Size = new Size(preferredWidth, edit.Multiline ? edit.Height : 36);
            Padding = new Padding(8, 6, 8, 6);
            edit.BorderStyle = BorderStyle.None;
            edit.Dock = edit.Multiline ? DockStyle.Fill : DockStyle.Top;
            if (!edit.Multiline) edit.AutoSize = false;
            Controls.Add(edit);
            var result = edit as NeoLookupResult;
            if (result != null)
            {
                rail = new NeoScrollRail("筆畫反查結果捲動") {Dock = DockStyle.Right, Visible = false};
                Controls.Add(rail);
                rail.PositionRequested += result.ShowLine;
                result.ViewChanged += delegate { rail.SetRange(result.LineCount, result.LinesShown, result.FirstLine); };
            }
            edit.GotFocus += delegate { Invalidate(); };
            edit.LostFocus += delegate { Invalidate(); };
        }

        internal int PreferredFieldWidth { get { return preferredWidth; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (!Edit.Multiline) Edit.Height = Math.Max(1, ClientSize.Height - Padding.Vertical);
            base.OnLayout(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Colors == null) return;
            var g = e.Graphics;
            var bounds = ClientRectangle;
            int radius = NeoPaint.Dip(g, NeoPaint.Radius.Control);
            NeoPaint.Card(g, bounds, radius, Colors.Surface, Colors.Border);
            if (Edit.Focused) NeoPaint.Focus(g, bounds, radius, Colors);
        }
    }

    internal sealed class NeoSettingsWindow : Form
    {
        internal NeoSettingsWindow() { FormBorderStyle = FormBorderStyle.None; }
        private const uint NoDwmBorder = 0xfffffffe;
        private bool borderPolicyApplied;
        private int clipDpi = 96;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyFramePolicy();
            using (var graphics = CreateGraphics()) clipDpi = (int)Math.Round(graphics.DpiX);
            UpdateClip();
        }

        protected override Size SizeFromClientSize(Size size)
        {
            // WM_NCCALCSIZE makes the whole Neo window client area, despite WS_THICKFRAME.
            return size;
        }

        protected override void SetClientSizeCore(int width, int height)
        {
            // Form's live setter compensates for a standard frame, which this window does not draw.
            if (IsHandleCreated) SetBounds(Left, Top, width, height, BoundsSpecified.Size);
            else base.SetClientSizeCore(width, height);
        }

        private void ApplyFramePolicy()
        {
            // DWM may keep its own outline even when WM_NCCALCSIZE has made the frame client-owned.
            uint border = NoDwmBorder;
            borderPolicyApplied = false;
            try { borderPolicyApplied = DwmSetWindowAttribute(Handle, 34, ref border, sizeof(uint)) == 0; }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (IsHandleCreated) UpdateClip();
        }

        private void UpdateClip()
        {
            NeoPaint.ClipCorners(this, WindowState == FormWindowState.Normal ?
                (NeoPaint.Radius.Window * clipDpi + 48) / 96 : 0);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Region != null) NeoPaint.ClipCorners(this, 0);
            base.Dispose(disposing);
        }

        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd,
            int attribute, ref uint value, int size);
        internal string TestFrameTransitions()
        {
            bool nativeBorder = borderPolicyApplied;
            if (nativeBorder)
            {
                uint white = 0x00ffffff;
                if (DwmSetWindowAttribute(Handle, 34, ref white, sizeof(uint)) != 0)
                    throw new InvalidOperationException("Could not set the fixture's test border.");
                borderPolicyApplied = false;
                SendMessage(Handle, 0x031e, IntPtr.Zero, IntPtr.Zero);
                if (!borderPolicyApplied)
                    throw new InvalidOperationException("The DWM refresh failed to remove the test border.");
            }
            SendMessage(Handle, 0x0086, IntPtr.Zero, IntPtr.Zero);
            SendMessage(Handle, 0x0086, new IntPtr(1), IntPtr.Zero);
            var originalSize = ClientSize;
            ClientSize = new Size(originalSize.Width + 10, originalSize.Height + 10);
            ClientSize = originalSize;
            if (ClientSize != originalSize || Size != originalSize)
                throw new InvalidOperationException("SetClientSize introduced non-client frame insets: " + Size);
            RecreateHandle();
            if (Region == null || Region.IsVisible(0, 0) || ClientSize != Size || ClientSize != originalSize)
                throw new InvalidOperationException(string.Format(
                    "Client frame reconfiguration: original={0}, window={1}, client={2}, corner clipped={3}.",
                    originalSize, Size, ClientSize, Region != null && !Region.IsVisible(0, 0)));
            if (nativeBorder && !borderPolicyApplied)
                throw new InvalidOperationException("DWM restored the native border.");
            var left = PointToScreen(new Point(2, ClientSize.Height / 2));
            long packed = (ushort)left.X | ((long)(ushort)left.Y << 16);
            if (SendMessage(Handle, 0x0084, IntPtr.Zero, new IntPtr(packed)).ToInt32() != 10)
                throw new InvalidOperationException("The left resize border is unavailable.");
            return "PASS: DWM refresh, activation/deactivation, resize, handle recreation, left edge hit-test. DWM border attribute supported: " + nativeBorder;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var value = base.CreateParams;
                // Keep Win32 sizing and the keyboard system menu with a client-drawn caption.
                value.Style |= 0x00040000 | 0x00080000;
                return value;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int client = 1;
            if (m.Msg == 0x0083) // WM_NCCALCSIZE: let the themed client cover the frame.
            {
                m.Result = IntPtr.Zero;
                return;
            }
            if (WindowState != FormWindowState.Minimized)
            {
                if (m.Msg == 0x0085) // WM_NCPAINT: the client already paints the whole window.
                {
                    m.Result = IntPtr.Zero;
                    return;
                }
                if (m.Msg == 0x0086)
                {
                    // Win32 still processes activation, with its separate non-client repaint disabled.
                    m.LParam = new IntPtr(-1);
                }
            }
            base.WndProc(ref m);
            if (IsHandleCreated && (m.Msg == 0x031e || m.Msg == 0x031a || m.Msg == 0x02e0))
            {
                ApplyFramePolicy();
                if (m.Msg == 0x02e0)
                {
                    clipDpi = (int)(m.WParam.ToInt64() & 0xffff);
                    UpdateClip();
                }
            }
            if (m.Msg != 0x0084 || m.Result.ToInt32() != client || WindowState != FormWindowState.Normal) return;
            long position = m.LParam.ToInt64();
            var point = PointToClient(new Point(unchecked((short)position), unchecked((short)(position >> 16))));
            int edge = Math.Max(4, SystemInformation.FrameBorderSize.Width);
            bool left = point.X < edge, right = point.X >= ClientSize.Width - edge;
            bool top = point.Y < edge, bottom = point.Y >= ClientSize.Height - edge;
            if (top) m.Result = new IntPtr(left ? 13 : right ? 14 : 12);
            else if (bottom) m.Result = new IntPtr(left ? 16 : right ? 17 : 15);
            else if (left || right) m.Result = new IntPtr(left ? 10 : 11);
        }

        internal void DragCaption(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0x00a1, new IntPtr(2), IntPtr.Zero);
        }

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr value, IntPtr data);
    }

    internal class NeoSettingRow : TableLayoutPanel
    {
        internal NeoPalette Colors { get; set; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Colors != null)
                using (var pen = new Pen(Colors.Divider))
                    e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    internal sealed class NeoFieldRow : NeoSettingRow
    {
        private readonly Label label;
        private readonly Control field, trailing;
        private readonly int preferredFieldWidth;

        internal NeoFieldRow(string title, Control field, Control trailing)
        {
            this.field = field;
            this.trailing = trailing;
            preferredFieldWidth = field.Width;
            Margin = new Padding(0, 0, 0, 5);
            ColumnCount = trailing == null ? 2 : 3;
            RowCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, preferredFieldWidth));
            label = new Label {Text = title, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0)};
            Controls.Add(label, 0, 0);
            field.Anchor = AnchorStyles.Right;
            Controls.Add(field, 1, 0);
            if (trailing != null)
            {
                ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                trailing.Anchor = AnchorStyles.Right;
                Controls.Add(trailing, 2, 0);
            }
        }

        internal void Fit(int width, bool compact, float scale)
        {
            SuspendLayout();
            try
            {
                Width = width;
                int labelWidth = label.GetPreferredSize(Size.Empty).Width + label.Margin.Horizontal;
                int trailingWidth = trailing == null ? 0 : trailing.GetPreferredSize(Size.Empty).Width + trailing.Margin.Horizontal;
                int usable = width - labelWidth - trailingWidth - field.Margin.Horizontal;
                int minimum = field is NeoCheckBox ? field.Width : (int)(95 * scale);
                bool stack = usable < minimum;
                RowCount = stack ? 2 : 1;
                SetRow(field, stack ? 1 : 0);
                if (trailing != null) SetRow(trailing, stack ? 1 : 0);
                if (stack) SetColumnSpan(label, ColumnCount);
                else SetColumnSpan(label, 1);
                int maxFieldWidth = (int)(preferredFieldWidth * scale);
                int fieldWidth = Math.Min(maxFieldWidth, Math.Max(1, stack ? width - trailingWidth - field.Margin.Horizontal : usable));
                ColumnStyles[1].Width = fieldWidth + field.Margin.Horizontal;
                if (!(field is NeoCheckBox)) field.Width = fieldWidth;
                int minimumHeight = Math.Max(field.Height + field.Margin.Vertical,
                    trailing == null ? 0 : trailing.GetPreferredSize(Size.Empty).Height + trailing.Margin.Vertical);
                Height = Math.Max((int)((compact ? 41 : 60) * scale), minimumHeight + 4)
                    + (stack ? label.PreferredHeight + 4 : 0);
            }
            finally { ResumeLayout(); }
        }
    }

    internal sealed class NeoPreviewCard : Panel
    {
        internal NeoPalette Colors { get; set; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Colors != null)
                NeoPaint.Card(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1),
                    NeoPaint.Dip(e.Graphics, 8), Color.Empty, Colors.Border);
        }
    }

    internal sealed class NeoCheckBox : CheckBox
    {
        internal NeoPalette Colors { get; set; }
        internal bool IsSwitch { get; set; }
        internal NeoCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            MinimumSize = new Size(0, 27);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Colors == null || SystemInformation.HighContrast) { base.OnPaint(e); return; }
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            if (IsSwitch)
            {
                int w = NeoPaint.Dip(g, 44), h = NeoPaint.Dip(g, 24), top = (Height - h) / 2;
                var track = new Rectangle((Width - w) / 2, top, w, h);
                NeoPaint.Card(g, track, h / 2, Checked ? Colors.Selection : Colors.Base, Colors.Border);
                int thumb = NeoPaint.Dip(g, 16);
                NeoPaint.Card(g, new Rectangle(Checked ? track.Right - thumb - 4 : track.Left + 4,
                    top + (h - thumb) / 2, thumb, thumb), thumb / 2, Checked ? Colors.OnSelection : Colors.Muted, Color.Empty);
                if (Focused && ShowFocusCues) NeoPaint.Focus(g, track, h / 2, Colors);
                return;
            }
            int d = NeoPaint.Dip(g, 18), x = NeoPaint.Dip(g, 3), y = (Height - d) / 2;
            var slot = new Rectangle(x, y, d, d);
            NeoPaint.Card(g, slot, NeoPaint.Dip(g, 4), Checked && Enabled ? Colors.Selection : Colors.Surface, Colors.Border);
            if (Checked)
                using (var pen = new Pen(Enabled ? Colors.OnSelection : Colors.Muted, NeoPaint.Dip(g, 2)))
                {
                    g.DrawLine(pen, x + d / 4, y + d / 2, x + d * 2 / 5, y + d * 2 / 3);
                    g.DrawLine(pen, x + d * 2 / 5, y + d * 2 / 3, x + d * 3 / 4, y + d / 3);
                }
            int inset = x + d + NeoPaint.Dip(g, 5);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(inset, 0, Math.Max(1, Width - inset), Height),
                Enabled ? Colors.Text : Colors.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues) NeoPaint.Focus(g, slot, NeoPaint.Dip(g, NeoPaint.Radius.Badge), Colors);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            var size = base.GetPreferredSize(proposedSize);
            return new Size(size.Width + 10, Math.Max(size.Height, MinimumSize.Height));
        }
    }

    internal sealed class NeoSlider : TrackBar
    {
        internal NeoPalette Colors { get; set; }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { internal int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct DrawNotice
        {
            internal IntPtr Hwnd, Id;
            internal int Code, Stage;
            internal IntPtr Hdc;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr value, ref NativeRect rect);

        protected override void WndProc(ref Message m)
        {
            if (Colors != null && !SystemInformation.HighContrast)
            {
                if (m.Msg == 0x0014)
                {
                    m.Result = new IntPtr(1);
                    return;
                }
                if (m.Msg == 0x0318 && m.WParam != IntPtr.Zero)
                {
                    DrawTrack(m.WParam);
                    return;
                }
                if (m.Msg == 0x204e && m.LParam != IntPtr.Zero)
                {
                    var draw = (DrawNotice)Marshal.PtrToStructure(m.LParam, typeof(DrawNotice));
                    if (draw.Code == -12 && draw.Stage == 1 && draw.Hdc != IntPtr.Zero)
                    {
                        DrawTrack(draw.Hdc);
                        m.Result = new IntPtr(4);
                        return;
                    }
                }
            }
            base.WndProc(ref m);
        }

        private void DrawTrack(IntPtr dc)
        {
            var channel = new NativeRect();
            var thumb = new NativeRect();
            SendMessage(Handle, 0x041a, IntPtr.Zero, ref channel);
            SendMessage(Handle, 0x0419, IntPtr.Zero, ref thumb);
            using (var g = Graphics.FromHdc(dc))
            {
                g.Clear(Parent == null ? Colors.Base : Parent.BackColor);
                int y = Height / 2, d = NeoPaint.Dip(g, 14);
                int x = (thumb.Left + thumb.Right) / 2;
                int left = channel.Left + d / 2, right = Math.Max(left + 1, channel.Right - d / 2);
                NeoPaint.Card(g, new Rectangle(left, y - 2, right - left, 4), 2, Colors.Border, Color.Empty);
                NeoPaint.Card(g, new Rectangle(left, y - 2, Math.Max(1, x - left), 4), 2, Colors.Selection, Color.Empty);
                NeoPaint.Card(g, new Rectangle(x - d / 2, y - d / 2, d, d), d / 2,
                    Enabled ? Colors.Selection : Colors.Muted, Colors.Base);
                if (Focused && ShowFocusCues)
                    NeoPaint.Focus(g, Rectangle.Inflate(ClientRectangle, -1, -1),
                        NeoPaint.Dip(g, NeoPaint.Radius.Control), Colors);
            }
        }
    }

    internal sealed class NeoCandidateTile : Button
    {
        internal NeoPalette Colors { get; set; }
        internal Font DigitFont { get; set; }
        private bool hot;

        internal NeoCandidateTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UseVisualStyleBackColor = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Colors == null) return;
            var g = e.Graphics;
            g.Clear(Colors.Surface);
            bool digit = Text.Length > 2 && Text[1] == ' ';
            bool selected = BackColor == Colors.Selection;
            var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            NeoPaint.Card(g, bounds, NeoPaint.Dip(g, NeoPaint.Radius.Candidate), selected ? Colors.Selection :
                hot || !digit ? Colors.Base : Colors.Surface, selected ? Color.Empty :
                hot || !digit ? Colors.Border : Color.Empty);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (digit)
            {
                bool compact = Width < NeoPaint.Dip(g, 52);
                int inset = NeoPaint.Dip(g, compact ? 4 : 7), keyWidth = NeoPaint.Dip(g, compact ? 11 : 15);
                TextRenderer.DrawText(g, Text.Substring(0, 1), DigitFont,
                    new Rectangle(inset, 0, keyWidth, Height), selected ? ForeColor : Colors.Muted, flags);
                TextRenderer.DrawText(g, Text.Substring(3), Font,
                    new Rectangle(inset + keyWidth, 0, Math.Max(1, Width - inset - keyWidth - 4), Height),
                    ForeColor, flags | TextFormatFlags.HorizontalCenter);
            }
            else
                NeoPaint.Arrow(g, ClientRectangle, Text == "‹", ForeColor);
        }

        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    }

    internal sealed class NeoLogo : Control
    {
        internal NeoLogo()
        {
            AccessibleName = "ChineseStroke Neo";
            AccessibleRole = AccessibleRole.Graphic;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Coordinates from brand/cn-master.svg. Quadratic segments converted to cubic Beziers.
            var g = e.Graphics;
            float scale = Math.Min(Width / 240f, Height / 120f);
            g.TranslateTransform((Width - 240 * scale) / 2, (Height - 120 * scale) / 2);
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = new GraphicsPath())
            using (var pen = new Pen(ForeColor, 17) {StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round})
            {
                path.AddBezier(109, 30, 84, 6, 43, 13, 30, 43);
                path.AddBezier(30, 43, 10, 91, 63, 112, 94, 79);
                path.AddLine(94, 79, 127, 40);
                path.AddBezier(127, 40, 131, 104f / 3, 407f / 3, 107f / 3, 141, 43);
                path.AddLine(141, 43, 179, 83);
                path.AddBezier(179, 83, 553f / 3, 271f / 3, 565f / 3, 266f / 3, 191, 78);
                path.AddLine(191, 78, 205, 21);
                g.DrawPath(pen, path);
            }
        }
    }

    internal sealed class NeoTrayHeader : ToolStripLabel
    {
        internal NeoPalette Colors { get; set; }
        internal string Status
        {
            get { return status; }
            set { status = value; Text = "ChineseStroke Neo · " + value; }
        }
        private string status;

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Colors == null || SystemInformation.HighContrast) { base.OnPaint(e); return; }
            var g = e.Graphics;
            int x = NeoPaint.Dip(g, 9);
            int size = NeoPaint.Dip(g, 30);
            if (Image != null)
            {
                int imageSize = Math.Min(Image.Width, size);
                var interpolation = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Image, x + (size - imageSize) / 2, NeoPaint.Dip(g, 10) + (size - imageSize) / 2,
                    imageSize, imageSize);
                g.InterpolationMode = interpolation;
            }
            int textX = x + size + NeoPaint.Dip(g, 12);
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            using (var title = new Font(Font.FontFamily, 12, FontStyle.Bold))
                TextRenderer.DrawText(g, "ChineseStroke Neo", title,
                    new Rectangle(textX, NeoPaint.Dip(g, 5), Width - textX, NeoPaint.Dip(g, 23)), Colors.Text, flags);
            TextRenderer.DrawText(g, Status, Font,
                new Rectangle(textX, NeoPaint.Dip(g, 30), Width - textX, NeoPaint.Dip(g, 20)), Colors.Muted, flags);
        }
    }

    internal sealed class NeoMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly NeoPalette palette;
        private readonly bool tray;

        internal NeoMenuRenderer(NeoPalette value, bool tray = false) : base(new NeoMenuColors(value))
        {
            palette = value;
            this.tray = tray;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(palette.Surface);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            var box = e.ImageRectangle;
            int x = box.Left + box.Width / 2, y = box.Top + box.Height / 2;
            int d = NeoPaint.Dip(g, 4);
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(palette.Accent, Math.Max(1, NeoPaint.Dip(g, 2))))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen, x - d, y, x - d / 3, y + d / 2);
                g.DrawLine(pen, x - d / 3, y + d / 2, x + d, y - d / 2);
            }
            g.SmoothingMode = old;
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            NeoPaint.Card(e.Graphics, e.ToolStrip.ClientRectangle,
                NeoPaint.Dip(e.Graphics, NeoPaint.Radius.Window), Color.Empty, palette.Border);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;
            if (e.Item.Selected)
                NeoPaint.Card(g, new Rectangle(1, 1, e.Item.Width - 3, e.Item.Height - 3),
                    NeoPaint.Dip(g, NeoPaint.Radius.Control), palette.Base, palette.Border);
            var icon = e.Item.Tag as string;
            if (!tray || icon == null) return;
            var state = g.Save();
            float scale = g.DpiX / 96f;
            g.TranslateTransform(NeoPaint.Dip(g, 9), (e.Item.Height - 16 * scale) / 2);
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(e.Item.Enabled ? palette.Text : palette.Muted, 1.4f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                NeoButton.DrawIcon(g, pen, icon);
            }
            g.Restore(state);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? palette.Muted :
                e.Text == e.Item.Text ? palette.Text : palette.Muted;
            if (tray && e.Item.Tag is string)
                e.TextRectangle = e.Item.Text == e.Text
                    ? new Rectangle(NeoPaint.Dip(e.Graphics, 40), 0,
                        Math.Max(1, e.Item.Width - NeoPaint.Dip(e.Graphics, 96)), e.Item.Height)
                    : new Rectangle(e.TextRectangle.X, 0, e.TextRectangle.Width, e.Item.Height);
            base.OnRenderItemText(e);
        }
    }

    internal sealed class NeoMenuColors : ProfessionalColorTable
    {
        private readonly NeoPalette palette;
        internal NeoMenuColors(NeoPalette palette) { this.palette = palette; UseSystemColors = false; }
        public override Color ToolStripDropDownBackground { get { return palette.Base; } }
        public override Color MenuBorder { get { return palette.Border; } }
        public override Color MenuItemBorder { get { return palette.Border; } }
        public override Color MenuItemSelected { get { return palette.Surface; } }
        public override Color SeparatorDark { get { return palette.Border; } }
        public override Color SeparatorLight { get { return palette.Base; } }
    }
}
