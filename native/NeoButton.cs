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
        private Color stroke, hover, ink;

        internal NeoButton(string icon)
        {
            glyph = icon;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            UseVisualStyleBackColor = false;
        }

        internal void Palette(Color fill, Color border, Color highlight, Color text, Color icon)
        {
            BackColor = fill; ForeColor = text; stroke = border; hover = highlight; ink = icon;
            Invalidate();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
            return new Size(Math.Max(35, text.Width + (glyph == null ? 20 : 42)), Math.Max(30, text.Height + 11));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent == null ? SystemColors.Control : Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rectangle = new Rectangle(1, 1, Width - 3, Height - 3);
            if (rectangle.Width < 12 || rectangle.Height < 12) return;
            using (var shape = new GraphicsPath())
            {
                const int d = 12;
                shape.AddArc(rectangle.X, rectangle.Y, d, d, 180, 90);
                shape.AddArc(rectangle.Right - d, rectangle.Y, d, d, 270, 90);
                shape.AddArc(rectangle.Right - d, rectangle.Bottom - d, d, d, 0, 90);
                shape.AddArc(rectangle.X, rectangle.Bottom - d, d, d, 90, 90);
                shape.CloseFigure();
                using (var brush = new SolidBrush(Enabled && (hovered || pressed) ? hover : BackColor)) g.FillPath(brush, shape);
                using (var border = new Pen(stroke)) g.DrawPath(border, shape);
            }
            Color text = Enabled ? ForeColor : SystemColors.GrayText;
            if (glyph != null)
            {
                var state = g.Save();
                g.TranslateTransform(Text.Length == 0 ? (Width - 16) / 2f : 11, (Height - 16) / 2f);
                using (var pen = new Pen(Enabled ? ink : text, 1.45f))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    DrawIcon(g, pen);
                }
                g.Restore(state);
            }
            int offset = glyph == null ? 6 : 32;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(offset, 0, Math.Max(1, Width - offset - 6), Height), text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis |
                (glyph == null ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(rectangle, -4, -4), text, BackColor);
        }

        private void DrawIcon(Graphics g, Pen pen)
        {
            switch (glyph)
            {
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
    }

    internal sealed class NeoChoice : NeoButton
    {
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem[] choices;
        private int selected;

        internal NeoChoice(string label, int width, int selected, params string[] labels) : base(null)
        {
            AccessibleName = label;
            AutoSize = false;
            Size = new Size(width, 31);
            choices = new ToolStripMenuItem[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var choice = new ToolStripMenuItem(labels[i]);
                choice.Click += delegate { SelectChoice(index); };
                choices[i] = choice;
                menu.Items.Add(choice);
            }
            SelectChoice(selected);
            Click += delegate { menu.Show(this, new Point(0, Height)); };
        }

        internal int SelectedIndex { get { return selected; } }

        private void SelectChoice(int index)
        {
            selected = index;
            for (int i = 0; i < choices.Length; i++) choices[i].Checked = i == index;
            Text = choices[index].Text + "  ▾";
            AccessibleDescription = choices[index].Text;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }
}
