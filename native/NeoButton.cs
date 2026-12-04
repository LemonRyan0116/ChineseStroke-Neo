using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    internal class NeoButton : Button
    {
        private readonly string glyph;
        private bool hovered, pressed;
        private Color stroke, hover, ink, hoverInk;
        private NeoPalette theme;
        internal bool Navigation, CurrentPage, Primary, Bare;
        protected virtual bool IsDropdown { get { return false; } }

        internal void Style(NeoPalette value)
        {
            theme = value;
            Palette(value.Surface, value.Border, value.Base, value.Text, value.Accent);
        }

        internal NeoButton(string icon)
        {
            glyph = icon;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            UseVisualStyleBackColor = false;
        }

        internal void Palette(Color fill, Color border, Color highlight, Color text, Color icon, Color? highlightInk = null)
        {
            BackColor = fill; ForeColor = text; stroke = border; hover = highlight; ink = icon; hoverInk = highlightInk ?? text;
            Invalidate();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
            return new Size(Math.Max(96, text.Width + (glyph == null ? 30 : 47)), Math.Max(36, text.Height + 12));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent == null ? SystemColors.Control : Parent.BackColor);
            var rectangle = Rectangle.Inflate(ClientRectangle, -1, -1);
            int radius = NeoPaint.Dip(g, NeoPaint.Radius.Control);
            if (rectangle.Width < 12 || rectangle.Height < 12) return;
            Color fill = Enabled && (hovered || pressed) ? hover : BackColor;
            Color border = stroke;
            Color text = Enabled ? hovered || pressed ? hoverInk : ForeColor : SystemColors.GrayText;
            if (theme != null)
            {
                if (!Enabled) { fill = theme.Base; text = theme.Muted; }
                if (Bare)
                {
                    fill = hovered || pressed ? theme.Base : Color.Empty;
                    border = Color.Empty;
                }
                else if (Navigation)
                {
                    fill = CurrentPage || hovered ? theme.Surface : Color.Empty;
                    border = Color.Empty;
                    if (CurrentPage) text = theme.Accent;
                }
                else if (Primary && Enabled)
                {
                    fill = theme.Selection; text = theme.OnSelection; border = theme.Selection;
                }
            }
            NeoPaint.Card(g, rectangle, radius, fill, border);
            if (Navigation && CurrentPage && theme != null)
                NeoPaint.Card(g, new Rectangle(3, 5, 2, Height - 10), 1, theme.Accent, Color.Empty);
            if (glyph != null)
            {
                var state = g.Save();
                g.TranslateTransform(Text.Length == 0 ? (Width - 16) / 2f : 11, (Height - 16) / 2f);
                using (var pen = new Pen(Navigation ? text : Enabled && !hovered && !pressed ? ink : text, 1.45f))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    DrawIcon(g, pen, glyph);
                }
                g.Restore(state);
            }
            int offset = glyph == null ? IsDropdown || Navigation ? 13 : 6 : 34;
            if (IsDropdown)
            {
                using (var pen = new Pen(text, 1.25f))
                {
                    int x = Width - 19, y = Height / 2;
                    g.DrawLine(pen, x - 4, y - 2, x, y + 2);
                    g.DrawLine(pen, x, y + 2, x + 4, y - 2);
                }
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(offset, 0,
                Math.Max(1, Width - offset - (IsDropdown ? 29 : 6)), Height), text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis |
                (glyph == null && !IsDropdown && !Navigation ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
            if (Focused && ShowFocusCues)
            {
                if (theme != null) NeoPaint.Focus(g, rectangle, radius, theme);
                else ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(rectangle, -3, -3), text, BackColor);
            }
        }

        internal static void DrawIcon(Graphics g, Pen pen, string glyph)
        {
            switch (glyph)
            {
                case "keyboard":
                    g.DrawRectangle(pen, 1, 4, 14, 8);
                    for (int x = 4; x < 14; x += 3) g.DrawLine(pen, x, 7, x + 1, 7);
                    g.DrawLine(pen, 5, 9.5f, 11, 9.5f); break;
                case "book":
                    g.DrawRectangle(pen, 2, 2, 12, 12); g.DrawLine(pen, 8, 2, 8, 14); break;
                case "display":
                    g.DrawRectangle(pen, 1, 2, 14, 9); g.DrawLine(pen, 8, 11, 8, 14);
                    g.DrawLine(pen, 5, 14, 11, 14); break;
                case "sound":
                    g.DrawPolygon(pen, new[] {new Point(2, 6), new Point(5, 6), new Point(8, 3), new Point(8, 13),
                        new Point(5, 10), new Point(2, 10)});
                    g.DrawArc(pen, 6, 3, 8, 10, -63, 126); break;
                case "lock":
                    g.DrawArc(pen, 4, 1, 8, 10, 180, 180); g.DrawRectangle(pen, 2, 6, 12, 8); break;
                case "info":
                    g.DrawEllipse(pen, 1, 1, 14, 14); g.DrawLine(pen, 8, 7, 8, 12); g.DrawLine(pen, 8, 4, 8, 4.5f); break;
                case "close":
                    g.DrawLine(pen, 4, 4, 12, 12); g.DrawLine(pen, 12, 4, 4, 12); break;
                case "pause":
                    g.DrawLine(pen, 5, 3, 5, 13); g.DrawLine(pen, 11, 3, 11, 13); break;
                case "play":
                    g.DrawPolygon(pen, new[] {new Point(5, 2), new Point(13, 8), new Point(5, 14)}); break;
                case "power":
                    g.DrawArc(pen, 2, 3, 12, 12, -55, 290); g.DrawLine(pen, 8, 1, 8, 8); break;
                case "search":
                    g.DrawEllipse(pen, 2, 2, 8, 8); g.DrawLine(pen, 9.5f, 9.5f, 14, 14); break;
                case "copy":
                    g.DrawRectangle(pen, 5, 5, 9, 9);
                    g.DrawLines(pen, new[] {new Point(2, 11), new Point(2, 2), new Point(11, 2)}); break;
                case "clear":
                    g.DrawLine(pen, 2, 4, 14, 4); g.DrawLine(pen, 6, 2, 10, 2);
                    g.DrawLines(pen, new[] {new Point(4, 4), new Point(5, 14), new Point(11, 14), new Point(12, 4)}); break;
                case "mark":
                    g.DrawLine(pen, 3, 5, 6, 5); g.DrawLine(pen, 10, 5, 13, 5);
                    g.DrawLine(pen, 5, 7, 3, 10); g.DrawLine(pen, 12, 7, 10, 10); break;
                case "file":
                    g.DrawLines(pen, new[] {new Point(3, 14), new Point(3, 2), new Point(9, 2), new Point(13, 6), new Point(13, 14), new Point(3, 14)});
                    g.DrawLine(pen, 9, 2, 9, 6); g.DrawLine(pen, 9, 6, 13, 6); break;
                case "reset":
                    g.DrawArc(pen, 3, 3, 10, 10, -95, 295);
                    g.DrawLines(pen, new[] {new Point(3, 3), new Point(3, 7), new Point(7, 7)}); break;
                case "pin":
                    g.DrawLines(pen, new[] {new Point(6, 2), new Point(11, 7), new Point(9, 7), new Point(7, 10), new Point(3, 6), new Point(6, 4), new Point(6, 2)});
                    g.DrawLine(pen, 5, 8, 2, 13); break;
                case "settings":
                    var gear = new PointF[32];
                    for (int i = 0; i < gear.Length; i++)
                    {
                        double angle = (i - 1.5) * Math.PI / 16;
                        double radius = i % 4 == 1 || i % 4 == 2 ? 7 : 5.2;
                        gear[i] = new PointF(8 + (float)(radius * Math.Cos(angle)), 8 + (float)(radius * Math.Sin(angle)));
                    }
                    g.DrawPolygon(pen, gear);
                    g.DrawEllipse(pen, 5.6f, 5.6f, 4.8f, 4.8f);
                    break;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    internal sealed class NeoChoice : NeoButton
    {
        private readonly NeoMenuStrip menu = new NeoMenuStrip {ShowImageMargin = false, ShowCheckMargin = true,
            Padding = new Padding(6, 5, 6, 5)};
        private readonly ToolStripMenuItem[] choices;
        private int selected = -1;
        private NeoPalette palette;
        internal event EventHandler SelectedIndexChanged;
        protected override bool IsDropdown { get { return true; } }

        internal NeoChoice(string label, params string[] labels) : base(null)
        {
            AccessibleName = label;
            AccessibleRole = AccessibleRole.ComboBox;
            AutoSize = false;
            Size = new Size(225, 36);
            choices = new ToolStripMenuItem[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var choice = new ToolStripMenuItem(labels[i]) {Padding = new Padding(4, 5, 4, 5)};
                choice.Click += delegate { SelectedIndex = index; };
                choices[i] = choice;
                menu.Items.Add(choice);
            }
            Click += delegate
            {
                menu.MinimumSize = new Size(Width, 0);
                menu.Show(this, new Point(0, Height));
            };
        }

        internal int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                for (int i = 0; i < choices.Length; i++) choices[i].Checked = i == value;
                Text = choices[value].Text;
                AccessibleDescription = choices[value].Text;
                var changed = SelectedIndexChanged;
                if (changed != null) changed(this, EventArgs.Empty);
            }
        }

        internal string SelectedText { get { return choices[selected].Text; } }

        internal void StyleMenu(NeoPalette current)
        {
            if (ReferenceEquals(palette, current)) return;
            palette = current;
            menu.Colors = palette;
            menu.Renderer = SystemInformation.HighContrast ? (ToolStripRenderer)new ToolStripSystemRenderer() :
                new NeoMenuRenderer(palette);
            foreach (var choice in choices) choice.ForeColor = palette.Text;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Up || e.KeyData == Keys.Down)
            {
                SelectedIndex = Math.Min(choices.Length - 1, Math.Max(0, selected + (e.KeyData == Keys.Up ? -1 : 1)));
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }
}
