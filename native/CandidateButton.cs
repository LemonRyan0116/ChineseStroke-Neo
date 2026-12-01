using System;
using System.Drawing;
using System.Windows.Forms;

namespace T9StrokeNeo
{
    internal sealed class CandidateButton : Button
    {
        private readonly ToolTip hint;
        private string word = "", number = "";
        private bool selected, hovered;
        private Color ink, muted, accent, fill, highlight;

        internal CandidateButton(ToolTip hint)
        {
            this.hint = hint;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            TabStop = false;
            Margin = new Padding(1, 0, 1, 0);
            Dock = DockStyle.Fill;
        }

        internal int DesiredWidth()
        {
            return 29 + TextRenderer.MeasureText(word, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        }

        internal void Display(string label, string value, bool active, Color foreground, Color secondary,
            Color marker, Color surface, Color activeSurface)
        {
            word = value; number = label; selected = active;
            ink = foreground; muted = secondary; accent = marker; fill = surface; highlight = activeSurface;
            AccessibleName = number + " " + word;
            hint.SetToolTip(this, word);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(selected || hovered ? highlight : fill);
            if (selected)
                using (var marker = new SolidBrush(accent)) e.Graphics.FillRectangle(marker, 0, 5, 3, Math.Max(0, Height - 10));

            var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            using (var numberFont = new Font(Font.FontFamily, Math.Max(8, Font.Size * .68f)))
                TextRenderer.DrawText(e.Graphics, number, numberFont, new Rectangle(6, 0, 12, Height), muted, flags);
            TextRenderer.DrawText(e.Graphics, word, Font, new Rectangle(20, 0, Math.Max(1, Width - 23), Height),
                ink, flags | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
    }
}
