using System;
using System.Drawing;
using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Оформляет границы контейнеров и нативные полосы без добавления элементов в их компоновку.</summary>
    internal sealed class ThemeNativeChrome : NativeWindow
    {
        /// <summary>Один наблюдатель на исходный контрол.</summary>
        private static readonly ConditionalWeakTable<Control, ThemeNativeChrome> attached =
            new ConditionalWeakTable<Control, ThemeNativeChrome>();
        /// <summary>Исходный контрол, который сохраняет управление HWND и всеми событиями.</summary>
        private readonly Control source;
        /// <summary>Защита от вложенных сообщений во время чтения геометрии и отрисовки.</summary>
        private bool painting;
        /// <summary>Отключает только необязательный декоратор после диагностированного сбоя GDI.</summary>
        private bool failed;
        /// <summary>Готовый кадр кромки списка или дерева, не содержащий его клиентское содержимое.</summary>
        private Bitmap dataFrame;
        /// <summary>Размер, ширина кромки и цвета последнего выведенного кадра.</summary>
        private Tuple<Size, int, Color, Color, Color> dataFrameState;
        /// <summary>Изолированные нативные поверхности полос и их общего угла.</summary>
        private readonly ThemeScrollSurface horizontalSurface = new ThemeScrollSurface(), verticalSurface = new ThemeScrollSurface(), cornerSurface = new ThemeScrollSurface();
        /// <summary>Обновляет кадры в нативном модальном цикле перетаскивания.</summary>
        private readonly Timer trackingTimer = new Timer { Interval = 30 };
        /// <summary>Предотвращает повторный запуск таймера во вложенных сообщениях.</summary>
        private bool tracking;
        /// <summary>Оформляет пустое место штатного заголовка Details независимо от его дочерних HWND.</summary>
        private HeaderTail headerTail;
        /// <summary>Идентификаторы геометрии стандартных полос в GetScrollBarInfo.</summary>
        private const int ObjIdClient = -4, ObjIdVScroll = -5, ObjIdHScroll = -6;
        /// <summary>Флаги отсутствия, отключения и нажатия элемента полосы прокрутки.</summary>
        private const uint Unavailable = 1, Pressed = 8, Invisible = 0x8000, Offscreen = 0x10000;
        /// <summary>Контекст окна с исключением дочерних и соседних окон.</summary>
        private const uint WindowDcFlags = 0x00000001 | 0x00000002 | 0x00000008 | 0x00000010;
        /// <summary>Команды обхода непосредственных дочерних HWND.</summary>
        private const uint GwChild = 5, GwHwndNext = 2;
        /// <summary>Сообщения, после которых штатная поверхность может потребовать обновления.</summary>
        private enum ChromeMessage
        {
            Move = 0x0003, Size = 0x0005, ShowWindow = 0x0018, WindowPosChanged = 0x0047, SetFocus = 0x0007, KillFocus = 0x0008, Paint = 0x000F,
            NcPaint = 0x0085, NcActivate = 0x0086, HScroll = 0x0114, VScroll = 0x0115,
            MouseMove = 0x0200, LeftDown = 0x0201, LeftUp = 0x0202, MouseWheel = 0x020A,
            MouseHWheel = 0x020E, CaptureChanged = 0x0215, NcMouseMove = 0x00A0,
            NcLeftDown = 0x00A1, NcLeftUp = 0x00A2, NcMouseLeave = 0x02A2, MouseLeave = 0x02A3,
            ReflectedHScroll = 0x2114, ReflectedVScroll = 0x2115, KeyDown = 0x0100, KeyUp = 0x0101, SetPosition = 0x00E0, SetRange = 0x00E2, SetRangeRedraw = 0x00E6, SetScrollInfo = 0x00E9
        }

        /// <summary>Подключает наблюдение только к реально используемой рамке или полосе.</summary>
        /// <param name="control">Стандартный контейнер, вкладки, полоса или штатный ComboBox-редактор таблицы.</param>
        internal static void Apply(Control control)
        {
            if (!(control is ScrollBar) && !(control is TabControl) && !(control is ListBox) &&
                !(control is TreeView) && !(control is ListView) && !(control is DataGridView) &&
                !(control is DataGridViewComboBoxEditingControl) &&
                (!(control is Panel panel) || panel.BorderStyle == BorderStyle.None && !panel.AutoScroll)) return;
            if (!attached.TryGetValue(control, out ThemeNativeChrome chrome))
            {
                chrome = new ThemeNativeChrome(control);
                attached.Add(control, chrome);
            }
            chrome.Repaint(true);
        }

        /// <summary>Наблюдает создание, пересоздание и уничтожение HWND без принудительного создания дескриптора.</summary>
        /// <param name="control">Исходный контрол.</param>
        private ThemeNativeChrome(Control control)
        {
            source = control;
            source.HandleCreated += HandleCreated;
            source.HandleDestroyed += HandleDestroyed;
            source.Disposed += SourceDisposed;
            source.EnabledChanged += SourceChanged;
            source.VisibleChanged += SourceChanged;
            source.ParentChanged += SourceChanged;
            source.LocationChanged += SourceChanged;
            trackingTimer.Tick += TrackingTick;
            if (source is ScrollBar scroll) scroll.ValueChanged += SourceChanged;
            if (source is ScrollableControl container) container.Scroll += SourceScrolled;
            if (source is DataGridViewComboBoxEditingControl combo)
            {
                combo.DropDown += SourceChanged;
                combo.DropDownClosed += SourceChanged;
            }
            if (source.IsHandleCreated) AssignHandle(source.Handle);
        }

        /// <summary>Привязывается к новому дескриптору исходного элемента.</summary>
        private void HandleCreated(object sender, EventArgs e)
        {
            if (Handle != IntPtr.Zero) ReleaseHandle();
            AssignHandle(source.Handle);
        }

        /// <summary>Отвязывается до повторного создания или уничтожения HWND.</summary>
        private void HandleDestroyed(object sender, EventArgs e)
        {
            trackingTimer.Stop();
            headerTail?.Detach();
            ClearDataFrame();
            horizontalSurface.Clear();
            verticalSurface.Clear();
            cornerSurface.Clear();
            if (Handle != IntPtr.Zero) ReleaseHandle();
        }

        /// <summary>Снимает подписки одновременно с уничтожением исходного контрола.</summary>
        private void SourceDisposed(object sender, EventArgs e)
        {
            HandleDestroyed(sender, e);
            source.HandleCreated -= HandleCreated;
            source.HandleDestroyed -= HandleDestroyed;
            source.Disposed -= SourceDisposed;
            source.EnabledChanged -= SourceChanged;
            source.VisibleChanged -= SourceChanged;
            source.ParentChanged -= SourceChanged;
            source.LocationChanged -= SourceChanged;
            trackingTimer.Tick -= TrackingTick;
            trackingTimer.Dispose();
            horizontalSurface.Dispose();
            verticalSurface.Dispose();
            cornerSurface.Dispose();
            if (source is ScrollBar scroll) scroll.ValueChanged -= SourceChanged;
            if (source is ScrollableControl container) container.Scroll -= SourceScrolled;
            if (source is DataGridViewComboBoxEditingControl combo)
            {
                combo.DropDown -= SourceChanged;
                combo.DropDownClosed -= SourceChanged;
            }
            attached.Remove(source);
        }

        /// <summary>Обновляет слой при изменении значения или доступности.</summary>
        private void SourceChanged(object sender, EventArgs e) { Repaint(); }
        /// <summary>Считывает положение бегунка и во время системного цикла захвата мыши.</summary>
        private void TrackingTick(object sender, EventArgs e) { Repaint(); }
        /// <summary>Обновляет полосы после штатного события прокрутки контейнера.</summary>
        private void SourceScrolled(object sender, ScrollEventArgs e) { Repaint(); }

        /// <summary>Сначала передаёт все сообщения штатному механизму, затем оформляет затронутую поверхность.</summary>
        /// <param name="m">Исходное сообщение Windows.</param>
        protected override void WndProc(ref Message m)
        {
            if (!failed && !painting && source is CheckedListBox checkedList && ThemeBasicControls.IsPilot(source) &&
                ThemeDataControls.TryDrawCheckedItem(checkedList, ref m)) return;
            bool beginTracking = !failed && !tracking && !painting && !source.IsDisposed && !source.Disposing &&
                !(source is DataGridViewComboBoxEditingControl) &&
                (source is ScrollBar && m.Msg == (int)ChromeMessage.LeftDown || m.Msg == (int)ChromeMessage.NcLeftDown) &&
                ThemeBasicControls.IsPilot(source);
            if (beginTracking)
            {
                tracking = true;
                trackingTimer.Start();
            }
            try { base.WndProc(ref m); }
            finally
            {
                if (beginTracking)
                {
                    tracking = false;
                    if (!source.IsDisposed && !source.Disposing) trackingTimer.Stop();
                }
            }
            if (painting || failed) return;
            switch ((ChromeMessage)m.Msg)
            {
                case ChromeMessage.MouseMove:
                case ChromeMessage.NcMouseMove:
                    if (source is ScrollBar || source is ListBox || source is TreeView || source is ListView ||
                        source is Panel panel && panel.AutoScroll ||
                        source is DataGridViewComboBoxEditingControl combo && combo.FlatStyle == FlatStyle.Popup) Repaint();
                    break;
                case ChromeMessage.Move:
                case ChromeMessage.ShowWindow:
                case ChromeMessage.WindowPosChanged:
                case ChromeMessage.ReflectedHScroll:
                case ChromeMessage.ReflectedVScroll:
                case ChromeMessage.KeyDown:
                case ChromeMessage.KeyUp:
                case ChromeMessage.Size:
                case ChromeMessage.HScroll:
                case ChromeMessage.VScroll:
                case ChromeMessage.LeftDown:
                case ChromeMessage.LeftUp:
                case ChromeMessage.MouseWheel:
                case ChromeMessage.MouseHWheel:
                case ChromeMessage.CaptureChanged:
                case ChromeMessage.NcLeftDown:
                case ChromeMessage.NcLeftUp:
                case ChromeMessage.NcMouseLeave:
                case ChromeMessage.MouseLeave:
                case ChromeMessage.SetPosition:
                case ChromeMessage.SetRange:
                case ChromeMessage.SetRangeRedraw:
                case ChromeMessage.SetScrollInfo:
                    Repaint();
                    break;
                case ChromeMessage.SetFocus:
                case ChromeMessage.KillFocus:
                case ChromeMessage.Paint:
                case ChromeMessage.NcPaint:
                case ChromeMessage.NcActivate:
                    Repaint(true);
                    break;
            }
        }

        /// <summary>Обновляет полосы и восстанавливает рамку только при изменении её состояния или штатной перерисовке окна.</summary>
        /// <param name="restoreDataFrame">Штатное рисование могло затронуть кромку либо явно запрошено применение темы.</param>
        private void Repaint(bool restoreDataFrame = false)
        {
            if (painting || failed || Handle == IntPtr.Zero || source.IsDisposed || source.Disposing) return;
            if (!source.Visible || !ThemeBasicControls.IsPilot(source) || source.Parent == null)
            {
                ClearDataFrame();
                horizontalSurface.Clear();
                verticalSurface.Clear();
                cornerSurface.Clear();
                return;
            }
            painting = true;
            IntPtr hwnd = Handle, dc = IntPtr.Zero;
            try
            {
                if (!GetWindowRect(hwnd, out NativeRect window) || window.Right <= window.Left || window.Bottom <= window.Top)
                {
                    ClearDataFrame();
                    horizontalSurface.Clear();
                    verticalSurface.Clear();
                    cornerSurface.Clear();
                    return;
                }
                if (source is ScrollBar scroll)
                {
                    SyncScroll(window, ObjIdClient, scroll is HScrollBar);
                    return;
                }
                var size = new Size(window.Right - window.Left, window.Bottom - window.Top);
                if (source is ListBox || source is TreeView || source is ListView)
                {
                    DrawDataChrome(window, size, restoreDataFrame);
                    return;
                }
                dc = GetDCEx(hwnd, IntPtr.Zero, WindowDcFlags);
                if (dc == IntPtr.Zero) return;
                using (Graphics graphics = Graphics.FromHdc(dc))
                {
                    if (source is TabControl tabs) DrawTabChrome(graphics, window, size, tabs);
                    else if (source is Panel panel) DrawPanelChrome(graphics, window, size, panel);
                    else if (source is DataGridViewComboBoxEditingControl combo) DrawGridComboChrome(graphics, window, combo);
                    else if (source is DataGridView grid)
                    {
                        if (grid.BorderStyle != BorderStyle.None && size.Width > 3 && size.Height > 3)
                            DrawGridFrame(graphics, size, grid);
                        DrawGridScrollCorner(graphics, window, grid);
                    }
                }
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception)
            {
                failed = true;
                trackingTimer.Stop();
                headerTail?.Detach();
                ClearDataFrame();
                horizontalSurface.Clear();
                verticalSurface.Clear();
                cornerSurface.Clear();
                System.Diagnostics.Trace.WriteLine("TS-04 chrome fallback: " + source.Name + " " + ex);
                if (!source.IsDisposed && !source.Disposing) source.Invalidate();
            }
            finally
            {
                if (dc != IntPtr.Zero) ReleaseDC(hwnd, dc);
                painting = false;
            }
        }

        /// <summary>Перерисовывает кнопку Flat/Popup после штатного WM_PAINT без замены HWND, панели или раскрытия.</summary>
        /// <param name="graphics">Контекст окна редактора, исключающий дочерние HWND.</param>
        /// <param name="window">Экранные границы HWND для перевода клиентских координат.</param>
        /// <param name="combo">Штатный временный редактор DataGridView.</param>
        /// <remarks>FlatComboAdapter WinForms резервирует системную ширину стрелки внутри однопиксельной рамки.</remarks>
        private static void DrawGridComboChrome(Graphics graphics, NativeRect window, DataGridViewComboBoxEditingControl combo)
        {
            if (combo.DropDownStyle == ComboBoxStyle.Simple ||
                (combo.FlatStyle != FlatStyle.Flat && combo.FlatStyle != FlatStyle.Popup)) return;
            Rectangle client = combo.ClientRectangle;
            int width = SystemInformation.HorizontalScrollBarArrowWidth;
            if (width <= 0 || client.Width <= width + 2 || client.Height <= 2) return;
            bool rtl = combo.RightToLeft == RightToLeft.Yes;
            Rectangle button = new Rectangle(rtl ? client.Left + 1 : client.Right - width - 1,
                client.Top + 1, width, client.Height - 2);
            Point origin = combo.PointToScreen(Point.Empty);
            button.Offset(origin.X - window.Left, origin.Y - window.Top);
            ThemePalette palette = ThemeManager.PaletteFor(combo);
            ThemeVisuals.DrawGridDropDownButton(graphics, button, combo.Enabled,
                combo.DroppedDown ? palette.ButtonHover : palette.Button, palette, rtl);
        }

        /// <summary>Заменяет исключительно существующую неклиентскую рамку и системные полосы панели.</summary>
        /// <param name="graphics">Контекст окна с исключением дочерних HWND.</param>
        /// <param name="window">Экранные границы HWND.</param>
        /// <param name="size">Внешний размер окна.</param>
        /// <param name="panel">Исходная панель с неизменённым AutoScroll.</param>
        private void DrawPanelChrome(Graphics graphics, NativeRect window, Size size, Panel panel)
        {
            Rectangle outer = new Rectangle(Point.Empty, size);
            ThemePalette palette = ThemeManager.PaletteFor(source);
            if (panel.BorderStyle != BorderStyle.None && outer.Width > 2 && outer.Height > 2)
            {
                int border = panel.BorderStyle == BorderStyle.Fixed3D ? 2 : 1;
                using (var pen = new Pen(palette.Grid)) graphics.DrawRectangle(pen, 0, 0, size.Width - 1, size.Height - 1);
                if (border == 2 && size.Width > 4 && size.Height > 4)
                    using (var pen = new Pen(panel.BackColor)) graphics.DrawRectangle(pen, 1, 1, size.Width - 3, size.Height - 3);
            }
            if (!panel.AutoScroll && !panel.HorizontalScroll.Visible && !panel.VerticalScroll.Visible)
            {
                horizontalSurface.Clear();
                verticalSurface.Clear();
                cornerSurface.Clear();
                return;
            }
            SyncScrollCorner(window, outer);
        }

        /// <summary>Независимо обновляет кромку, заголовок и полосы списков и деревьев.</summary>
        /// <param name="window">Экранные границы HWND.</param>
        /// <param name="size">Внешний размер.</param>
        /// <param name="restoreFrame">Необходимо восстановить кромку после штатного рисования.</param>
        private void DrawDataChrome(NativeRect window, Size size, bool restoreFrame)
        {
            BorderStyle style = source is ListBox list ? list.BorderStyle :
                source is TreeView tree ? tree.BorderStyle : ((ListView)source).BorderStyle;
            if (style != BorderStyle.None && size.Width > 3 && size.Height > 3)
                PaintDataFrame(size, style == BorderStyle.Fixed3D ? 2 : 1, restoreFrame);
            else ClearDataFrame();
            if (source is ListView view)
            {
                if (headerTail == null) headerTail = new HeaderTail(view);
                headerTail.Refresh();
            }
            SyncScrollCorner(window, new Rectangle(Point.Empty, size));
        }

        /// <summary>Закрывает системный угол пересечения полос отдельным кадром того же слоя.</summary>
        /// <param name="window">Экранные границы исходного HWND.</param>
        /// <param name="outer">Локальная область окна.</param>
        private void SyncScrollCorner(NativeRect window, Rectangle outer)
        {
            Rectangle horizontal = SyncScroll(window, ObjIdHScroll, true);
            Rectangle vertical = SyncScroll(window, ObjIdVScroll, false);
            Rectangle corner = new Rectangle(vertical.X, horizontal.Y, vertical.Width, horizontal.Height);
            if (horizontal.IsEmpty || vertical.IsEmpty || !outer.Contains(corner))
            {
                cornerSurface.Clear();
                return;
            }
            Color color = ScrollBackground();
            var state = Tuple.Create(corner.Size, color);
            Bitmap image = null;
            try
            {
                if (!cornerSurface.HasFrame(Handle, state))
                {
                    image = new Bitmap(corner.Width, corner.Height);
                    using (Graphics graphics = Graphics.FromImage(image)) graphics.Clear(color);
                }
                corner.Offset(window.Left, window.Top);
                cornerSurface.ShowFrame(Handle, corner, image, state, horizontalSurface, verticalSurface);
                image = null;
            }
            finally { image?.Dispose(); }
        }

        /// <summary>Освобождает кадр при уничтожении HWND, исчезновении рамки или отключении оформителя.</summary>
        private void ClearDataFrame()
        {
            dataFrame?.Dispose();
            dataFrame = null;
            dataFrameState = null;
        }

        /// <summary>Формирует область кромки и скруглений без захвата остального содержимого списка.</summary>
        /// <param name="size">Внешний размер окна.</param>
        /// <param name="edge">Ширина штатной границы.</param>
        /// <returns>Область, которую освобождает вызывающий код.</returns>
        private static Region CreateDataFrameArea(Size size, int edge)
        {
            int corner = Math.Min(ThemeVisuals.InputCornerRadius + 1, Math.Min(size.Width, size.Height) / 2);
            var area = new Region(new Rectangle(0, 0, size.Width, edge));
            try
            {
                area.Union(new Rectangle(0, size.Height - edge, size.Width, edge));
                area.Union(new Rectangle(0, 0, edge, size.Height));
                area.Union(new Rectangle(size.Width - edge, 0, edge, size.Height));
                area.Union(new Rectangle(0, 0, corner, corner));
                area.Union(new Rectangle(size.Width - corner, 0, corner, corner));
                area.Union(new Rectangle(0, size.Height - corner, corner, corner));
                area.Union(new Rectangle(size.Width - corner, size.Height - corner, corner, corner));
                return area;
            }
            catch
            {
                area.Dispose();
                throw;
            }
        }

        /// <summary>Восстанавливает готовую кромку без видимой стадии стирания, пропуская неизменное состояние при прокрутке.</summary>
        /// <param name="size">Внешний размер окна.</param>
        /// <param name="edge">Ширина штатной границы.</param>
        /// <param name="restoreFrame">Штатная перерисовка могла затронуть текущий кадр.</param>
        private void PaintDataFrame(Size size, int edge, bool restoreFrame)
        {
            var state = Tuple.Create(size, edge, source.Parent?.BackColor ?? ThemeManager.PaletteFor(source).Window,
                source.BackColor, ThemeVisuals.InputBorderColor(source.Enabled, source.ContainsFocus, ThemeManager.PaletteFor(source)));
            bool changed = dataFrame == null || !state.Equals(dataFrameState);
            if (!changed && !restoreFrame) return;
            IntPtr hwnd = Handle, dc = GetDCEx(hwnd, IntPtr.Zero, WindowDcFlags);
            if (dc == IntPtr.Zero) { ClearDataFrame(); return; }
            try
            {
                using (Region area = CreateDataFrameArea(size, edge))
                {
                    if (changed) ReplaceDataFrame(state, area);
                    using (Graphics graphics = Graphics.FromHdc(dc))
                    {
                        graphics.SetClip(area, CombineMode.Intersect);
                        graphics.DrawImageUnscaled(dataFrame, 0, 0);
                    }
                }
            }
            finally { ReleaseDC(hwnd, dc); }
        }

        /// <summary>Создаёт завершённый кадр прежней скруглённой рамки в памяти и освобождает предыдущий.</summary>
        /// <param name="state">Размер, ширина кромки, фон контейнера, фон списка и цвет контура.</param>
        /// <param name="area">Область кромки.</param>
        private void ReplaceDataFrame(Tuple<Size, int, Color, Color, Color> state, Region area)
        {
            Size size = state.Item1;
            Bitmap image = new Bitmap(size.Width, size.Height);
            try
            {
                using (Graphics graphics = Graphics.FromImage(image))
                {
                    graphics.SetClip(area, CombineMode.Intersect);
                    using (var brush = new SolidBrush(state.Item3)) graphics.FillRectangle(brush, new Rectangle(Point.Empty, size));
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var path = ThemeVisuals.InputPath(new Rectangle(0, 0, size.Width - 1, size.Height - 1)))
                    using (var brush = new SolidBrush(state.Item4))
                    using (var pen = new Pen(state.Item5))
                    {
                        graphics.FillPath(brush, path);
                        graphics.DrawPath(pen, path);
                    }
                }
                ClearDataFrame();
                dataFrame = image;
                dataFrameState = state;
                image = null;
            }
            finally { image?.Dispose(); }
        }

        /// <summary>Сохраняет ранее принятый прямоугольный контур таблицы без изменения её оформления.</summary>
        /// <param name="graphics">Контекст полного окна.</param>
        /// <param name="size">Внешний размер.</param>
        /// <param name="grid">Исходная таблица.</param>
        private void DrawGridFrame(Graphics graphics, Size size, DataGridView grid)
        {
            Color border = ThemeVisuals.InputBorderColor(source.Enabled, source.ContainsFocus, ThemeManager.PaletteFor(source));
            Rectangle bounds = new Rectangle(0, 0, size.Width - 1, size.Height - 1);
            using (var pen = new Pen(border)) graphics.DrawRectangle(pen, bounds);
            if (grid.BorderStyle == BorderStyle.Fixed3D && size.Width > 4 && size.Height > 4)
                using (var pen = new Pen(source.BackColor)) graphics.DrawRectangle(pen, Rectangle.Inflate(bounds, -1, -1));
        }

        /// <summary>Закрашивает клиентский угол DataGridView, который штатно рисуется отдельно от двух дочерних полос.</summary>
        /// <param name="graphics">Контекст полного окна после штатной отрисовки, с исключением дочерних HWND.</param>
        /// <param name="window">Экранные границы HWND таблицы.</param>
        /// <param name="grid">Таблица с фактически видимыми дочерними полосами.</param>
        private void DrawGridScrollCorner(Graphics graphics, NativeRect window, DataGridView grid)
        {
            HScrollBar horizontal = null;
            VScrollBar vertical = null;
            foreach (Control child in grid.Controls)
            {
                if (!child.Visible) continue;
                if (child is HScrollBar h) horizontal = h;
                else if (child is VScrollBar v) vertical = v;
            }
            if (horizontal == null || vertical == null) return;
            var corner = new Rectangle(vertical.Left, horizontal.Top, vertical.Width, horizontal.Height);
            if (corner.IsEmpty || !grid.ClientRectangle.Contains(corner) ||
                corner.IntersectsWith(horizontal.Bounds) || corner.IntersectsWith(vertical.Bounds)) return;
            Point origin = grid.PointToScreen(Point.Empty);
            corner.Offset(origin.X - window.Left, origin.Y - window.Top);
            using (var brush = new SolidBrush(grid.BackColor)) graphics.FillRectangle(brush, corner);
        }

        /// <summary>Оформляет свободную полосу заголовков и рамку вкладок, не перекрывая страницы и системные стрелки.</summary>
        /// <param name="graphics">Контекст окна вкладок.</param>
        /// <param name="window">Экранные границы контрола.</param>
        /// <param name="size">Размер контрола.</param>
        /// <param name="tabs">Исходный TabControl со штатной разметкой вкладок.</param>
        private void DrawTabChrome(Graphics graphics, NativeRect window, Size size, TabControl tabs)
        {
            if (size.Width < 4 || size.Height < 4 || tabs.TabCount == 0 ||
                tabs.DrawMode != TabDrawMode.Normal || tabs.Appearance != TabAppearance.Normal ||
                tabs.Alignment == TabAlignment.Left || tabs.Alignment == TabAlignment.Right) return;
            Point origin = tabs.PointToScreen(Point.Empty);
            origin.Offset(-window.Left, -window.Top);
            Rectangle display = tabs.DisplayRectangle;
            display.Offset(origin);
            Rectangle frame = Rectangle.Inflate(display, 1, 1);
            Rectangle outer = new Rectangle(Point.Empty, size);
            if (!outer.Contains(frame)) return;
            GraphicsState saved = graphics.Save();
            try
            {
                graphics.ExcludeClip(display);
                for (IntPtr child = GetWindow(Handle, GwChild); child != IntPtr.Zero; child = GetWindow(child, GwHwndNext))
                    if (IsWindowVisible(child) && GetWindowRect(child, out NativeRect rect))
                        graphics.ExcludeClip(ToLocal(rect, window));
                using (var brush = new SolidBrush(ThemeManager.PaletteFor(source).Window)) graphics.FillRectangle(brush, outer);
                using (var pen = new Pen(ThemeManager.PaletteFor(source).Grid)) graphics.DrawRectangle(pen, frame);
                for (int i = 0; i < tabs.TabCount; i++)
                    if (i != tabs.SelectedIndex) DrawTabAt(graphics, tabs, i, origin);
                if (tabs.SelectedIndex >= 0) DrawTabAt(graphics, tabs, tabs.SelectedIndex, origin);
            }
            finally { graphics.Restore(saved); }
        }

        /// <summary>Преобразует штатный прямоугольник вкладки в координаты полного окна.</summary>
        /// <param name="graphics">Контекст рисования.</param>
        /// <param name="tabs">Исходный контейнер вкладок.</param>
        /// <param name="index">Индекс страницы.</param>
        /// <param name="origin">Начало клиентской области в координатах окна.</param>
        private static void DrawTabAt(Graphics graphics, TabControl tabs, int index, Point origin)
        {
            Rectangle header = tabs.GetTabRect(index);
            header.Offset(origin);
            ThemeContainerControls.DrawTab(tabs, graphics, index, header);
        }

        /// <summary>Обновляет отдельную поверхность штатной полосы, не меняя диапазон, область захвата и команды.</summary>
        /// <param name="window">Экранный прямоугольник владельца.</param>
        /// <param name="objectId">Идентификатор системной полосы или самостоятельного ScrollBar.</param>
        /// <param name="horizontal">Горизонтальное направление.</param>
        /// <returns>Действительная локальная область полосы либо пустой прямоугольник.</returns>
        private Rectangle SyncScroll(NativeRect window, int objectId, bool horizontal)
        {
            ThemeScrollSurface surface = horizontal ? horizontalSurface : verticalSurface;
            ThemeScrollSurface sibling = horizontal ? verticalSurface : horizontalSurface;
            var info = new ScrollBarInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollBarInfo)) };
            if (!GetScrollBarInfo(Handle, objectId, ref info) || (info.BarState & (Invisible | Offscreen)) != 0)
            {
                surface.Clear();
                return Rectangle.Empty;
            }
            Rectangle track = ToLocal(info.Bounds, window);
            Rectangle outer = new Rectangle(0, 0, window.Right - window.Left, window.Bottom - window.Top);
            if (track.Width < 2 || track.Height < 2 || !outer.Contains(track))
            {
                surface.Clear();
                return Rectangle.Empty;
            }
            var state = new ScrollFrameState { Info = info, Palette = ThemeManager.PaletteFor(source),
                Background = ScrollBackground(), Enabled = source.Enabled, Focused = source.Focused };
            Bitmap image = null;
            try
            {
                if (!surface.HasFrame(Handle, state))
                {
                    image = new Bitmap(track.Width, track.Height);
                    using (Graphics graphics = Graphics.FromImage(image))
                        DrawScroll(graphics, new Rectangle(Point.Empty, track.Size), info, horizontal);
                }
                surface.ShowFrame(Handle, Rectangle.FromLTRB(info.Bounds.Left, info.Bounds.Top, info.Bounds.Right, info.Bounds.Bottom), image, state, sibling, cornerSurface);
                image = null;
            }
            finally { image?.Dispose(); }
            return track;
        }

        /// <summary>Рисует снимок фактической геометрии полосы в отдельном кадре.</summary>
        /// <param name="graphics">Контекст кадра.</param>
        /// <param name="track">Локальная область дорожки.</param>
        /// <param name="info">Состояние и размеры элементов Windows.</param>
        /// <param name="horizontal">Горизонтальное направление.</param>
        private void DrawScroll(Graphics graphics, Rectangle track, ScrollBarInfo info, bool horizontal)
        {
            ThemePalette palette = ThemeManager.PaletteFor(source);
            Color background = ScrollBackground();
            using (var brush = new SolidBrush(background)) graphics.FillRectangle(brush, track);
            int extent = horizontal ? track.Width : track.Height;
            int start = Math.Max(0, Math.Min(extent, info.ThumbTop));
            int end = Math.Max(start, Math.Min(extent, info.ThumbBottom));
            int thickness = Math.Min(7, horizontal ? track.Height : track.Width);
            Rectangle thumb = horizontal ? new Rectangle(track.X + start, track.Y + (track.Height - thickness) / 2, end - start, thickness) :
                new Rectangle(track.X + (track.Width - thickness) / 2, track.Y + start, thickness, end - start);
            DrawThumb(graphics, thumb, palette, info.ThumbState | info.BarState);
            int line = Math.Min(extent / 2, Math.Max(0, info.LineButton));
            if (line > 0) DrawLineButtons(graphics, track, horizontal, line, info, palette);
            if (source is ScrollBar && source.Focused && track.Width > 3 && track.Height > 3)
                ThemeBasicControls.DrawFocus(graphics, Rectangle.Inflate(track, -1, -1), 0, palette.Focus);
        }

        /// <summary>Возвращает фон для той же области, которую занимает штатная полоса.</summary>
        private Color ScrollBackground()
        {
            return source is ScrollBar ? source.Parent?.BackColor ?? ThemeManager.PaletteFor(source).Window : source.BackColor;
        }
        /// <summary>Снимок всех входов отрисовки, позволяющий пропускать повторные кадры.</summary>
        private struct ScrollFrameState
        {
            /// <summary>Фактические размеры и состояния Windows.</summary>
            internal ScrollBarInfo Info;
            /// <summary>Палитра, действовавшая при отрисовке.</summary>
            internal ThemePalette Palette;
            /// <summary>Фон исходного контейнера.</summary>
            internal Color Background;
            /// <summary>Доступность и фокус.</summary>
            internal bool Enabled, Focused;
        }

        /// <summary>Использует скруглённый контур полей с фактической длиной нативного бегунка.</summary>
        /// <param name="graphics">Контекст полосы.</param>
        /// <param name="thumb">Границы бегунка Windows.</param>
        /// <param name="palette">Цвета темы.</param>
        /// <param name="state">Нативное состояние бегунка.</param>
        private void DrawThumb(Graphics graphics, Rectangle thumb, ThemePalette palette, uint state)
        {
            if (thumb.Width < 2 || thumb.Height < 2 || (state & (Invisible | Offscreen)) != 0) return;
            Color fill = !source.Enabled || (state & Unavailable) != 0 ? palette.ButtonDisabled :
                (state & Pressed) != 0 ? palette.ButtonPressed : palette.ButtonHover;
            GraphicsState saved = graphics.Save();
            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = ThemeVisuals.InputPath(thumb))
                using (var brush = new SolidBrush(fill)) graphics.FillPath(brush, path);
            }
            finally { graphics.Restore(saved); }
        }

        /// <summary>Обозначает существующие зоны пошаговой прокрутки, не подменяя их hit-test.</summary>
        /// <param name="graphics">Контекст полосы.</param>
        /// <param name="track">Полная область полосы.</param>
        /// <param name="horizontal">Направление полосы.</param>
        /// <param name="line">Размер штатной кнопки.</param>
        /// <param name="info">Состояния Windows.</param>
        /// <param name="palette">Цвета текущей темы.</param>
        private void DrawLineButtons(Graphics graphics, Rectangle track, bool horizontal, int line, ScrollBarInfo info, ThemePalette palette)
        {
            Rectangle first = horizontal ? new Rectangle(track.Left, track.Top, line, track.Height) :
                new Rectangle(track.Left, track.Top, track.Width, line);
            Rectangle last = horizontal ? new Rectangle(track.Right - line, track.Top, line, track.Height) :
                new Rectangle(track.Left, track.Bottom - line, track.Width, line);
            DrawLineButton(graphics, first, horizontal, -1, info.StartState, palette);
            DrawLineButton(graphics, last, horizontal, 1, info.EndState, palette);
        }

        /// <summary>Рисует компактную стрелку в штатной кнопке прокрутки.</summary>
        /// <param name="graphics">Контекст полосы.</param>
        /// <param name="bounds">Область штатной кнопки.</param>
        /// <param name="horizontal">Направление полосы.</param>
        /// <param name="direction">Знак направления прокрутки.</param>
        /// <param name="state">Нативное состояние кнопки.</param>
        /// <param name="palette">Цвета текущей темы.</param>
        private void DrawLineButton(Graphics graphics, Rectangle bounds, bool horizontal, int direction, uint state, ThemePalette palette)
        {
            if (bounds.Width < 7 || bounds.Height < 7 || (state & (Invisible | Offscreen)) != 0) return;
            ThemeVisuals.DrawScrollArrow(graphics, bounds, horizontal, direction,
                !source.Enabled || (state & Unavailable) != 0 ? palette.Grid : palette.MutedText);
        }

        /// <summary>Оформляет пустой участок заголовка ListView после штатной отрисовки его столбцов.</summary>
        private sealed class HeaderTail : NativeWindow
        {
            /// <summary>Исходный список в режиме Details.</summary>
            private readonly ListView view;
            /// <summary>Защита от вложенной обработки сообщений и повторного сбоя.</summary>
            private bool drawing, failed;
            /// <summary>Создаёт наблюдатель за дочерним HWND заголовка.</summary>
            /// <param name="source">Исходный список.</param>
            internal HeaderTail(ListView source) { view = source; }
            /// <summary>Подключает наблюдение только к существующему штатному заголовку.</summary>
            internal void Refresh()
            {
                if (failed || view.IsDisposed || !view.IsHandleCreated || !ThemeDataControls.OwnsDetails(view) || !ThemeBasicControls.IsPilot(view))
                { Detach(); return; }
                IntPtr hwnd = SendMessage(view.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero);
                if (hwnd != Handle)
                {
                    Detach();
                    if (hwnd != IntPtr.Zero) AssignHandle(hwnd);
                }
                Draw();
            }
            /// <summary>Отвязывается при пересоздании списка или заголовка.</summary>
            internal void Detach() { if (Handle != IntPtr.Zero) ReleaseHandle(); }
            /// <summary>После штатной обработки обновляет только пустой участок, не вмешиваясь в изменение ширины столбца.</summary>
            /// <param name="m">Сообщение заголовка.</param>
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                switch ((ChromeMessage)m.Msg)
                {
                    case ChromeMessage.Paint:
                    case ChromeMessage.Size:
                    case ChromeMessage.WindowPosChanged:
                    case ChromeMessage.LeftUp:
                    case ChromeMessage.MouseMove:
                    case ChromeMessage.NcPaint:
                        Draw(); break;
                }
            }
            /// <summary>Закрашивает область справа от последнего видимого столбца, сохраняя нативные границы столбцов.</summary>
            private void Draw()
            {
                if (drawing || failed || Handle == IntPtr.Zero || view.IsDisposed || !IsWindowVisible(Handle) ||
                    !ThemeDataControls.OwnsDetails(view) || !ThemeBasicControls.IsPilot(view)) return;
                drawing = true;
                IntPtr hwnd = Handle, dc = IntPtr.Zero;
                try
                {
                    if (!GetClientRect(hwnd, out NativeRect bounds)) return;
                    int count = SendMessage(hwnd, 0x1200, IntPtr.Zero, IntPtr.Zero).ToInt32();
                    if (count < 1) return;
                    int right = 0;
                    for (int i = 0; i < count; i++)
                    {
                        NativeRect column = new NativeRect();
                        if (SendMessage(hwnd, 0x1207, new IntPtr(i), ref column) != IntPtr.Zero)
                            right = Math.Max(right, column.Right);
                    }
                    if (right >= bounds.Right || bounds.Bottom < 1) return;
                    dc = GetDCEx(hwnd, IntPtr.Zero, 0x00000002 | 0x00000010);
                    if (dc == IntPtr.Zero) return;
                    ThemePalette palette = ThemeManager.PaletteFor(view);
                    using (Graphics graphics = Graphics.FromHdc(dc))
                    using (var brush = new SolidBrush(view.Enabled ? palette.Button : palette.ButtonDisabled))
                    using (var pen = new Pen(palette.Grid))
                    {
                        graphics.FillRectangle(brush, right, 0, bounds.Right - right, bounds.Bottom);
                        graphics.DrawLine(pen, right, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
                    }
                }
                catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
                {
                    failed = true;
                    System.Diagnostics.Trace.WriteLine("TS-04 header fallback: " + ex);
                }
                finally
                {
                    if (dc != IntPtr.Zero) ReleaseDC(hwnd, dc);
                    drawing = false;
                }
            }
        }

        /// <summary>Преобразует экранные границы в координаты полного окна, включая неклиентскую часть.</summary>
        /// <param name="rect">Экранный прямоугольник.</param>
        /// <param name="window">Экранные границы HWND.</param>
        private static Rectangle ToLocal(NativeRect rect, NativeRect window)
        {
            return Rectangle.FromLTRB(rect.Left - window.Left, rect.Top - window.Top, rect.Right - window.Left, rect.Bottom - window.Top);
        }

        /// <summary>Прямоугольник Win32 в экранных координатах.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            /// <summary>Границы прямоугольника.</summary>
            internal int Left, Top, Right, Bottom;
        }
        /// <summary>SCROLLBARINFO с шестью состояниями областей системной полосы.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct ScrollBarInfo
        {
            /// <summary>Размер структуры в байтах.</summary>
            internal uint Size;
            /// <summary>Экранные границы полосы.</summary>
            internal NativeRect Bounds;
            /// <summary>Размер кнопки, начало и конец бегунка, резерв.</summary>
            internal int LineButton, ThumbTop, ThumbBottom, Reserved;
            /// <summary>Состояния полосы, кнопок, областей страниц и бегунка.</summary>
            internal uint BarState, StartState, BeforeState, ThumbState, AfterState, EndState;
        }
        /// <summary>Читает клиентскую область дочернего заголовка.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rect);
        /// <summary>Читает дескриптор заголовка или число столбцов.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        /// <summary>Получает фактический прямоугольник одного столбца.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, ref NativeRect rect);
        /// <summary>Читает действительную геометрию штатной полосы.</summary>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetScrollBarInfo(IntPtr hwnd, int objectId, ref ScrollBarInfo info);
        /// <summary>Читает внешний прямоугольник HWND.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
        /// <summary>Получает DC окна с системным клипом соседних и дочерних окон.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetDCEx(IntPtr hwnd, IntPtr region, uint flags);
        /// <summary>Возвращает полученный контекст устройства.</summary>
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        /// <summary>Возвращает связанный HWND для исключения из области рисования.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        /// <summary>Определяет видимость системного дочернего окна.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hwnd);
    }
}
