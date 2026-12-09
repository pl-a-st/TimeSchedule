using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Подключение общей темы к главной форме без изменения календарной бизнес-логики.</summary>
    public partial class Form1
    {
        /// <summary>Переключатель темы доступен только в главном окне программы.</summary>
        protected override bool ShowThemeSwitch { get { return true; } }

        /// <summary>Календарь использует собственный тематический адаптер.</summary>
        protected override bool AutoThemeStandardControls { get { return false; } }

        /// <summary>Защищает календарь от обновления при первичном переносе контролов под заголовок.</summary>
        private bool mainThemeInitializing;

        /// <summary>Пункт меню для переключения пользовательской темы.</summary>
        private ToolStripMenuItem themeMenuItem;
        /// <summary>Единый шрифт управляемых элементов главной формы.</summary>
        private Font mainThemeFont;
        /// <summary>Шрифт полной даты и дня недели, читаемый при стандартной ширине столбца.</summary>
        private Font calendarDateFont;
        /// <summary>Правый отступ максимальной области календаря, определённый геометрией Designer.</summary>
        private int calendarRightMargin;
        /// <summary>Нижний отступ максимальной области календаря, определённый геометрией Designer.</summary>
        private int calendarBottomMargin;
        /// <summary>Дополнительный воздух справа, когда вертикальной полосы прокрутки нет.</summary>
        private const int CalendarNoVerticalScrollExtraMargin = 12;
        /// <summary>Предотвращает повторное изменение геометрии во время Resize.</summary>
        private bool fittingCalendarToPeople;
        /// <summary>Одна нижняя линия видимой сетки перед полосой горизонтальной прокрутки.</summary>
        private Panel mainCalendarGridEndLine;
        /// <summary>Правая граница рабочей сетки перед вертикальным скроллбаром.</summary>
        private Panel mainCalendarGridRightLine;
        /// <summary>Левая граница сетки, продолженная до верхней линии календарных дат.</summary>
        private Panel mainCalendarGridLeftLine;
        /// <summary>Верхняя граница только над областью календарной сетки.</summary>
        private Panel mainCalendarGridTopLine;
        /// <summary>Скрывает за пределами сетки лишнюю ширину фона шапки дат.</summary>
        private Panel mainCalendarHeaderEdge;
#if DEBUG
        /// <summary>Метка начала изменения цвета сетки для однократного измерения первого Paint.</summary>
        private long activationGridStartedAt;
#endif

        /// <summary>Подключает заголовок, меню, кнопки и выбор темы к действующей главной форме.</summary>
        private void InitializeMainTheme()
        {
            ThemeManager.SetTheme(ThemePreferenceStore.Load());
            mainThemeInitializing = true;
            try { PlaceClientContentBelowTitleBar(); }
            finally { mainThemeInitializing = false; }
            mainThemeFont = (Font)Font.Clone();
            calendarDateFont = (Font)plForDate.Font.Clone();
            calendarRightMargin = plMain.Parent.ClientSize.Width - plMain.Right;
            calendarBottomMargin = plMain.Parent.ClientSize.Height - plMain.Bottom;
            mainCalendarGridEndLine = new Panel { Height = 1, TabStop = false, Enabled = false };
            plMain.Parent.Controls.Add(mainCalendarGridEndLine);
            mainCalendarGridRightLine = new Panel { Width = 1, TabStop = false, Enabled = false };
            plMain.Parent.Controls.Add(mainCalendarGridRightLine);
            mainCalendarGridLeftLine = new Panel { Width = 1, TabStop = false, Enabled = false };
            plMain.Parent.Controls.Add(mainCalendarGridLeftLine);
            mainCalendarGridTopLine = new Panel { Height = 1, TabStop = false, Enabled = false };
            plMain.Parent.Controls.Add(mainCalendarGridTopLine);
            mainCalendarHeaderEdge = new Panel { TabStop = false, Enabled = false };
            plMain.Parent.Controls.Add(mainCalendarHeaderEdge);
            themeMenuItem = new ToolStripMenuItem("Тёмная тема") { Visible = false };
            themeMenuItem.Click += ToggleMainTheme;
            menuStrip1.Items.Add(themeMenuItem);
            ThemeControlStyler.EnableComboList(cBxSeetingsProjects);
            cBxShowTask.ApplyTheme();
            ThemeManager.Changed += MainThemeChanged;
            Disposed += MainThemeDisposed;
            plMain.Parent.Resize += MainCalendarHostResized;
            plMain.SizeChanged += MainCalendarBoundsChanged;
            plMain.ClientSizeChanged += MainCalendarBoundsChanged;
            plMain.VisibleChanged += MainCalendarVisibilityChanged;
            plForDate.SizeChanged += MainCalendarBoundsChanged;
            plPersonButton.SizeChanged += MainCalendarBoundsChanged;
            Shown += MainThemeShown;
            ApplyMainTheme();
            button1.Paint += PaintMainProjectHeaderEdge;
        }

        /// <summary>Завершает выравнивание после появления формы и её элементов.</summary>
        private void MainThemeShown(object sender, EventArgs e)
        {
            FitMainCalendarToPeople();
            ThemeControlStyler.EnsureInPlaceFrame(cBxSeetingsProjects);
            ThemeControlStyler.SetComboPopupPreparation(cBxSeetingsProjects,
                () => cBxSeetingsProjects_DropDown(cBxSeetingsProjects, EventArgs.Empty));
            ThemeControlStyler.EnsurePanelScrollBars(plMain);
            UpdateMainCalendarGridEndLine();
            ThemeControlStyler.EnsureInputSkins(dateTimePicker1);
        }

        /// <summary>Уточняет видимую область календаря при изменении размеров окна.</summary>
        private void MainCalendarHostResized(object sender, EventArgs e)
        {
            FitMainCalendarToPeople();
        }

        /// <summary>
        /// Ограничивает видимую сетку максимальной областью из Designer и количеством
        /// строк исполнителей. Поддерживает более свободный правый край при отсутствии
        /// вертикальной полосы. Не изменяет положение или размеры команд.
        /// </summary>
        private void FitMainCalendarToPeople()
        {
            Control host = plMain.Parent;
            if (fittingCalendarToPeople || IsDisposed || Disposing || host == null ||
                pBForLine == null || pBForLine.IsDisposed ||
                FormReadyToBeAddedControl != Statuses.FormReadyToBeAddedControl.Ready)
                return;

            fittingCalendarToPeople = true;
            host.SuspendLayout();
            try
            {
                int maxBottom = host.ClientSize.Height - calendarBottomMargin;
                int availableHeight = Math.Max(1, maxBottom - plMain.Top);
                int scrollHeight = SystemInformation.HorizontalScrollBarHeight;
                int contentHeight = Math.Max(Constants.ROW_HIGHT, pBForLine.Height);
                int intendedHeight = Math.Min(availableHeight, contentHeight + scrollHeight);
                bool verticalScrollNeeded = contentHeight + scrollHeight > availableHeight;
                int rightMargin = calendarRightMargin +
                    (verticalScrollNeeded ? 0 : CalendarNoVerticalScrollExtraMargin);
                int intendedWidth = Math.Max(1, host.ClientSize.Width - plMain.Left - rightMargin);

                if (plMain.Height != intendedHeight) plMain.Height = intendedHeight;
                if (plMain.Width != intendedWidth) plMain.Width = intendedWidth;
                if (plForDate.Width != intendedWidth) plForDate.Width = intendedWidth;
                UpdateMainCalendarGridEndLine();
            }
            finally
            {
                host.ResumeLayout(true);
                fittingCalendarToPeople = false;
            }
        }

        /// <summary>Обновляет обрамление календаря после изменения размеров составляющих панелей.</summary>
        private void MainCalendarBoundsChanged(object sender, EventArgs e)
        {
            UpdateMainCalendarGridEndLine();
        }

        /// <summary>Восстанавливает все линии сетки после скрытия и повторного показа календаря.</summary>
        private void MainCalendarVisibilityChanged(object sender, EventArgs e)
        {
            UpdateMainCalendarGridEndLine();
        }

        /// <summary>Выравнивает границы календаря по общей геометрии рабочей сетки.</summary>
        private void UpdateMainCalendarGridEndLine()
        {
            if (mainCalendarGridEndLine == null || mainCalendarGridEndLine.IsDisposed ||
                mainCalendarGridRightLine == null || mainCalendarGridRightLine.IsDisposed ||
                mainCalendarGridLeftLine == null || mainCalendarGridLeftLine.IsDisposed ||
                mainCalendarGridTopLine == null || mainCalendarGridTopLine.IsDisposed ||
                mainCalendarHeaderEdge == null || mainCalendarHeaderEdge.IsDisposed ||
                plMain.IsDisposed || plMain.Parent == null) return;

            int gridRight = plMain.Left + plMain.ClientSize.Width - 1;
            int gridBottom = plMain.Top + plMain.ClientSize.Height - 1;
            int headerTop = Math.Max(0, plForDate.Top - 1);
            int gridLeft = plMain.Left;
            bool visible = plMain.Visible && plMain.ClientSize.Width > 0 &&
                plMain.ClientSize.Height > 0;

            Rectangle bottomLine = new Rectangle(plMain.Left, gridBottom,
                Math.Max(0, gridRight - plMain.Left + 1), 1);
            bool bottomVisible = visible && plMain.HorizontalScroll.Visible;
            if (mainCalendarGridEndLine.Bounds != bottomLine)
                mainCalendarGridEndLine.Bounds = bottomLine;
            mainCalendarGridEndLine.Visible = bottomVisible;
            if (bottomVisible) mainCalendarGridEndLine.BringToFront();

            Rectangle rightLine = new Rectangle(gridRight, headerTop,
                1, Math.Max(0, gridBottom - headerTop + 1));
            if (mainCalendarGridRightLine.Bounds != rightLine)
                mainCalendarGridRightLine.Bounds = rightLine;
            mainCalendarGridRightLine.Visible = visible;
            if (visible) mainCalendarGridRightLine.BringToFront();

            Rectangle leftLine = new Rectangle(gridLeft, headerTop,
                1, Math.Max(0, gridBottom - headerTop + 1));
            if (mainCalendarGridLeftLine.Bounds != leftLine)
                mainCalendarGridLeftLine.Bounds = leftLine;
            mainCalendarGridLeftLine.Visible = visible;
            if (visible) mainCalendarGridLeftLine.BringToFront();

            Rectangle topLine = new Rectangle(gridLeft, headerTop,
                Math.Max(0, gridRight - gridLeft + 1), 1);
            if (mainCalendarGridTopLine.Bounds != topLine)
                mainCalendarGridTopLine.Bounds = topLine;
            mainCalendarGridTopLine.Visible = visible;
            if (visible) mainCalendarGridTopLine.BringToFront();

            int personnelHeight = Math.Max(1, gridBottom - plPersonButton.Top + 1);
            if (plPersonButton.Height != personnelHeight)
                plPersonButton.Height = personnelHeight;

            Rectangle headerExcess = new Rectangle(gridRight + 1, plForDate.Top,
                Math.Max(0, plForDate.Right - gridRight - 1), plForDate.Height);
            if (mainCalendarHeaderEdge.Bounds != headerExcess)
                mainCalendarHeaderEdge.Bounds = headerExcess;
            mainCalendarHeaderEdge.Visible = visible && headerExcess.Width > 0;
            if (mainCalendarHeaderEdge.Visible) mainCalendarHeaderEdge.BringToFront();
        }

        /// <summary>Переключает тему без загрузки задач или перестроения интерактивного Canvas.</summary>
        private void ToggleMainTheme(object sender, EventArgs e)
        {
            ThemeKind kind = ThemeManager.Current == ThemeKind.Light ? ThemeKind.Dark : ThemeKind.Light;
            ThemeManager.SetTheme(kind);
            ThemePreferenceStore.Save(kind);
        }

        /// <summary>Обновляет оформление при смене общей темы.</summary>
        private void MainThemeChanged(object sender, EventArgs e) { ApplyMainTheme(); }

        /// <summary>Оформляет только общие поверхности и элементы навигации.</summary>
        private void ApplyMainTheme()
        {
            ThemePalette palette = ThemeManager.PaletteFor(this);
            BackColor = palette.Window;
            ApplyMainSurfaceColors(palette);
            menuStrip1.BackColor = palette.Window;
            menuStrip1.ForeColor = palette.Text;
            MainThemeMenuRenderer menuRenderer = new MainThemeMenuRenderer(palette, true);
            menuStrip1.Renderer = menuRenderer;
            menuStrip1.Invalidate();
            foreach (ToolStripItem item in menuStrip1.Items)
                ApplyMenuItemColors(item, palette, menuRenderer);
            ApplyCanvasPilotMenuTheme(palette);
            themeMenuItem.Checked = ThemeManager.Current == ThemeKind.Dark;
            cBxShowTask.BackColor = palette.Surface;
            cBxShowTask.ForeColor = palette.Text;
            cBxShowTask.ApplyTheme();
            ApplyCalendarTheme();
            UpdateMainCalendarGridEndLine();
            ThemeControlStyler.Apply(cBxSeetingsProjects, null);
            ThemeControlStyler.Apply(dateTimePicker1, null);
            lblProjects.ForeColor = palette.Text;
            foreach (ButtonForShedule button in new[]
            {
                button1, button2, btnSetings, minusFiveDay, addFiveDays, bTnToDay, NewRefresh, btnNewTask
            }) ThemeControlStyler.Apply(button, null);
            menuStrip1.Invalidate();
        }

        /// <summary>Цвета главных поверхностей независимо от геометрии календаря.</summary>
        /// <param name="palette">Цвета текущего состояния главного окна.</param>
        private void ApplyMainSurfaceColors(ThemePalette palette)
        {
            if (mainCalendarGridEndLine != null && !mainCalendarGridEndLine.IsDisposed)
                mainCalendarGridEndLine.BackColor = ThemeVisuals.CalendarGridFor(palette);
            if (mainCalendarGridRightLine != null && !mainCalendarGridRightLine.IsDisposed)
                mainCalendarGridRightLine.BackColor = ThemeVisuals.CalendarHeaderLineFor(palette);
            if (mainCalendarGridLeftLine != null && !mainCalendarGridLeftLine.IsDisposed)
                mainCalendarGridLeftLine.BackColor = ThemeVisuals.CalendarHeaderLineFor(palette);
            if (mainCalendarGridTopLine != null && !mainCalendarGridTopLine.IsDisposed)
                mainCalendarGridTopLine.BackColor = ThemeVisuals.CalendarHeaderLineFor(palette);
            if (mainCalendarHeaderEdge != null && !mainCalendarHeaderEdge.IsDisposed)
                mainCalendarHeaderEdge.BackColor = palette.Window;
            ForeColor = palette.Text;
            plMain.BackColor = palette.Window;
            pBForLine.BackColor = palette.Window;
            plPersonButton.BackColor = palette.Window;
            plForDate.BackColor = palette.Surface;
            lblProjects.ForeColor = palette.Text;
        }

        /// <summary>Перекрашивает существующий календарь без чтения задач, изменения размера или подписок.</summary>
        /// <param name="previous">Предыдущее состояние окна.</param>
        /// <param name="palette">Цвета нового состояния окна.</param>
        internal override void OnWindowPaletteChanged(ThemePalette previous, ThemePalette palette)
        {
#if DEBUG
            activationGridStartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            ApplyMainSurfaceColors(palette);
            if (canvasPilotTaskMenu != null) ThemeContainerControls.RefreshMenuColors(canvasPilotTaskMenu, palette);
            cBxShowTask.BackColor = palette.Surface;
            cBxShowTask.ForeColor = palette.Text;
            foreach (Control control in plPersonButton.Controls)
                if (control is Button button && !button.IsDisposed)
                    ApplyPersonColors(button, palette);
            foreach (Control control in plForDate.Controls)
                if (control is TextBox date)
                {
                    date.BackColor = previous.Translate(date.BackColor, palette);
                    date.ForeColor = palette.Text;
                }
            RepaintCalendarGrid(palette);
        }

        /// <summary>Согласует обычные и вложенные меню, не меняя содержимое и обработчики.</summary>
        /// <param name="item">Пункт меню и его потомки.</param>
        /// <param name="palette">Активная палитра.</param>
        /// <param name="renderer">Общий оформитель раскрывающихся меню.</param>
        private static void ApplyMenuItemColors(ToolStripItem item, ThemePalette palette,
            MainThemeMenuRenderer renderer)
        {
            item.ForeColor = item.Enabled ? palette.Text : palette.MutedText;
            item.BackColor = item.Owner is ToolStripDropDown ? palette.Surface : palette.Window;
            if (!(item is ToolStripDropDownItem dropDown)) return;
            dropDown.DropDown.Renderer = renderer;
            dropDown.DropDown.BackColor = palette.Surface;
            if (dropDown.DropDown is ToolStripDropDownMenu menu)
            {
                bool hasImages = false, hasChecks = false;
                foreach (ToolStripItem child in menu.Items)
                {
                    hasImages |= child.Image != null;
                    if (child is ToolStripMenuItem option)
                        hasChecks |= option.Checked || option.CheckOnClick;
                }
                menu.ShowImageMargin = hasImages;
                menu.ShowCheckMargin = hasChecks;
                menu.Padding = new Padding(4, 3, 4, 3);
            }
            foreach (ToolStripItem child in dropDown.DropDownItems)
                ApplyMenuItemColors(child, palette, renderer);
        }


        /// <summary>Обновляет цвета уже созданных ячеек и растровой сетки без пересоздания задач.</summary>
        private void ApplyCalendarTheme()
        {
            ThemePalette palette = ThemeManager.PaletteFor(this);
            if (Program.ListPersonButton != null)
                foreach (PersonButton person in Program.ListPersonButton.PersonButtons)
                    ApplyPersonTheme(person.Button);
            ApplyTaskButtonTheme();
            if (Program.PoolTextBox != null)
                foreach (DateTextBox date in Program.PoolTextBox.ListTextBoxes)
                    if (date.HasCreatedTextBox)
                        ApplyDateTheme(date);
            RepaintCalendarGrid(palette);
        }

        /// <summary>Перерисовывает сетку; штатный виртуальный календарь не создаёт новый растр.</summary>
        /// <param name="palette">Цвета сетки данного окна.</param>
        private void RepaintCalendarGrid(ThemePalette palette)
        {
            if (pBForLine.Image != null && Bmp != null &&
                ReferenceEquals(pBForLine.Image, Bmp) && !calendarVirtualViewport)
            {
                using (Graphics graphics = Graphics.FromImage(Bmp))
                {
                    graphics.Clear(palette.Window);
                    DrawHorizontalGridLines(graphics);
                    DrawVerticalGridLines(graphics);
                }
            }
            pBForLine.Invalidate();
            plForDate.Invalidate();
            plPersonButton.Invalidate();
        }

        /// <summary>Обновляет только цвета резервных кнопок задач при переключении темы.</summary>
        private static void ApplyTaskButtonTheme()
        {
            if (Program.ListTaskButtons == null) return;
            foreach (TaskButton taskButton in Program.ListTaskButtons.TaskButtons)
            {
                Color background = ThemeVisuals.TaskDisplayColor(taskButton.Task.Color);
                Color foreground = ThemeVisuals.TaskTextColor(taskButton.Task);
                foreach (Button button in taskButton.Buttons)
                {
                    if (button.IsDisposed) continue;
                    button.BackColor = background;
                    button.ForeColor = foreground;
                }
            }
        }

        /// <summary>Применяет палитру к заголовку сотрудника без изменения события Click.</summary>
        private void ApplyPersonTheme(Button button)
        {
            ThemePalette palette = ThemeManager.PaletteFor(this);
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 0;
            ApplyPersonColors(button, palette);
            button.Font = mainThemeFont;
            button.Paint -= PaintPersonTableCell;
            button.Paint += PaintPersonTableCell;
            button.Invalidate();
        }

        /// <summary>Меняет цвета заголовка сотрудника без повторного подключения Paint.</summary>
        /// <param name="button">Существующая кнопка сотрудника.</param>
        /// <param name="palette">Цвета данного окна.</param>
        private static void ApplyPersonColors(Button button, ThemePalette palette)
        {
            button.BackColor = palette.Button;
            button.ForeColor = palette.Text;
            button.FlatAppearance.MouseOverBackColor = palette.ButtonHover;
            button.FlatAppearance.MouseDownBackColor = palette.ButtonPressed;
        }

        /// <summary>Отделяет строки сотрудников теми же линиями, что и календарь, без изменения кнопок.</summary>
        private static void PaintPersonTableCell(object sender, PaintEventArgs e)
        {
            Button button = sender as Button;
            if (button == null || button.Width < 2 || button.Height < 2) return;
            // Горизонтальную границу уже рисует календарная сетка; второй контур
            // на кнопке сотрудника создавал ложную двойную линию.
            using (Pen right = new Pen(ThemeVisuals.CalendarHeaderLineFor(ThemeManager.PaletteFor(button))))
                e.Graphics.DrawLine(right, button.Width - 1, 0,
                    button.Width - 1, button.Height - 1);
        }

        /// <summary>Завершает кнопку проектов одной линией календарной шапки.</summary>
        private static void PaintMainProjectHeaderEdge(object sender, PaintEventArgs e)
        {
            Control header = sender as Control;
            if (header == null || header.Width < 2 || header.Height < 2) return;
            using (var pen = new Pen(ThemeVisuals.CalendarHeaderLineFor(ThemeManager.PaletteFor(header))))
                e.Graphics.DrawLine(pen, 0, header.Height - 1,
                    header.Width - 1, header.Height - 1);
        }

        /// <summary>Применяет утверждённую палитру к существующему контекстному меню задач Canvas.</summary>
        /// <param name="palette">Палитра активной темы.</param>
        private void ApplyCanvasPilotMenuTheme(ThemePalette palette)
        {
            if (canvasPilotTaskMenu == null || canvasPilotTaskMenu.IsDisposed) return;
            MainThemeMenuRenderer renderer = new MainThemeMenuRenderer(palette);
            canvasPilotTaskMenu.Renderer = renderer;
            canvasPilotTaskMenu.BackColor = palette.Surface;
            canvasPilotTaskMenu.ForeColor = palette.Text;
            canvasPilotTaskMenu.ShowImageMargin = false;
            canvasPilotTaskMenu.ShowCheckMargin = false;
            if (mainThemeFont != null) canvasPilotTaskMenu.Font = mainThemeFont;
            foreach (ToolStripItem item in canvasPilotTaskMenu.Items)
                ApplyCanvasPilotMenuItemColors(item, palette, renderer);
            canvasPilotTaskMenu.Invalidate();
        }

        /// <summary>Оформляет вложенные пункты, сохраняя события, статусы и права доступа.</summary>
        private void ApplyCanvasPilotMenuItemColors(ToolStripItem item, ThemePalette palette,
            MainThemeMenuRenderer renderer)
        {
            item.ForeColor = item.Enabled ? palette.Text : palette.MutedText;
            item.BackColor = palette.Surface;
            if (!(item is ToolStripDropDownItem dropDown)) return;
            dropDown.DropDown.Renderer = renderer;
            dropDown.DropDown.BackColor = palette.Surface;
            if (dropDown.DropDown is ToolStripDropDownMenu menu)
            {
                menu.ShowImageMargin = false;
                menu.ShowCheckMargin = ReferenceEquals(item, canvasPilotStatusMenuItem);
            }
            foreach (ToolStripItem child in dropDown.DropDownItems)
                ApplyCanvasPilotMenuItemColors(child, palette, renderer);
        }

        /// <summary>Оформляет рабочую дату, включая акцент на сегодняшнем дне.</summary>
        private void ApplyDateTheme(DateTextBox date)
        {
            ThemePalette palette = ThemeManager.PaletteFor(this);
            TextBox box = date.TextBox;
            box.BackColor = date.Date == DateTime.Today ? palette.Accent : palette.Surface;
            box.ForeColor = palette.Text;
            box.BorderStyle = BorderStyle.None;
            box.Font = calendarDateFont;
            box.Text = ThemeVisuals.CalendarDate(date.Date);
        }

        /// <summary>Использует общий цвет сетки из единого источника.</summary>
        private Color CalendarGridColor => ThemeVisuals.CalendarGridFor(ThemeManager.PaletteFor(this));

        /// <summary>Снимает подписку на тему и освобождает созданный шрифт.</summary>
        private void MainThemeDisposed(object sender, EventArgs e)
        {
            ThemeManager.Changed -= MainThemeChanged;
            themeMenuItem.Click -= ToggleMainTheme;
            if (plMain.Parent != null)
            {
                plMain.Parent.Resize -= MainCalendarHostResized;
            }
            plMain.SizeChanged -= MainCalendarBoundsChanged;
            plMain.ClientSizeChanged -= MainCalendarBoundsChanged;
            plMain.VisibleChanged -= MainCalendarVisibilityChanged;
            plForDate.SizeChanged -= MainCalendarBoundsChanged;
            plPersonButton.SizeChanged -= MainCalendarBoundsChanged;
            button1.Paint -= PaintMainProjectHeaderEdge;
            Shown -= MainThemeShown;
            calendarDateFont.Dispose();
            mainThemeFont.Dispose();
        }

    }
}
