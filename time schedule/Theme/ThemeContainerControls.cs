using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Подключает оформление штатных контейнеров и меню без изменения дерева и компоновки.</summary>
    internal static class ThemeContainerControls
    {
        /// <summary>Контейнеры с однократной подпиской на рисование.</summary>
        private static readonly ConditionalWeakTable<Control, object> painted = new ConditionalWeakTable<Control, object>();
        /// <summary>Меню с однократной подпиской на изменение состава и открытие.</summary>
        private static readonly ConditionalWeakTable<ToolStrip, MenuState> menus = new ConditionalWeakTable<ToolStrip, MenuState>();

        /// <summary>Состояние общего рендерера и защита от вложенного обновления меню.</summary>
        private sealed class MenuState
        {
            /// <summary>Палитра, для которой создан рендерер.</summary>
            internal ThemePalette Palette;
            /// <summary>Общий рендерер текущего меню.</summary>
            internal MainThemeMenuRenderer Renderer;
            /// <summary>Признак выполняющегося обновления.</summary>
            internal bool Applying;
        }

        /// <summary>Подключает визуальные свойства и адаптеры только при исполнении испытательной формы.</summary>
        /// <param name="control">Исходный контейнер или полоса прокрутки.</param>
        /// <param name="palette">Палитра текущей темы.</param>
        internal static void Apply(Control control, ThemePalette palette)
        {
            if (control is GroupBox group && !(group is StyledGroupBox) && group.FlatStyle != FlatStyle.System)
                AttachPaint(group, GroupPaint);
            if (control is SplitContainer || control is TabControl)
            {
                control.BackColor = palette.Window;
                control.ForeColor = palette.Text;
            }
            if (control is TabPage page) page.UseVisualStyleBackColor = false;
            if (control is SplitContainer split) AttachPaint(split, SplitPaint);
            if (control is TabControl tabs && tabs.DrawMode == TabDrawMode.Normal && tabs.Appearance == TabAppearance.Normal)
            {
                if (tabs.SizeMode != TabSizeMode.Fixed && tabs.Padding.X < 10)
                    tabs.Padding = new Point(10, tabs.Padding.Y);
                ThemeNativeChrome.Apply(tabs);
            }
            if (control is TableLayoutPanel table && table.CellBorderStyle == TableLayoutPanelCellBorderStyle.Single)
                AttachPaint(table, TablePaint);
            if (control is Panel || control is ScrollBar || control is ListBox || control is TreeView ||
                control is ListView || control is DataGridView) ThemeNativeChrome.Apply(control);
        }

        /// <summary>Устанавливает обработчик Paint один раз на время жизни контейнера.</summary>
        /// <param name="control">Оформляемый контейнер.</param>
        /// <param name="handler">Обработчик рисования контейнера.</param>
        private static void AttachPaint(Control control, PaintEventHandler handler)
        {
            if (painted.TryGetValue(control, out _)) return;
            painted.Add(control, new object());
            control.Paint += handler;
            control.Disposed += PaintedDisposed;
        }

        /// <summary>Освобождает обработчики вместе с исходным контролом.</summary>
        private static void PaintedDisposed(object sender, EventArgs e)
        {
            Control control = (Control)sender;
            if (control is GroupBox) control.Paint -= GroupPaint;
            else if (control is TableLayoutPanel) control.Paint -= TablePaint;
            else if (control is SplitContainer) control.Paint -= SplitPaint;
            control.Disposed -= PaintedDisposed;
            painted.Remove(control);
        }

        /// <summary>Использует тот же контур, что и у StyledGroupBox.</summary>
        private static void GroupPaint(object sender, PaintEventArgs e)
        {
            GroupBox group = (GroupBox)sender;
            if (ThemeBasicControls.IsPilot(group) && group.BackgroundImage == null &&
                group.RightToLeft != RightToLeft.Yes && !group.Text.Contains("&"))
                StyledGroupBox.DrawGroup(group, e.Graphics);
        }

        /// <summary>Выделяет штатную область разделителя, не изменяя её размер или положение.</summary>
        private static void SplitPaint(object sender, PaintEventArgs e)
        {
            SplitContainer split = (SplitContainer)sender;
            if (!ThemeBasicControls.IsPilot(split) || split.Panel1Collapsed || split.Panel2Collapsed) return;
            Rectangle bounds = split.SplitterRectangle;
            if (bounds.Width < 1 || bounds.Height < 1) return;
            using (var brush = new SolidBrush(ThemeManager.PaletteFor(split).Window)) e.Graphics.FillRectangle(brush, bounds);
            using (var pen = new Pen(ThemeManager.PaletteFor(split).Grid))
                if (split.Orientation == Orientation.Vertical)
                    e.Graphics.DrawLine(pen, bounds.Left + bounds.Width / 2, bounds.Top, bounds.Left + bounds.Width / 2, bounds.Bottom - 1);
                else
                    e.Graphics.DrawLine(pen, bounds.Left, bounds.Top + bounds.Height / 2, bounds.Right - 1, bounds.Top + bounds.Height / 2);
        }

        /// <summary>Перекрашивает одиночную сетку в тех же координатах, которые использует штатный TableLayoutPanel.</summary>
        private static void TablePaint(object sender, PaintEventArgs e)
        {
            TableLayoutPanel table = (TableLayoutPanel)sender;
            if (!ThemeBasicControls.IsPilot(table) || table.CellBorderStyle != TableLayoutPanelCellBorderStyle.Single) return;
            Rectangle area = table.DisplayRectangle;
            if (area.Width < 2 || area.Height < 2) return;
            int[] columns = table.GetColumnWidths(), rows = table.GetRowHeights();
            bool rtl = table.RightToLeft == RightToLeft.Yes;
            using (var pen = new Pen(ThemeManager.PaletteFor(table).Grid))
            {
                int x = rtl ? area.Right : area.Left;
                foreach (int width in columns)
                {
                    if (rtl) x -= width;
                    int y = area.Top;
                    foreach (int height in rows)
                    {
                        if (width > 0 && height > 0) e.Graphics.DrawRectangle(pen, x, y, width, height);
                        y += height;
                    }
                    if (!rtl) x += width;
                }
                if (!table.HorizontalScroll.Visible && !table.VerticalScroll.Visible)
                    e.Graphics.DrawRectangle(pen, area.X, area.Y, area.Width - 1, area.Height - 1);
            }
        }

        /// <summary>Рисует вкладку в штатном прямоугольнике, сохраняя выбор, перенос строк и клавиатуру TabControl.</summary>
        /// <param name="tabs">Исходный TabControl.</param>
        /// <param name="graphics">Контекст рисования окна.</param>
        /// <param name="index">Индекс существующей страницы.</param>
        /// <param name="bounds">Фактические границы вкладки в координатах окна.</param>
        internal static void DrawTab(TabControl tabs, Graphics graphics, int index, Rectangle bounds)
        {
            if (index < 0 || index >= tabs.TabPages.Count || bounds.Width < 4 || bounds.Height < 4) return;
            TabPage page = tabs.TabPages[index];
            ThemePalette palette = ThemeManager.PaletteFor(tabs);
            bool selected = index == tabs.SelectedIndex;
            Color background = selected ? palette.Surface : palette.Window;
            using (var brush = new SolidBrush(background)) graphics.FillRectangle(brush, bounds);
            using (var pen = new Pen(selected ? palette.Focus : palette.Grid))
                graphics.DrawRectangle(pen, Rectangle.Inflate(bounds, -1, -1));
            Rectangle text = Rectangle.Inflate(bounds, -3, -2);
            if (tabs.ImageList != null)
            {
                int imageIndex = page.ImageIndex;
                if (!string.IsNullOrEmpty(page.ImageKey)) imageIndex = tabs.ImageList.Images.IndexOfKey(page.ImageKey);
                if (imageIndex >= 0 && imageIndex < tabs.ImageList.Images.Count)
                {
                    Size size = tabs.ImageList.ImageSize;
                    tabs.ImageList.Draw(graphics, text.Left, text.Top + (text.Height - size.Height) / 2, imageIndex);
                    text.X += size.Width + 3;
                    text.Width -= size.Width + 3;
                }
            }
            if (text.Width > 0 && text.Height > 0)
                TextRenderer.DrawText(graphics, page.Text, tabs.Font, text,
                    tabs.Enabled && page.Enabled ? palette.Text : palette.MutedText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping |
                    (tabs.RightToLeft == RightToLeft.Yes ? TextFormatFlags.RightToLeft : (TextFormatFlags)0));
            if (selected && tabs.Focused && text.Width > 4 && text.Height > 4)
                ThemeBasicControls.DrawFocus(graphics, Rectangle.Inflate(bounds, -2, -2), 0, palette.Focus);
        }

        /// <summary>Оформляет меню после обхода дочерних контролов, включая отдельно принадлежащие контекстные меню.</summary>
        /// <param name="control">Контрол формы.</param>
        /// <param name="palette">Палитра текущей темы.</param>
        internal static void ApplyMenus(Control control, ThemePalette palette)
        {
            if (control is MenuStrip menu) ApplyMenu(menu, palette);
            if (control.ContextMenuStrip != null) ApplyMenu(control.ContextMenuStrip, palette);
        }

        /// <summary>Показывает динамически созданное меню с палитрой исходного контрола.</summary>
        /// <param name="menu">Меню со всеми актуальными пунктами.</param>
        /// <param name="source">Контрол, открывающий меню.</param>
        /// <param name="location">Позиция относительно контрола.</param>
        internal static void ShowContextMenu(ContextMenuStrip menu, Control source, Point location)
        {
            ApplyMenu(menu, ThemeManager.PaletteFor(source));
            menu.Show(source, location);
        }

        /// <summary>Применяет существующий рендерер главного меню без изменения отступов и структуры пунктов.</summary>
        /// <param name="strip">Строка или выпадающее меню.</param>
        /// <param name="palette">Цвета текущей темы.</param>
        private static void ApplyMenu(ToolStrip strip, ThemePalette palette)
        {
            if (strip.IsDisposed || strip.Disposing) return;
            if (!menus.TryGetValue(strip, out MenuState state))
            {
                state = new MenuState();
                menus.Add(strip, state);
                strip.ItemAdded += MenuItemAdded;
                strip.Disposed += MenuDisposed;
                if (strip is ToolStripDropDown popup) popup.Opening += MenuOpening;
            }
            if (state.Applying) return;
            state.Applying = true;
            try
            {
                if (!ReferenceEquals(state.Palette, palette))
                {
                    state.Palette = palette;
                    state.Renderer = new MainThemeMenuRenderer(palette, true);
                }
                if (!ReferenceEquals(strip.Renderer, state.Renderer)) strip.Renderer = state.Renderer;
                strip.BackColor = strip is ToolStripDropDown ? palette.Surface : palette.Window;
                strip.ForeColor = palette.Text;
                foreach (ToolStripItem item in strip.Items) ApplyMenuItem(item, strip.BackColor, palette);
                strip.Invalidate();
            }
            finally { state.Applying = false; }
        }

        /// <summary>Согласует цвет текста, хостов ввода и вложенных меню со штатным рендерером.</summary>
        /// <param name="item">Пункт меню.</param>
        /// <param name="background">Фон меню.</param>
        /// <param name="palette">Цвета текущей темы.</param>
        private static void ApplyMenuItem(ToolStripItem item, Color background, ThemePalette palette)
        {
            item.BackColor = background;
            item.ForeColor = item.Enabled ? palette.Text : palette.MutedText;
            if (item is ToolStripControlHost host && !host.Control.IsDisposed)
            {
                host.Control.BackColor = background;
                host.Control.ForeColor = palette.Text;
                if (item is StyledToolStripComboBox styled)
                {
                    styled.ComboBox.BackColor = palette.Surface;
                    styled.ComboBox.ForeColor = palette.Text;
                    styled.ComboBox.Invalidate();
                }
                else if (host.Control is TextBoxBase || host.Control is ComboBox)
                    host.Control.BackColor = palette.Surface;
            }
            if (item is ToolStripDropDownItem dropdown && dropdown.HasDropDownItems)
                ApplyMenu(dropdown.DropDown, palette);
        }

        /// <summary>Получает палитру окна, которому принадлежит меню, включая раскрытые подпункты.</summary>
        private static ThemePalette ResolveMenuPalette(ToolStrip strip)
        {
            if (strip is ContextMenuStrip context && context.SourceControl != null)
                return ThemeManager.PaletteFor(context.SourceControl);
            if (strip is ToolStripDropDown popup && popup.OwnerItem != null && popup.OwnerItem.Owner != null)
                return ResolveMenuPalette(popup.OwnerItem.Owner);
            if (menus.TryGetValue(strip, out MenuState state) && strip is ToolStripDropDown)
                return state.Palette;
            return ThemeManager.PaletteFor(strip);
        }

        /// <summary>Обновляет цвета только существующих тематических меню, не создавая меню или подписки.</summary>
        /// <param name="strip">Существующее меню окна.</param>
        /// <param name="palette">Цвета нового состояния окна.</param>
        internal static void RefreshMenuColors(ToolStrip strip, ThemePalette palette)
        {
            if (strip.IsDisposed || strip.Disposing || !(strip.Renderer is MainThemeMenuRenderer renderer)) return;
            renderer.SetPalette(palette);
            if (menus.TryGetValue(strip, out MenuState state)) state.Palette = palette;
            Color background = strip is ToolStripDropDown ? palette.Surface : palette.Window;
            strip.BackColor = background;
            strip.ForeColor = palette.Text;
            foreach (ToolStripItem item in strip.Items)
            {
                item.BackColor = background;
                item.ForeColor = item.Enabled ? palette.Text : palette.MutedText;
                if (item is ToolStripControlHost host && !host.Control.IsDisposed)
                {
                    host.Control.BackColor = host.Control is TextBoxBase || host.Control is ComboBox ||
                        item is StyledToolStripComboBox ? palette.Surface : background;
                    host.Control.ForeColor = palette.Text;
                    if (item is StyledToolStripComboBox styled && !styled.ComboBox.IsDisposed)
                    {
                        styled.ComboBox.BackColor = palette.Surface;
                        styled.ComboBox.ForeColor = palette.Text;
                        host.Control.Invalidate(true);
                    }
                }
                if (item is ToolStripDropDownItem dropdown && dropdown.HasDropDownItems)
                    RefreshMenuColors(dropdown.DropDown, palette);
            }
            strip.Invalidate();
        }

        /// <summary>Подключает позднее добавленные пункты.</summary>
        private static void MenuItemAdded(object sender, ToolStripItemEventArgs e) { ApplyMenu((ToolStrip)sender, ResolveMenuPalette((ToolStrip)sender)); }
        /// <summary>Обновляет выпадающее меню перед показом, в том числе после смены темы.</summary>
        private static void MenuOpening(object sender, CancelEventArgs e) { ApplyMenu((ToolStrip)sender, ResolveMenuPalette((ToolStrip)sender)); }
        /// <summary>Освобождает подписки на меню при его уничтожении.</summary>
        private static void MenuDisposed(object sender, EventArgs e)
        {
            ToolStrip strip = (ToolStrip)sender;
            strip.ItemAdded -= MenuItemAdded;
            strip.Disposed -= MenuDisposed;
            if (strip is ToolStripDropDown popup) popup.Opening -= MenuOpening;
            menus.Remove(strip);
        }
    }
}
