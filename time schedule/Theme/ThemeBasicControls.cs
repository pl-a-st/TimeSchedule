using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Оформляет кнопки, переключатели и подписи без замены штатных объектов WinForms.</summary>
    internal static class ThemeBasicControls
    {
        /// <summary>Однократно подключённые обработчики визуальных состояний, не удерживающие закрытые окна.</summary>
        private static readonly ConditionalWeakTable<Control, VisualState> attached = new ConditionalWeakTable<Control, VisualState>();

        /// <summary>Хранит состояние клавиатурного нажатия без подмены штатной обработки Space.</summary>
        private sealed class VisualState
        {
            /// <summary>Клавиша Space удерживается на текущей кнопке или переключателе.</summary>
            internal bool SpaceDown;
        }

        /// <summary>Проверяет принадлежность контрола окну с единым оформлением в работающем приложении.</summary>
        /// <param name="control">Оформляемый контрол.</param>
        internal static bool IsPilot(Control control)
        {
            return ThemeApplication.IsStarted && control.FindForm() is StyledWindowForm;
        }

        /// <summary>Подключает визуальные свойства базовых контролов после формирования дерева формы.</summary>
        /// <param name="control">Исходный контрол с неизменёнными событиями и значениями.</param>
        /// <param name="palette">Активная палитра.</param>
        /// <returns>Признак обработки данного типа.</returns>
        internal static bool Apply(Control control, ThemePalette palette)
        {
            if (control is ButtonBase button && (button is Button || button is CheckBox || button is RadioButton))
                ApplyButton(button, palette);
            else if (control is Label label)
                ApplyLabel(label, palette);
            else return false;
            if (!attached.TryGetValue(control, out _))
            {
                attached.Add(control, new VisualState());
                control.Paint += PaintControl;
                control.EnabledChanged += EnabledChanged;
                control.Disposed += Disposed;
                if (control is ButtonBase)
                {
                    control.KeyDown += ChoiceKeyDown;
                    control.KeyUp += ChoiceKeyUp;
                    control.LostFocus += ChoiceLostFocus;
                }
            }
            return true;
        }

        /// <summary>Различает кнопочную поверхность и штатную разметку флажка или радиокнопки.</summary>
        /// <param name="button">Проверяемая кнопка или переключатель.</param>
        private static bool IsPushButton(ButtonBase button)
        {
            return button is Button || button is CheckBox check && check.Appearance == Appearance.Button ||
                button is RadioButton radio && radio.Appearance == Appearance.Button;
        }

        /// <summary>Возвращает фон непосредственного контейнера для согласования скруглений и подписей.</summary>
        /// <param name="control">Контрол, для которого нужен фон.</param>
        /// <param name="palette">Палитра при отсутствии родителя.</param>
        private static Color ParentBackground(Control control, ThemePalette palette)
        {
            return control.Parent != null ? control.Parent.BackColor : palette.Window;
        }

        /// <summary>Настраивает штатный Flat-адаптер: он продолжает обрабатывать мышь, Space, фокус и диалоговые результаты.</summary>
        /// <param name="button">Кнопка или переключатель.</param>
        /// <param name="palette">Цвета текущей темы.</param>
        private static void ApplyButton(ButtonBase button, ThemePalette palette)
        {
            bool push = IsPushButton(button);
            bool accent = ThemeControlAppearance.IsAccentButton(button);
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = push ? 0 : 1;
            button.FlatAppearance.BorderColor = palette.Grid;
            button.FlatAppearance.MouseOverBackColor = push ? palette.ButtonHover : ParentBackground(button, palette);
            button.FlatAppearance.MouseDownBackColor = palette.ButtonPressed;
            button.FlatAppearance.CheckedBackColor = palette.ButtonHover;
            button.BackColor = push ? (!button.Enabled ? palette.ButtonDisabled : accent ? palette.Accent : palette.Button) :
                ParentBackground(button, palette);
            button.ForeColor = button.Enabled ? palette.Text : palette.MutedText;
        }

        /// <summary>Согласует фон подписей и состояния ссылок с темой, не меняя LinkArea, Links и LinkBehavior.</summary>
        /// <param name="label">Исходная подпись или ссылка.</param>
        /// <param name="palette">Цвета текущей темы.</param>
        private static void ApplyLabel(Label label, ThemePalette palette)
        {
            label.BackColor = ParentBackground(label, palette);
            label.ForeColor = label.Enabled ? palette.Text : palette.MutedText;
            if (label is LinkLabel link)
            {
                link.LinkColor = ThemeManager.Current == ThemeKind.Dark ? palette.Focus : palette.MutedText;
                link.ActiveLinkColor = palette.Text;
                link.VisitedLinkColor = ThemeManager.Current == ThemeKind.Dark ? palette.MutedText : palette.Text;
                link.DisabledLinkColor = palette.MutedText;
            }
        }

        /// <summary>Пересчитывает цвета при изменении собственной или унаследованной доступности.</summary>
        private static void EnabledChanged(object sender, EventArgs e)
        {
            var control = (Control)sender;
            if (control.IsDisposed || !IsPilot(control)) return;
            if (!control.Enabled) SetSpaceState(control, false);
            Apply(control, ThemeManager.PaletteFor(control));
            control.Invalidate();
        }

        /// <summary>Освобождает все подписки данного оформителя вместе с контролом.</summary>
        private static void Disposed(object sender, EventArgs e)
        {
            var control = (Control)sender;
            control.Paint -= PaintControl;
            control.EnabledChanged -= EnabledChanged;
            control.Disposed -= Disposed;
            if (control is ButtonBase)
            {
                control.KeyDown -= ChoiceKeyDown;
                control.KeyUp -= ChoiceKeyUp;
                control.LostFocus -= ChoiceLostFocus;
            }
            attached.Remove(control);
        }

        /// <summary>Отмечает удержание Space исключительно для визуализации.</summary>
        private static void ChoiceKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) SetSpaceState((Control)sender, true);
        }

        /// <summary>Сбрасывает состояние визуального нажатия после отпускания Space.</summary>
        private static void ChoiceKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) SetSpaceState((Control)sender, false);
        }

        /// <summary>Сбрасывает состояние клавиши при уходе фокуса.</summary>
        private static void ChoiceLostFocus(object sender, EventArgs e) { SetSpaceState((Control)sender, false); }

        /// <summary>Обновляет только визуальный флаг; e.Handled и обработчики Click остаются штатными.</summary>
        private static void SetSpaceState(Control control, bool pressed)
        {
            if (!attached.TryGetValue(control, out VisualState state) || state.SpaceDown == pressed) return;
            state.SpaceDown = pressed;
            if (!control.IsDisposed && IsPilot(control)) control.Invalidate();
        }

        /// <summary>Дополняет штатное рисование без изменения размеров, дочерних контролов или hit-test.</summary>
        /// <param name="sender">Исходный контрол.</param>
        /// <param name="e">Контекст штатного рисования.</param>
        private static void PaintControl(object sender, PaintEventArgs e)
        {
            var control = (Control)sender;
            if (!IsPilot(control) || control.ClientSize.Width < 2 || control.ClientSize.Height < 2) return;
            ThemePalette palette = ThemeManager.PaletteFor(control);
            if (control is ButtonBase button)
            {
                if (IsPushButton(button)) PaintPushButton(button, e.Graphics, palette);
                else if (IsSimpleChoice(button)) PaintChoice(button, e.Graphics, palette);
            }
            else if (control is Label label && !label.Enabled && IsPlainLabel(label))
                PaintDisabledLabel(label, e.Graphics, palette);
        }

        /// <summary>Проверяет, можно ли заменить лишь подпись без потери изображения, мнемоники или специальной разметки.</summary>
        /// <param name="button">Проверяемый ButtonBase.</param>
        private static bool IsPlainButton(ButtonBase button)
        {
            return button.Image == null && button.ImageList == null && button.BackgroundImage == null &&
                !button.UseCompatibleTextRendering && button.RightToLeft != RightToLeft.Yes &&
                !button.AutoEllipsis && (!button.UseMnemonic || !button.Text.Contains("&")) &&
                button.Padding == Padding.Empty;
        }

        /// <summary>Проверяет простой переключатель; сложные варианты сохраняют штатный рендерер WinForms.</summary>
        /// <param name="button">Проверяемый переключатель.</param>
        private static bool IsSimpleChoice(ButtonBase button)
        {
            return IsPlainButton(button) && (button.Parent == null || button.Parent.BackgroundImage == null) &&
                button.TextAlign == ContentAlignment.MiddleLeft &&
                (button is CheckBox check && check.CheckAlign == ContentAlignment.MiddleLeft ||
                button is RadioButton radio && radio.CheckAlign == ContentAlignment.MiddleLeft) &&
                button.ClientSize.Height >= 16 && button.ClientSize.Width >= 24;
        }

        /// <summary>Оставляет штатные изображения, ссылки с несколькими областями и специальную разметку без перекрытия.</summary>
        /// <param name="label">Проверяемая подпись.</param>
        private static bool IsPlainLabel(Label label)
        {
            if (label.Image != null || label.ImageList != null || label.BackgroundImage != null ||
                label.UseCompatibleTextRendering || label.AutoEllipsis || label.RightToLeft == RightToLeft.Yes ||
                label.Padding != Padding.Empty || label.UseMnemonic && label.Text.Contains("&") || label.Text.Contains("\n")) return false;
            if (label is LinkLabel link)
                return link.Links.Count == 1 && link.Links[0].Start == 0 && (link.Links[0].Length < 0 || link.Links[0].Length >= link.Text.Length);
            return true;
        }

        /// <summary>Полностью заменяет поверхность простой кнопки, не маскируя углы поверх системной заливки.</summary>
        /// <param name="button">Исходная кнопка со штатной обработкой ввода.</param>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="palette">Активная палитра.</param>
        private static void PaintPushButton(ButtonBase button, Graphics graphics, ThemePalette palette)
        {
            if (!IsPlainButton(button) || button.Region != null ||
                button.Parent != null && button.Parent.BackgroundImage != null) return;
            Rectangle bounds = new Rectangle(0, 0, button.ClientSize.Width - 1, button.ClientSize.Height - 1);
            if (bounds.Width < 1 || bounds.Height < 1) return;
            bool hovered = button.Enabled && button.ClientRectangle.Contains(button.PointToClient(Cursor.Position));
            bool pressed = button.Enabled && (hovered && button.Capture && (Control.MouseButtons & MouseButtons.Left) != 0 ||
                button.Focused && attached.TryGetValue(button, out VisualState state) && state.SpaceDown);
            bool accent = ThemeControlAppearance.IsAccentButton(button);
            bool selected = button is CheckBox check && check.CheckState != CheckState.Unchecked ||
                button is RadioButton radio && radio.Checked;
            Color fill = !button.Enabled ? palette.ButtonDisabled : pressed ? palette.ButtonPressed :
                hovered ? palette.ButtonHover : accent ? palette.Accent : selected ? palette.ButtonHover : palette.Button;
            int radius = button is ButtonForShedule square && square.ThemeSquareCorners ? 0 :
                button is StyledButton custom ? custom.CornerRadius : ThemeVisuals.InputCornerRadius;
            if (button is Button actual)
            {
                ButtonGeometry geometry = ThemeButtonGeometry.GetGeometry(actual);
                if (geometry == ButtonGeometry.Square) radius = 0;
                else if (geometry == ButtonGeometry.Rounded) radius = ThemeVisuals.InputCornerRadius;
            }
            GraphicsState saved = graphics.Save();
            try
            {
                StyledButton.DrawBackground(graphics, bounds, ParentBackground(button, palette), fill, radius);
                DrawButtonText(graphics, button.Text, button.Font, bounds,
                    button.Enabled ? palette.Text : palette.MutedText, button.TextAlign);
                if (button.Enabled && button.Focused && bounds.Width > 7 && bounds.Height > 7)
                {
                    int inset = Math.Min(4, Math.Min(bounds.Width, bounds.Height) / 4);
                    graphics.PixelOffsetMode = PixelOffsetMode.None;
                    DrawFocus(graphics, Rectangle.Inflate(bounds, -inset, -inset),
                        Math.Min(radius, 3), palette.ButtonFocus);
                }
            }
            finally { graphics.Restore(saved); }
        }

        /// <summary>Рисует простой флажок или радиокнопку в одной геометрии, не вмешиваясь в AutoCheck и CheckedChanged.</summary>
        /// <param name="button">Флажок или радиокнопка.</param>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="palette">Активная палитра.</param>
        private static void PaintChoice(ButtonBase button, Graphics graphics, ThemePalette palette)
        {
            Rectangle bounds = button.ClientRectangle;
            bool hovered = button.Enabled && bounds.Contains(button.PointToClient(Cursor.Position));
            bool pressed = button.Enabled && (hovered && button.Capture && (Control.MouseButtons & MouseButtons.Left) != 0 ||
                button.Focused && attached.TryGetValue(button, out VisualState state) && state.SpaceDown);
            Color background = ParentBackground(button, palette);
            using (var brush = new SolidBrush(background)) graphics.FillRectangle(brush, bounds);
            int size = Math.Max(8, Math.Min((int)Math.Round(12 * graphics.DpiX / 96f),
                Math.Min(bounds.Height - 4, bounds.Width / 2)));
            int inset = Math.Max(2, (int)Math.Round(2 * graphics.DpiX / 96f));
            Rectangle glyph = new Rectangle(inset, (bounds.Height - size) / 2, size, size);
            bool selected = button is CheckBox check ? check.CheckState != CheckState.Unchecked : ((RadioButton)button).Checked;
            Color fill = !button.Enabled ? palette.ButtonDisabled : pressed ? palette.ButtonPressed :
                hovered ? palette.ButtonHover : selected ? palette.Accent : palette.Surface;
            Color ink = button.Enabled ? palette.Text : palette.MutedText;
            DrawChoiceGlyph(graphics, button, glyph, fill, ink, button.Enabled ? palette.MutedText : palette.Grid);
            int textLeft = glyph.Right + Math.Max(3, (int)Math.Round(5 * graphics.DpiX / 96f));
            Rectangle caption = new Rectangle(textLeft, 0, Math.Max(0, bounds.Width - textLeft), bounds.Height);
            if (caption.Width > 0)
                DrawButtonText(graphics, button.Text, button.Font, caption, ink, ContentAlignment.MiddleLeft);
            if (button.Focused && caption.Width > 2)
                DrawFocus(graphics, Rectangle.Inflate(glyph, 2, 2), button is RadioButton ? 4 : 2, palette.Focus);
        }

        /// <summary>Рисует непрерывный тематический индикатор фокуса вместо системного пунктира.</summary>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="bounds">Внутренние границы индикатора.</param>
        /// <param name="radius">Радиус скругления индикатора.</param>
        /// <param name="color">Цвет фокуса.</param>
        internal static void DrawFocus(Graphics graphics, Rectangle bounds, int radius, Color color)
        {
            if (bounds.Width < 2 || bounds.Height < 2) return;
            GraphicsState saved = graphics.Save();
            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = StyledButton.RoundedRectangle(bounds, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2)))
                using (var pen = new Pen(color)) graphics.DrawPath(pen, path);
            }
            finally { graphics.Restore(saved); }
        }

        /// <summary>Различает пустое, выбранное и промежуточное состояние, используя только фактическое состояние контрола.</summary>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="button">Переключатель, задающий состояние символа.</param>
        /// <param name="glyph">Границы символа.</param>
        /// <param name="fill">Цвет поверхности.</param>
        /// <param name="ink">Цвет отметки.</param>
        /// <param name="border">Цвет границы.</param>
        private static void DrawChoiceGlyph(Graphics graphics, ButtonBase button, Rectangle glyph, Color fill, Color ink, Color border)
        {
            GraphicsState saved = graphics.Save();
            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(fill))
                using (var mark = new SolidBrush(ink))
                using (var outline = new Pen(border))
                {
                    if (button is RadioButton radio)
                    {
                        graphics.FillEllipse(brush, glyph);
                        graphics.DrawEllipse(outline, glyph);
                        if (radio.Checked)
                        {
                            int inset = Math.Max(2, glyph.Width / 4);
                            graphics.FillEllipse(mark, Rectangle.Inflate(glyph, -inset, -inset));
                        }
                    }
                    else if (button is CheckBox check) DrawCheckGlyph(graphics, glyph, check.CheckState, fill, ink, border);
                }
            }
            finally { graphics.Restore(saved); }
        }

        /// <summary>Рисует общий символ трёх состояний флажка в кнопках, списках и таблицах.</summary>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="glyph">Границы символа.</param>
        /// <param name="state">Фактическое состояние флажка.</param>
        /// <param name="fill">Цвет заливки.</param>
        /// <param name="ink">Цвет отметки.</param>
        /// <param name="border">Цвет рамки.</param>
        internal static void DrawCheckGlyph(Graphics graphics, Rectangle glyph, CheckState state, Color fill, Color ink, Color border)
        {
            if (glyph.Width < 4 || glyph.Height < 4) return;
            GraphicsState saved = graphics.Save();
            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(fill)) graphics.FillRectangle(brush, glyph);
                using (var outline = new Pen(border)) graphics.DrawRectangle(outline, glyph);
                if (state == CheckState.Indeterminate)
                    using (var mark = new SolidBrush(ink)) graphics.FillRectangle(mark, glyph.Left + glyph.Width / 4,
                        glyph.Top + glyph.Height * 5 / 12, glyph.Width / 2, Math.Max(2, glyph.Height / 4));
                else if (state == CheckState.Checked)
                    using (var pen = new Pen(ink, 1.5f)) graphics.DrawLines(pen, new[] {
                        new Point(glyph.Left + glyph.Width / 6, glyph.Top + glyph.Height / 2),
                        new Point(glyph.Left + glyph.Width * 5 / 12, glyph.Top + glyph.Height * 3 / 4),
                        new Point(glyph.Left + glyph.Width * 5 / 6, glyph.Top + glyph.Height / 4) });
            }
            finally { graphics.Restore(saved); }
        }

        /// <summary>Исправляет контраст отключённой однострочной подписи без изменения её размеров и свойств.</summary>
        /// <param name="label">Недоступная подпись.</param>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="palette">Активная палитра.</param>
        private static void PaintDisabledLabel(Label label, Graphics graphics, ThemePalette palette)
        {
            using (var brush = new SolidBrush(label.BackColor)) graphics.FillRectangle(brush, label.ClientRectangle);
            TextRenderer.DrawText(graphics, label.Text, label.Font, label.ClientRectangle, palette.MutedText, TextFlags(label.TextAlign));
        }

        /// <summary>Рисует однострочную или многострочную подпись, сохраняя заданное выравнивание.</summary>
        /// <param name="graphics">Контекст отрисовки.</param>
        /// <param name="caption">Текст кнопки или переключателя.</param>
        /// <param name="font">Шрифт подписи.</param>
        /// <param name="bounds">Доступная область текста.</param>
        /// <param name="color">Цвет текущего состояния.</param>
        /// <param name="alignment">Выравнивание подписи.</param>
        private static void DrawButtonText(Graphics graphics, string caption, Font font,
            Rectangle bounds, Color color, ContentAlignment alignment)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            TextFormatFlags flags = TextFlags(alignment);
            if (caption.IndexOf('\n') >= 0)
            {
                bool centered = (flags & TextFormatFlags.VerticalCenter) != 0;
                bool bottom = (flags & TextFormatFlags.Bottom) != 0;
                flags &= ~(TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Bottom);
                flags |= TextFormatFlags.WordBreak;
                int height = Math.Min(bounds.Height, TextRenderer.MeasureText(graphics, caption, font,
                    new Size(bounds.Width, int.MaxValue), flags).Height);
                if (centered) bounds.Y += (bounds.Height - height) / 2;
                else if (bottom) bounds.Y += bounds.Height - height;
                bounds.Height = height;
            }
            TextRenderer.DrawText(graphics, caption, font, bounds, color, flags);
        }

        /// <summary>Сохраняет заданное разработчиком выравнивание однострочного текста.</summary>
        /// <param name="alignment">Выравнивание исходного контрола.</param>
        private static TextFormatFlags TextFlags(ContentAlignment alignment)
        {
            TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping;
            if (alignment == ContentAlignment.TopCenter || alignment == ContentAlignment.MiddleCenter || alignment == ContentAlignment.BottomCenter)
                flags |= TextFormatFlags.HorizontalCenter;
            else if (alignment == ContentAlignment.TopRight || alignment == ContentAlignment.MiddleRight || alignment == ContentAlignment.BottomRight)
                flags |= TextFormatFlags.Right;
            if (alignment == ContentAlignment.MiddleLeft || alignment == ContentAlignment.MiddleCenter || alignment == ContentAlignment.MiddleRight)
                flags |= TextFormatFlags.VerticalCenter;
            else if (alignment == ContentAlignment.BottomLeft || alignment == ContentAlignment.BottomCenter || alignment == ContentAlignment.BottomRight)
                flags |= TextFormatFlags.Bottom;
            return flags;
        }
    }
}
