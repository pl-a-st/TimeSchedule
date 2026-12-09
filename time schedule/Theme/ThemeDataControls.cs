using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Оформляет штатные строки, заголовки и флажки, сохраняя модели данных и стандартные события.</summary>
    internal static class ThemeDataControls
    {
        /// <summary>Однократно подключённые обработчики владельческой отрисовки.</summary>
        private static readonly ConditionalWeakTable<Control, object> attached = new ConditionalWeakTable<Control, object>();
        /// <summary>Подключает оформление поддерживаемых видов после построения дерева формы.</summary>
        /// <param name="control">Исходный контрол.</param>
        /// <param name="palette">Действующая палитра.</param>
        internal static void Apply(Control control, ThemePalette palette)
        {
            if (control is DataGridView grid)
            {
                ApplyGrid(grid, palette);
                Attach(grid);
            }
            else if (control is TreeView tree && tree.DrawMode == TreeViewDrawMode.Normal)
            {
                if (attached.TryGetValue(tree, out _)) return;
                Attach(tree);
                tree.DrawMode = TreeViewDrawMode.OwnerDrawText;
            }
            else if (control is ListView view && !view.OwnerDraw && IsPlainDetails(view))
            {
                if (attached.TryGetValue(view, out _)) return;
                Attach(view);
                view.OwnerDraw = true;
            }
        }
        /// <summary>Подключает обработчики один раз, не заменяя контролы и не затрагивая чужой OwnerDraw.</summary>
        /// <param name="control">Поддерживаемый тип контрола.</param>
        private static void Attach(Control control)
        {
            if (attached.TryGetValue(control, out _)) return;
            attached.Add(control, new object());
            control.Disposed += Disposed;
            control.EnabledChanged += AppearanceChanged;
            control.GotFocus += AppearanceChanged;
            control.LostFocus += AppearanceChanged;
            if (control is DataGridView grid) grid.CellPainting += GridCellPainting;
            else if (control is TreeView tree) tree.DrawNode += TreeDrawNode;
            else if (control is ListView view)
            {
                view.DrawColumnHeader += ListDrawHeader;
                view.DrawItem += ListDrawItem;
                view.DrawSubItem += ListDrawSubItem;
            }
        }
        /// <summary>Снимает все подписки при уничтожении исходного контрола.</summary>
        private static void Disposed(object sender, EventArgs e)
        {
            Control control = (Control)sender;
            control.Disposed -= Disposed;
            control.EnabledChanged -= AppearanceChanged;
            control.GotFocus -= AppearanceChanged;
            control.LostFocus -= AppearanceChanged;
            if (control is DataGridView grid) grid.CellPainting -= GridCellPainting;
            else if (control is TreeView tree) tree.DrawNode -= TreeDrawNode;
            else if (control is ListView view)
            {
                view.DrawColumnHeader -= ListDrawHeader;
                view.DrawItem -= ListDrawItem;
                view.DrawSubItem -= ListDrawSubItem;
            }
            attached.Remove(control);
        }
        /// <summary>Обновляет только визуальное состояние при получении фокуса и доступности.</summary>
        private static void AppearanceChanged(object sender, EventArgs e)
        {
            Control control = (Control)sender;
            if (control.IsDisposed || !ThemeBasicControls.IsPilot(control)) return;
            if (control is DataGridView grid) ApplyGrid(grid, ThemeManager.PaletteFor(grid));
            control.Invalidate();
        }
        /// <summary>Оформляет наследуемые стили таблицы без изменения состава столбцов, сортировки и данных.</summary>
        /// <param name="grid">Исходная таблица.</param>
        /// <param name="palette">Текущая палитра.</param>
        private static void ApplyGrid(DataGridView grid, ThemePalette palette)
        {
            grid.BackgroundColor = grid.Enabled ? palette.Surface : palette.ButtonDisabled;
            grid.BackColor = grid.BackgroundColor;
            grid.ForeColor = grid.Enabled ? palette.Text : palette.MutedText;
            grid.GridColor = palette.Grid;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            SetGridStyle(grid.DefaultCellStyle, palette.Surface, grid.Enabled, palette);
            SetGridStyle(grid.RowsDefaultCellStyle, palette.Surface, grid.Enabled, palette);
            SetGridStyle(grid.AlternatingRowsDefaultCellStyle, palette.Window, grid.Enabled, palette);
            SetGridStyle(grid.ColumnHeadersDefaultCellStyle, palette.Button, grid.Enabled, palette);
            SetGridStyle(grid.RowHeadersDefaultCellStyle, palette.Button, grid.Enabled, palette);
        }
        /// <summary>Меняет только визуальные цвета, сохраняя формат, отступы и выравнивание ячеек.</summary>
        /// <param name="style">Наследуемый стиль.</param>
        /// <param name="background">Фон обычного состояния.</param>
        /// <param name="enabled">Доступность таблицы.</param>
        /// <param name="palette">Палитра.</param>
        private static void SetGridStyle(DataGridViewCellStyle style, Color background, bool enabled, ThemePalette palette)
        {
            style.BackColor = enabled ? background : palette.ButtonDisabled;
            style.ForeColor = enabled ? palette.Text : palette.MutedText;
            style.SelectionBackColor = enabled ? palette.ButtonHover : palette.ButtonDisabled;
            style.SelectionForeColor = enabled ? palette.Text : palette.MutedText;
        }
        /// <summary>Заменяет только пиктограмму обычной ячейки флажка, сохраняя её проверку, редактирование и форматирование.</summary>
        private static void GridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            DataGridView grid = (DataGridView)sender;
            if (!ThemeBasicControls.IsPilot(grid) || e.Handled) return;
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                PaintGridHeader(grid, e);
                return;
            }
            bool focus = (e.PaintParts & DataGridViewPaintParts.Focus) != 0 && grid.Focused &&
                grid.CurrentCellAddress.X == e.ColumnIndex && grid.CurrentCellAddress.Y == e.RowIndex;
            CheckState state = CheckState.Unchecked;
            Rectangle glyph = Rectangle.Empty;
            if ((e.PaintParts & DataGridViewPaintParts.ContentForeground) != 0 &&
                grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is DataGridViewCheckBoxCell cell &&
                (e.FormattedValue is bool || e.FormattedValue is CheckState))
            {
                state = e.FormattedValue is CheckState checkedState ? checkedState :
                    (bool)e.FormattedValue ? CheckState.Checked : CheckState.Unchecked;
                glyph = cell.GetContentBounds(e.RowIndex);
                if (glyph.Width < 4 || glyph.Height < 4) glyph = Rectangle.Empty;
                else { glyph.Offset(e.CellBounds.Location); glyph.Width--; glyph.Height--; }
            }
            if (!focus && glyph.IsEmpty) return;
            DataGridViewPaintParts parts = e.PaintParts;
            if (focus) parts &= ~DataGridViewPaintParts.Focus;
            if (!glyph.IsEmpty) parts &= ~DataGridViewPaintParts.ContentForeground;
            e.Paint(e.ClipBounds, parts);
            if (!glyph.IsEmpty) DrawCheck(e.Graphics, glyph, state, grid.Enabled, ThemeManager.PaletteFor(grid));
            if (focus) ThemeBasicControls.DrawFocus(e.Graphics, Rectangle.Inflate(e.CellBounds, -2, -2), 0, ThemeManager.PaletteFor(grid).Focus);
            e.Handled = true;
        }
        /// <summary>Заменяет системный объёмный контур заголовка, сохраняя текст, сортировку и другие штатные пиктограммы.</summary>
        /// <param name="e">Параметры штатной отрисовки заголовка.</param>
        private static void PaintGridHeader(DataGridView grid, DataGridViewCellPaintingEventArgs e)
        {
            if ((e.PaintParts & DataGridViewPaintParts.Border) == 0 || e.CellBounds.Width < 2 || e.CellBounds.Height < 2) return;
            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.Border);
            Rectangle bounds = e.CellBounds;
            using (var pen = new Pen(ThemeManager.PaletteFor(grid).Grid))
            {
                if (e.RowIndex == -1) e.Graphics.DrawLine(pen, bounds.Left, bounds.Top, bounds.Right - 1, bounds.Top);
                e.Graphics.DrawLine(pen, bounds.Right - 1, bounds.Top, bounds.Right - 1, bounds.Bottom - 1);
                e.Graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
            }
            e.Handled = true;
        }

        /// <summary>Рисует текст узла, оставляя разворачивание, иконки и нативные линии дерева штатными.</summary>
        private static void TreeDrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            TreeView tree = (TreeView)sender;
            if (!ThemeBasicControls.IsPilot(tree) || e.Bounds.Width < 1 || e.Bounds.Height < 1 || tree.RightToLeft == RightToLeft.Yes)
            { e.DrawDefault = true; return; }
            ThemePalette palette = ThemeManager.PaletteFor(tree);
            bool selected = (e.State & TreeNodeStates.Selected) != 0 && (tree.Focused || !tree.HideSelection);
            Color background = !tree.Enabled ? palette.ButtonDisabled : selected ? palette.ButtonHover :
                e.Node.BackColor.IsEmpty ? palette.Surface : e.Node.BackColor;
            Color foreground = !tree.Enabled ? palette.MutedText : selected || e.Node.ForeColor.IsEmpty ? palette.Text : e.Node.ForeColor;
            Rectangle bounds = e.Bounds;

            if (tree.CheckBoxes)
                bounds.X = Math.Max(bounds.X, e.Node.Bounds.X);

            using (var brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, bounds);

            TextFormatFlags flags = TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine |
                TextFormatFlags.VerticalCenter;

            if (!tree.CheckBoxes)
                flags |= TextFormatFlags.NoPadding;

            TextRenderer.DrawText(e.Graphics, e.Node.Text,
                e.Node.NodeFont ?? tree.Font, bounds, foreground, flags);

            if (tree.Focused && (e.State & TreeNodeStates.Focused) != 0)
                ThemeBasicControls.DrawFocus(e.Graphics,
                    Rectangle.Inflate(bounds, -1, -1), 0, palette.Focus);
        }
        /// <summary>Ограничивает текущий адаптер обычным Details без иконок, групп и виртуальной разметки.</summary>
        /// <param name="view">Исходный список.</param>
        private static bool IsPlainDetails(ListView view)
        {
            return view.View == View.Details && !view.VirtualMode && !view.CheckBoxes && view.SmallImageList == null &&
                view.LargeImageList == null && view.StateImageList == null && view.Groups.Count == 0 &&
                view.RightToLeft != RightToLeft.Yes && view.Columns.Count > 0;
        }
        /// <summary>Проверяет принадлежность отрисовки Details текущему оформителю.</summary>
        /// <param name="view">Исходный список.</param>
        internal static bool OwnsDetails(ListView view) { return attached.TryGetValue(view, out _) && view.OwnerDraw && IsPlainDetails(view); }
        /// <summary>Оформляет заголовки, сохраняя их фактические границы и выравнивание.</summary>
        private static void ListDrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            ListView view = (ListView)sender;
            if (!ThemeBasicControls.IsPilot(view) || !IsPlainDetails(view)) { e.DrawDefault = true; return; }
            ThemePalette palette = ThemeManager.PaletteFor(view);
            using (var brush = new SolidBrush(view.Enabled ? palette.Button : palette.ButtonDisabled))
                e.Graphics.FillRectangle(brush, e.Bounds);
            using (var pen = new Pen(palette.Grid))
            {
                e.Graphics.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
            }
            DrawListText(e.Graphics, e.Header.Text, view.Font, e.Bounds, e.Header.TextAlign, view.Enabled ? palette.Text : palette.MutedText);
        }
        /// <summary>В режиме Details рисование выполняется по ячейкам; другие режимы оставлены WinForms.</summary>
        private static void ListDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            ListView view = (ListView)sender;
            e.DrawDefault = !ThemeBasicControls.IsPilot(view) || !IsPlainDetails(view);
        }
        /// <summary>Оформляет выделенную или обычную ячейку Details, сохраняя данные и выравнивание столбца.</summary>
        private static void ListDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            ListView view = (ListView)sender;
            if (!ThemeBasicControls.IsPilot(view) || !IsPlainDetails(view)) { e.DrawDefault = true; return; }
            ThemePalette palette = ThemeManager.PaletteFor(view);
            bool selected = e.Item.Selected && (view.Focused || !view.HideSelection) && (view.FullRowSelect || e.ColumnIndex == 0);
            Color background = !view.Enabled ? palette.ButtonDisabled : selected ? palette.ButtonHover :
                e.Item.UseItemStyleForSubItems ? e.Item.BackColor : e.SubItem.BackColor;
            Color foreground = !view.Enabled ? palette.MutedText : selected ? palette.Text :
                e.Item.UseItemStyleForSubItems ? e.Item.ForeColor : e.SubItem.ForeColor;
            if (background.IsEmpty || background == SystemColors.Window) background = palette.Surface;
            if (foreground.IsEmpty || foreground == SystemColors.WindowText) foreground = palette.Text;
            using (var brush = new SolidBrush(background)) e.Graphics.FillRectangle(brush, e.Bounds);
            DrawListText(e.Graphics, e.SubItem.Text, e.SubItem.Font ?? view.Font, e.Bounds, e.Header.TextAlign, foreground);
            if (view.GridLines)
                using (var pen = new Pen(palette.Grid)) e.Graphics.DrawRectangle(pen, e.Bounds.X, e.Bounds.Y,
                    Math.Max(0, e.Bounds.Width - 1), Math.Max(0, e.Bounds.Height - 1));
            if (view.Focused && e.Item.Focused && e.ColumnIndex == 0)
                ThemeBasicControls.DrawFocus(e.Graphics, Rectangle.Inflate(e.Bounds, -1, -1), 0, palette.Focus);
        }
        /// <summary>Рисует однострочную подпись столбца или ячейки с одинаковыми отступами.</summary>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="text">Отображаемая подпись.</param>
        /// <param name="font">Фактический шрифт.</param>
        /// <param name="bounds">Границы ячейки.</param>
        /// <param name="alignment">Выравнивание.</param>
        /// <param name="color">Цвет текста.</param>
        private static void DrawListText(Graphics graphics, string text, Font font, Rectangle bounds, HorizontalAlignment alignment, Color color)
        {
            Rectangle area = Rectangle.Inflate(bounds, -4, 0);
            if (area.Width <= 0 || area.Height <= 0) return;
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping;
            flags |= alignment == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter :
                alignment == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
            TextRenderer.DrawText(graphics, text, font, area, color, flags);
        }
        /// <summary>Использует общий символ флажка для CheckedListBox и таблицы.</summary>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="glyph">Границы отметки.</param>
        /// <param name="state">Проверяемое состояние.</param>
        /// <param name="enabled">Доступность контрола.</param>
        private static void DrawCheck(Graphics graphics, Rectangle glyph, CheckState state, bool enabled, ThemePalette palette)
        {
            ThemeBasicControls.DrawCheckGlyph(graphics, glyph, state,
                !enabled ? palette.ButtonDisabled : state == CheckState.Unchecked ? palette.Surface : palette.Accent,
                enabled ? palette.Text : palette.MutedText, enabled ? palette.MutedText : palette.Grid);
        }
        /// <summary>Отражённое сообщение WM_DRAWITEM штатного CheckedListBox; его DrawMode не поддерживает пользовательский OwnerDraw.</summary>
        private const int ReflectedDrawItem = 0x202B;
        /// <summary>Разметка DRAWITEMSTRUCT с учётом разрядности HWND, HDC и itemData.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeDrawItem
        {
            /// <summary>Тип, идентификатор контрола, индекс, операция и состояние строки.</summary>
            internal uint ControlType, ControlId, ItemId, ItemAction, ItemState;
            /// <summary>Дескриптор исходного окна и предоставленный Windows контекст рисования.</summary>
            internal IntPtr Hwnd, Dc;
            /// <summary>Границы строки.</summary>
            internal int Left, Top, Right, Bottom;
            /// <summary>Пользовательские данные элемента; не изменяются.</summary>
            internal UIntPtr ItemData;
        }
        /// <summary>Оформляет только обычный CheckedListBox в его штатном цикле рисования.</summary>
        /// <param name="list">Исходный список флажков.</param>
        /// <param name="message">Сообщение Windows.</param>
        /// <returns>Признак успешной отрисовки, иначе используется штатная.</returns>
        internal static bool TryDrawCheckedItem(CheckedListBox list, ref Message message)
        {
            if (message.Msg != ReflectedDrawItem || message.LParam == IntPtr.Zero || list.RightToLeft == RightToLeft.Yes ||
                list.MultiColumn || list.HorizontalScrollbar || list.UseCustomTabOffsets) return false;
            NativeDrawItem item = (NativeDrawItem)Marshal.PtrToStructure(message.LParam, typeof(NativeDrawItem));
            if (item.ControlType != 2 || item.Hwnd != list.Handle || item.Dc == IntPtr.Zero || item.ItemId >= list.Items.Count) return false;
            Rectangle bounds = Rectangle.FromLTRB(item.Left, item.Top, item.Right, item.Bottom);
            if (bounds.Width < 18 || bounds.Height < 12) return false;
            try
            {
                using (Graphics graphics = Graphics.FromHdc(item.Dc))
                    DrawCheckedItem(list, graphics, bounds, (int)item.ItemId, item.ItemState);
                message.Result = new IntPtr(1);
                return true;
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            {
                System.Diagnostics.Trace.WriteLine("TS-04 CheckedListBox fallback: " + ex);
                return false;
            }
        }
        /// <summary>Рисует фактическое состояние флажка и выделения без изменения индекса и ItemCheck.</summary>
        /// <param name="list">Исходный список.</param>
        /// <param name="graphics">Контекст строки.</param>
        /// <param name="bounds">Границы строки.</param>
        /// <param name="index">Индекс существующего элемента.</param>
        /// <param name="state">Флаги ODS Windows.</param>
        private static void DrawCheckedItem(CheckedListBox list, Graphics graphics, Rectangle bounds, int index, uint state)
        {
            ThemePalette palette = ThemeManager.PaletteFor(list);
            Color background = !list.Enabled ? palette.ButtonDisabled : (state & 1) != 0 ? palette.ButtonHover : palette.Surface;
            using (var brush = new SolidBrush(background)) graphics.FillRectangle(brush, bounds);
            int size = Math.Min(bounds.Height - 3, Math.Max(8, (int)Math.Round(11 * graphics.DpiX / 96f)));
            Rectangle glyph = new Rectangle(bounds.Left + 2, bounds.Top + (bounds.Height - size) / 2, size, size);
            DrawCheck(graphics, glyph, list.GetItemCheckState(index), list.Enabled, palette);
            Rectangle text = Rectangle.FromLTRB(glyph.Right + 5, bounds.Top, bounds.Right - 2, bounds.Bottom);
            if (list.Tag is TaskFilterKind kind && kind == TaskFilterKind.Color)
                DrawFilterColor(graphics, list.GetItemText(list.Items[index]), ref text);
            if (text.Width > 0)
                TextRenderer.DrawText(graphics, list.GetItemText(list.Items[index]), list.Font, text,
                    list.Enabled ? palette.Text : palette.MutedText, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                    (list.UseTabStops ? TextFormatFlags.ExpandTabs : (TextFormatFlags)0));
            if (list.Focused && (state & 0x10) != 0)
                ThemeBasicControls.DrawFocus(graphics, Rectangle.Inflate(bounds, -1, -1), 0, palette.Focus);
        }
        /// <summary>Рисует образец фактического RGB перед кодом в фильтре цветов, не меняя выбор.</summary>
        /// <param name="graphics">Контекст рисования строки.</param>
        /// <param name="value">Код цвета задачи.</param>
        /// <param name="text">Оставшаяся область подписи.</param>
        private static void DrawFilterColor(Graphics graphics, string value, ref Rectangle text)
        {
            int rgb;
            if (value.Length != 7 || value[0] != '#' || text.Width < 30 ||
                !int.TryParse(value.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out rgb)) return;
            var sample = new Rectangle(text.X, text.Y + 2, 24, Math.Max(1, text.Height - 4));
            using (var brush = new SolidBrush(Color.FromArgb(unchecked((int)0xff000000) | rgb))) graphics.FillRectangle(brush, sample);
            graphics.DrawRectangle(SystemPens.ControlDark, sample);
            text.X += 29; text.Width -= 29;
        }
    }
}
