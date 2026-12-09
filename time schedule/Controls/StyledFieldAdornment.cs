using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>
    /// Общая рамка существующего поля без смены родителя, координат и экземпляра контрола.
    /// Используется в компоновке, которая не допускает переноса полей в оболочки.
    /// </summary>
    internal sealed class StyledFieldAdornment : Control
    {
        /// <summary>Оформляемый штатный контрол, сохраняющий свои события и значения.</summary>
        private readonly Control field;
        /// <summary>Стрелка раскрытия для обычного ComboBox, если собственная оболочка не используется.</summary>
        private readonly ComboDropDownGlyph dropDownGlyph;
        /// <summary>Предотвращает рекурсивную компоновку.</summary>
        private bool synchronizing;

        /// <summary>Создаёт рамку над существующим полем без перемещения поля.</summary>
        /// <param name="target">Существующее поле ввода, геометрия которого сохраняется.</param>
        internal StyledFieldAdornment(Control target)
        {
            field = target ?? throw new ArgumentNullException(nameof(target));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            if (field is ComboBox combo) dropDownGlyph = new ComboDropDownGlyph(combo);
            if (field is TextBox text)
            {
                SetStyle(ControlStyles.Selectable, false);
                text.BorderStyleChanged += FieldChanged;
                text.HandleCreated += FieldChanged;
                text.BackColorChanged += FieldChanged;
            }
            field.LocationChanged += FieldChanged;
            field.SizeChanged += FieldChanged;
            field.VisibleChanged += FieldChanged;
            field.EnabledChanged += FieldChanged;
            field.ParentChanged += FieldParentChanged;
            field.Enter += FieldFocusChanged;
            field.Leave += FieldFocusChanged;
            field.Disposed += FieldDisposed;
            ThemeManager.Changed += ThemeChanged;
            AttachToParent();
        }

        /// <summary>Подключает декоративные компоненты как соседние элементы, а не как родителей поля.</summary>
        private void AttachToParent()
        {
            if (field.IsDisposed || IsDisposed) return;
            if (!ReferenceEquals(Parent, field.Parent))
            {
                if (Parent != null)
                {
                    Parent.Layout -= ParentLayout;
                    if (field is TextBox) Parent.Controls.Remove(this);
                }
                if (field.Parent == null) { Visible = false; return; }
                field.Parent.Controls.Add(this);
                field.Parent.Layout += ParentLayout;
            }
            if (dropDownGlyph != null) dropDownGlyph.AttachTo(field.Parent);
            SyncBounds();
        }

        /// <summary>Синхронизирует визуальную границу с положением исходного поля.</summary>
        private void SyncBounds()
        {
            if (synchronizing || IsDisposed || field.IsDisposed || field.Parent == null) return;
            synchronizing = true;
            try
            {
                Rectangle bounds = field.Bounds;
                if (Bounds != bounds) Bounds = bounds;
                if (Visible != field.Visible) Visible = field.Visible;
                if (Visible && Parent.Controls.GetChildIndex(this) != 0) BringToFront();
                UpdateHitRegion();
                if (dropDownGlyph != null) dropDownGlyph.SyncWith(field);
                Invalidate();
            }
            finally { synchronizing = false; }
        }

        /// <summary>Оставляет доступной всю внутреннюю область штатного поля ввода.</summary>
        private void UpdateHitRegion()
        {
            if (field is TextBox text)
            {
                UpdateTextBorderRegion(text);
                return;
            }
            if (Width < 3 || Height < 3) return;
            int edge = field is NumericUpDown ? 2 : 1;
            using (var border = new Region(new Rectangle(0, 0, Width, edge)))
            {
                border.Union(new Rectangle(0, Height - edge, Width, edge));
                border.Union(new Rectangle(0, 0, edge, Height));
                border.Union(new Rectangle(Width - edge, 0, edge, Height));
                int corner = Math.Min(ThemeVisuals.InputCornerRadius + 1, Math.Min(Width, Height));
                border.Union(new Rectangle(0, 0, corner, corner));
                border.Union(new Rectangle(Width - corner, 0, corner, corner));
                border.Union(new Rectangle(0, Height - corner, corner, corner));
                border.Union(new Rectangle(Width - corner, Height - corner, corner, corner));
                Region old = Region;
                Region = border.Clone();
                if (old != null) old.Dispose();
            }
        }

        /// <summary>Ограничивает накладку нативной неклиентской рамкой, исключая всю область редактирования.</summary>
        /// <param name="text">Поле с сохранённой штатной рамкой и геометрией.</param>
        private void UpdateTextBorderRegion(TextBox text)
        {
            using (var border = new Region())
            {
                border.MakeEmpty();
                if (text.IsHandleCreated && text.Parent != null && text.BorderStyle != BorderStyle.None &&
                    Width >= 3 && Height >= 3)
                {
                    Rectangle client = text.Parent.RectangleToClient(text.RectangleToScreen(text.ClientRectangle));
                    client.Offset(-text.Left, -text.Top);
                    border.Union(ClientRectangle);
                    border.Exclude(client);
                }
                Region previous = Region;
                Region = border.Clone();
                if (previous != null) previous.Dispose();
            }
        }

        /// <summary>Оставляет штатному TextBox обработку мыши даже на декоративной границе.</summary>
        /// <param name="m">Сообщение окна декоративной рамки.</param>
        protected override void WndProc(ref Message m)
        {
            const int WmNcHitTest = 0x0084;
            const int HtTransparent = -1;
            if (field is TextBox && m.Msg == WmNcHitTest)
            {
                m.Result = new IntPtr(HtTransparent);
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>Рисует скруглённый контур и маскирует прямые углы исходного поля его собственным цветом.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette palette = ThemeManager.PaletteFor(this);
            e.Graphics.Clear(Parent == null ? palette.Window : Parent.BackColor);
            if (Width < 3 || Height < 3) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = ThemeVisuals.InputPath(new Rectangle(0, 0, Width - 1, Height - 1)))
            using (SolidBrush surface = new SolidBrush(field.BackColor))
            using (Pen pen = new Pen(ThemeVisuals.InputBorderColor(field.Enabled, field.ContainsFocus, palette)))
            {
                e.Graphics.FillPath(surface, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        /// <summary>Обновляет декоратор после перемещения или смены состояния поля.</summary>
        private void FieldChanged(object sender, EventArgs e) { SyncBounds(); }
        /// <summary>Повторно подключает рамку при внешней смене контейнера.</summary>
        private void FieldParentChanged(object sender, EventArgs e) { AttachToParent(); }
        /// <summary>Обновляет расположение при компоновке соседних элементов.</summary>
        private void ParentLayout(object sender, LayoutEventArgs e) { SyncBounds(); }
        /// <summary>Отображает фокус на внешней рамке.</summary>
        private void FieldFocusChanged(object sender, EventArgs e)
        {
            Invalidate();
            if (dropDownGlyph != null) dropDownGlyph.Invalidate();
        }
        /// <summary>Применяет активную палитру без смены значений поля.</summary>
        private void ThemeChanged(object sender, EventArgs e)
        {
            Invalidate();
            if (dropDownGlyph != null) dropDownGlyph.Invalidate();
        }
        /// <summary>Закрывает декоратор при уничтожении поля.</summary>
        private void FieldDisposed(object sender, EventArgs e) { Dispose(); }

        /// <summary>Снимает подписки при освобождении декоратора.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (field is TextBox text)
                {
                    text.BorderStyleChanged -= FieldChanged;
                    text.HandleCreated -= FieldChanged;
                    text.BackColorChanged -= FieldChanged;
                }
                field.LocationChanged -= FieldChanged;
                field.SizeChanged -= FieldChanged;
                field.VisibleChanged -= FieldChanged;
                field.EnabledChanged -= FieldChanged;
                field.ParentChanged -= FieldParentChanged;
                field.Enter -= FieldFocusChanged;
                field.Leave -= FieldFocusChanged;
                field.Disposed -= FieldDisposed;
                ThemeManager.Changed -= ThemeChanged;
                if (Parent != null) Parent.Layout -= ParentLayout;
                if (dropDownGlyph != null) dropDownGlyph.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Матовая стрелка, расположенная над системной кнопкой ComboBox.</summary>
        private sealed class ComboDropDownGlyph : Control
        {
            /// <summary>Ширина зоны системной кнопки, перекрываемой матовой поверхностью.</summary>
            private const int ButtonWidth = 20;

            /// <summary>Исходное поле, хранящее текст и выбор при тематическом раскрытии.</summary>
            private readonly ComboBox combo;
            /// <summary>Наведение влияет только на вид кнопки, не на поведение раскрытия.</summary>
            private bool hovered;

            /// <summary>Создаёт только визуальный элемент; сам список остаётся штатным.</summary>
            internal ComboDropDownGlyph(ComboBox target)
            {
                combo = target;
                TabStop = false;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            /// <summary>Подключает стрелку к текущему контейнеру списка.</summary>
            internal void AttachTo(Control parent)
            {
                if (parent != null && !ReferenceEquals(Parent, parent)) parent.Controls.Add(this);
            }

            /// <summary>Повторяет геометрию кнопки раскрытия исходного ComboBox.</summary>
            internal void SyncWith(Control field)
            {
                if (Parent == null) return;
                int width = Math.Min(ButtonWidth, field.Width);
                Rectangle bounds = new Rectangle(field.Right - width, field.Top + 1, width,
                    Math.Max(1, field.Height - 2));
                if (Bounds != bounds) Bounds = bounds;
                Visible = field.Visible;
                Enabled = field.Enabled;
                if (Visible && Parent.Controls.GetChildIndex(this) != 0) BringToFront();
            }

            /// <summary>Рисует матовую стрелку без отдельного прямоугольного блока.</summary>
            protected override void OnPaint(PaintEventArgs e)
            {
                ThemePalette palette = ThemeManager.PaletteFor(this);
                if (combo.Parent is StyledLayoutComboFrame)
                {
                    DrawUnifiedSurface(e.Graphics, palette);
                    return;
                }
                e.Graphics.Clear(Enabled ? palette.Surface : palette.ButtonDisabled);
                if (hovered && Enabled)
                {
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(60, palette.ButtonHover)))
                        e.Graphics.FillRectangle(brush, ClientRectangle);
                }
                using (Pen separator = new Pen(Enabled ? Color.FromArgb(95, palette.Grid) : ThemeVisuals.InputBorderColor(false, false, palette)))
                    e.Graphics.DrawLine(separator, 0, 4, 0, Height - 5);
                Rectangle glyph = new Rectangle(1, 2, Math.Max(0, Width - 2),
                    Math.Max(0, Height - 4));
                ThemeVisuals.DrawDropDownArrow(e.Graphics, glyph, Enabled, palette);
                DrawOuterBorder(e.Graphics);
            }

            /// <summary>Закрашивает стрелку только внутри общего скруглённого контура.</summary>
            /// <param name="graphics">Контекст области стрелки.</param>
            /// <param name="palette">Текущая палитра.</param>
            private void DrawUnifiedSurface(Graphics graphics, ThemePalette palette)
            {
                graphics.Clear(combo.Parent.BackColor);
                Rectangle outline = new Rectangle(combo.Left - Left, combo.Top - Top,
                    combo.Width - 1, combo.Height - 1);
                if (outline.Width < 3 || outline.Height < 3) return;
                GraphicsState state = graphics.Save();
                try
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath path = ThemeVisuals.InputPath(outline))
                    using (var fill = new SolidBrush(combo.BackColor))
                    {
                        graphics.FillPath(fill, path);
                        graphics.SetClip(path, CombineMode.Intersect);
                        if (hovered && Enabled)
                            using (var hover = new SolidBrush(Color.FromArgb(60, palette.ButtonHover)))
                                graphics.FillRectangle(hover, ClientRectangle);
                        using (var separator = new Pen(Color.FromArgb(85, palette.Grid)))
                            graphics.DrawLine(separator, 0, 4, 0, Height - 5);
                        ThemeVisuals.DrawDropDownArrow(graphics, ClientRectangle, Enabled, ThemeManager.PaletteFor(this));
                    }
                }
                finally { graphics.Restore(state); }
                DrawOuterBorder(graphics);
            }

            /// <summary>
            /// Восстанавливает участок общей рамки поверх заливки системной кнопки.
            /// Контур строится в координатах исходного ComboBox, без смещения самого поля.
            /// </summary>
            /// <param name="graphics">Графический контекст области кнопки.</param>
            private void DrawOuterBorder(Graphics graphics)
            {
                Rectangle outline = new Rectangle(combo.Left - Left, combo.Top - Top,
                    combo.Width - 1, combo.Height - 1);
                if (outline.Width < 3 || outline.Height < 3) return;
                SmoothingMode previous = graphics.SmoothingMode;
                try
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath path = ThemeVisuals.InputPath(outline))
                    using (Pen border = new Pen(ThemeVisuals.InputBorderColor(Enabled, combo.ContainsFocus, ThemeManager.PaletteFor(this))))
                        graphics.DrawPath(border, path);
                }
                finally { graphics.SmoothingMode = previous; }
            }

            /// <summary>Подсвечивает только область стрелки, не меняя данные ComboBox.</summary>
            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                hovered = true;
                Invalidate();
            }

            /// <summary>Восстанавливает матовую поверхность при уходе указателя.</summary>
            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                hovered = false;
                Invalidate();
            }

            /// <summary>Открывает общий тематический список, сохраняя ввод и события ComboBox.</summary>
            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                if (combo.IsDisposed || !combo.Enabled) return;
                ThemeControlStyler.ToggleComboPopup(combo);
            }
        }
    }
}
