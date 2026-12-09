using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>
    /// Группирует штатные элементы WinForms, рисуя спокойную рамку и заголовок
    /// одинаково в светлой и тёмной темах без изменения размеров и работы дочерних контролов.
    /// </summary>
    public sealed class StyledGroupBox : GroupBox
    {
        /// <summary>Доля цвета сетки в приглушённом контуре группы.</summary>
        private const float BorderMix = 0.72f;

        /// <summary>Включает буферизацию и собственную отрисовку контейнера.</summary>
        public StyledGroupBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>Обновляет подпись при изменении текста группы.</summary>
        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        /// <summary>
        /// Рисует скруглённый контур с разрывом под заголовок, используя ту же геометрию
        /// и не перекрывая дочерние поля, радиокнопки и списки.
        /// </summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            if (!ThemeApplication.IsStarted) { base.OnPaint(e); return; }
            DrawGroup(this, e.Graphics);
        }

        /// <summary>Рисует единую рамку и заголовок стандартной или специализированной группы.</summary>
        /// <param name="group">Исходная группа без изменения её компоновки.</param>
        /// <param name="graphics">Контекст рисования.</param>
        internal static void DrawGroup(GroupBox group, Graphics graphics)
        {
            ThemePalette palette = ThemeManager.PaletteFor(group);
            Color background = group.Parent != null ? group.Parent.BackColor : palette.Window;
            graphics.Clear(background);
            if (group.ClientSize.Width <= 2 || group.ClientSize.Height <= 2) return;

            int top = Math.Max(1, group.Font.Height / 2);
            int right = group.ClientSize.Width - 1;
            int bottom = group.ClientSize.Height - 1;
            if (bottom <= top) return;
            string caption = group.Text ?? string.Empty;
            Color frame = group.Enabled ? Blend(palette.Grid, background, BorderMix) : ThemeVisuals.InputBorderColor(false, false, palette);
            SmoothingMode previous = graphics.SmoothingMode;
            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = ThemeVisuals.InputPath(
                    Rectangle.FromLTRB(0, top, right, bottom)))
                using (Pen pen = new Pen(frame))
                    graphics.DrawPath(pen, path);
            }
            finally { graphics.SmoothingMode = previous; }

            if (caption.Length == 0) return;
            int available = Math.Max(1, right - 18);
            int labelWidth = TextRenderer.MeasureText(graphics, caption, group.Font,
                new Size(available, group.Font.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix).Width;
            labelWidth = Math.Min(available, labelWidth);
            using (Brush cover = new SolidBrush(background))
                graphics.FillRectangle(cover, 7, top - 1, Math.Max(1, Math.Min(right - 9, labelWidth + 8)), 3);
            Rectangle text = new Rectangle(9, 0, available, group.Font.Height + 2);
            TextRenderer.DrawText(graphics, caption, group.Font, text,
                group.Enabled ? palette.Text : ThemeVisuals.DisabledTextFor(palette),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.VerticalCenter);
        }

        /// <summary>Смешивает цвета для менее контрастного контура группы.</summary>
        /// <param name="line">Цвет структурных линий темы.</param>
        /// <param name="background">Цвет поверхности контейнера.</param>
        /// <param name="weight">Доля структурного цвета от 0 до 1.</param>
        private static Color Blend(Color line, Color background, float weight)
        {
            return Color.FromArgb(
                (int)Math.Round(line.R * weight + background.R * (1f - weight)),
                (int)Math.Round(line.G * weight + background.G * (1f - weight)),
                (int)Math.Round(line.B * weight + background.B * (1f - weight)));
        }
    }
}
