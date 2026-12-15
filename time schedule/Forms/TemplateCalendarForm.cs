using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Изолированный календарь черновика; существующие задачи не редактируются.</summary>
    public sealed partial class TemplateCalendarForm : UnifiedWindowForm
    {
        /// <summary>Независимый исходный расчет для восстановления.</summary>
        private readonly List<TemplatePlanRow> initial;
        /// <summary>Стек состояний до принятых действий.</summary>
        private readonly Stack<List<TemplatePlanRow>> undo = new Stack<List<TemplatePlanRow>>();
        /// <summary>Только чтение существующих задач и справочника.</summary>
        private readonly List<Task> existing;
        /// <summary>Доступные и новые исполнители.</summary>
        private string[] persons;
        /// <summary>Рабочий календарь, дерево и заданный срок.</summary>
        private readonly BatchSettings settings;
        /// <summary>Заданная граница проекта.</summary>
        private readonly DateTime anchor;
        /// <summary>Направление отсчёта дат.</summary>
        private readonly TemplateDirection direction;
        /// <summary>Владелец общего редактора и полных правил черновика.</summary>
        private readonly TemplateDraftForm draftOwner;
        /// <summary>Общий механизм связей и подсказок.</summary>
        private readonly CalendarLinks connections = new CalendarLinks();
        /// <summary>Подсказки текущего холста.</summary>
        private readonly ToolTip hints = new ToolTip();
        /// <summary>Контекстная команда только для черновых задач.</summary>
        private ContextMenuStrip taskMenu;
        /// <summary>Шрифты статусов, создаваемые однократно для каждого начертания.</summary>
        private readonly Dictionary<FontStyle, Font> taskFonts = new Dictionary<FontStyle, Font>();
        /// <summary>Фильтр дерева для обеих категорий задач.</summary>
        private TaskProjectPaths.FilterCriterion filter;
        /// <summary>Идентификаторы задач, скрытых фильтром, обновляются при перестроении, не при рисовании.</summary>
        private readonly HashSet<long> filteredIds = new HashSet<long>();
        /// <summary>Текущая независимая модель результата.</summary>
        internal List<TemplatePlanRow> Plan { get; private set; }
        /// <summary>Отображаемые даты в порядке рабочих дней.</summary>
        private List<DateTime> dates = new List<DateTime>();
        /// <summary>Границы исполнителей для назначения при переносе.</summary>
        private readonly List<Tuple<string, Rectangle>> lanes = new List<Tuple<string, Rectangle>>();
        /// <summary>Геометрия видимых задач и отдельные сегменты для hit-test.</summary>
        private readonly Dictionary<long, TaskButton> bands = new Dictionary<long, TaskButton>();
        /// <summary>Идентификаторы реальных задач отрицательны, черновых положительны.</summary>
        private long selected, pressed;
        /// <summary>Начало движения и режим изменения границы.</summary>
        private Point down;
        /// <summary>Режим перетаскивания: 0 перенос, -1 начало, 1 окончание.</summary>
        private CalendarGrabMode grabMode;
        /// <summary>Предварительное состояние жеста, не меняющее Plan до подтверждения.</summary>
        private List<TemplatePlanRow> dragPlan;
        /// <summary>Полосы предварительного размещения, включая соседей.</summary>
        private Dictionary<long, TaskButton> dragBands;
        /// <summary>Состояние захвата мыши и выбранного столбца.</summary>
        private bool dragging;
        private int dragOffset;
        /// <summary>Задача под указателем.</summary>
        private long hovered;
        /// <summary>Независимые копии видимых задач, включая существующие только для чтения.</summary>
        private List<Task> shown = new List<Task>();
        /// <summary>Реальные кнопки исполнителей и видимые ячейки шкалы.</summary>
        private readonly Dictionary<string, Button> personButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, DateTextBox> dateCells = new Dictionary<int, DateTextBox>();
        /// <summary>Кеш кистей холста, освобождаемый вместе с формой.</summary>
        private readonly Dictionary<int, SolidBrush> brushes = new Dictionary<int, SolidBrush>();
        /// <summary>Границы рабочей шкалы и логические размеры.</summary>
        private DateTime rangeStart, rangeFinish;
        private DateTime? navigationDate;
        private int logicalWidth, logicalHeight;
        private bool refreshingHeaders;
        /// <summary>Календарное колесо и остатки точной прокрутки.</summary>
        private CalendarWheelFilter wheelFilter;
        private int horizontalWheel, verticalWheel;
        /// <summary>Последняя рассчитанная рабочая колонка и строка жеста.</summary>
        private Point? dragKey;
        /// <summary>Причина недопустимой позиции последнего жеста.</summary>
        private string dragError;
        /// <summary>Текущая горизонтальная координата начала видимого участка.</summary>
        private int Origin => Math.Max(0, -scroll.AutoScrollPosition.X);
        /// <summary>Фактические координаты мыши с учётом виртуального viewport.</summary>
        private Point Pointer()
        {
            Point p = canvas.PointToClient(Control.MousePosition);
            p.X += Origin;
            return p;
        }
        /// <summary>Смещение от левого края календаря до первой даты.</summary>
        private const int PersonWidth = 170, HeaderHeight = Constants.ROW_HIGHT + Constants.MIN_ROW_HIGHT;

        /// <summary>Создаёт календарную поверхность без снимка данных для Designer.</summary>
        public TemplateCalendarForm()
        {
            InitializeComponent();
            Disposed += (s, e) =>
            {
                if (wheelFilter != null) Application.RemoveMessageFilter(wheelFilter);
                ThemeManager.Changed -= CalendarThemeChanged;
                hints.Dispose();
                taskMenu?.Dispose();
                foreach (Font font in taskFonts.Values) font.Dispose();
                taskFonts.Clear();
                foreach (var brush in brushes.Values) brush.Dispose();
                brushes.Clear();
            };
        }

        /// <summary>Создаёт независимый календарь, не изменяя данные приложения.</summary>
        internal TemplateCalendarForm(List<TemplatePlanRow> plan, List<Task> existing, string[] persons, BatchSettings settings, DateTime anchor, TemplateDirection direction, TemplateDraftForm draftOwner) : this()
        {
            initial = Clone(plan); Plan = Clone(plan); this.existing = existing; this.persons = persons;
            this.settings = settings; this.anchor = anchor; this.direction = direction; this.draftOwner = draftOwner;
            choose.Click += (s, e) => Safe(ChooseProjects);
            showExisting.CheckedChanged += (s, e) => { choose.Enabled = showExisting.Checked; Safe(Rebuild); };
            linkMode.Items.AddRange(new[] { "Показать все", "Для выбранной задачи", "Не показывать" });
            linkMode.SelectedIndex = (int)CalendarLinkMode.Selected;
            linkMode.SelectedIndexChanged += (s, e) => canvas.Invalidate();
            undoButton.Click += (s, e) => Safe(() => { if (undo.Count > 0) { Plan = undo.Pop(); Rebuild(); } });
            restoreButton.Click += (s, e) => Safe(() => { undo.Push(Clone(Plan)); Plan = Clone(initial); Rebuild(); });
            using (var appearance = new ThemeControlAppearance())
            { appearance.SetButtonColorRole(ok, ButtonColorRole.Accent); appearance.SetButtonColorRole(today, ButtonColorRole.Accent); appearance.SetDatePickerVisualHeight(goDate, 34); }
            goDate.Value = Plan.Min(r => r.Start);
            goDate.CloseUp += (sender, args) => Safe(() => Navigate(goDate.Value));
            goDate.KeyUp += (sender, args) => { if (args.KeyCode == Keys.Enter) Safe(() => Navigate(goDate.Value)); };
            previousWeek.Click += (sender, args) => ScrollBy(-5, 0);
            nextWeek.Click += (sender, args) => ScrollBy(5, 0);
            today.Click += (sender, args) => Safe(() => Navigate(DateTime.Today));
            projectStart.Click += (sender, args) => ScrollToPlan();
            newTask.Click += (sender, args) => Safe(AddTask);
            navigation.Resize += (sender, args) => CenterNavigation();
            navigationCommands.SizeChanged += (sender, args) => CenterNavigation();
            body.Resize += (sender, args) => FitCalendarHeight();
            CenterNavigation();
            taskMenu = new ContextMenuStrip();
            var duplicate = new ToolStripMenuItem("Дублировать задачу");
            duplicate.Click += (sender, args) => Safe(() => DuplicateTask(selected));
            taskMenu.Items.Add(duplicate);
            canvas.ContextMenuStrip = taskMenu;
            taskMenu.Opening += (sender, args) => args.Cancel = dragging || selected <= 0 || !Plan.Any(r => r.Task.Id == selected);
            KeyDown += (sender, args) => { if (args.KeyCode == Keys.Escape && dragging) { args.Handled = args.SuppressKeyPress = true; CancelDrag(); } };
            canvas.MouseCaptureChanged += (sender, args) => { if (dragging && !canvas.Capture) CancelDrag(); };
            canvas.Paint += PaintCalendar;
            canvas.MouseDown += Press;
            canvas.MouseMove += MovePointer;
            canvas.MouseLeave += (sender, args) => { if (!dragging && hovered != 0) { hovered = 0; canvas.Invalidate(); } };
            wheelFilter = new CalendarWheelFilter(this, ScrollWheel, () => scroll.Visible, scroll, dateHeader, personHeader);
            canvas.MouseUp += Release;
            canvas.MouseDoubleClick += EditSelected;
            dateHeader.Paint += PaintDateGrid;
            personCaption.Paint += PaintPersonCaption;
            scroll.Scroll += (s, e) => { RefreshHeaders(); if (dragging) UpdateDrag(Pointer()); };
            scroll.MouseWheel += (s, e) => RefreshHeaders();
            scroll.ClientSizeChanged += (s, e) => RefreshHeaders();
            Rebuild();
            Application.AddMessageFilter(wheelFilter);
        }

        /// <summary>Применяет специализированные цвета после повторного общего оформления при первом показе.</summary>
        /// <param name="e">Данные события первого показа формы.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CalendarThemeChanged(this, EventArgs.Empty);
            ThemeManager.Changed += CalendarThemeChanged;
            if (Plan != null && Plan.Count > 0) { FitCalendarHeight(); CenterNavigation(); ScrollToPlan(); }
        }

        /// <summary>Удерживает нижние кнопки в центре окна, как в главном календаре.</summary>
        private void CenterNavigation() => navigationCommands.Left = Math.Max(0, (navigation.ClientSize.Width - navigationCommands.Width) / 2);

        /// <summary>При прокрутке строки исполнителей и шапка дат остаются на месте.</summary>
        private void RefreshHeaders()
        {
            if (refreshingHeaders || IsDisposed || Disposing) return;
            refreshingHeaders = true;
            try
            {
                if (logicalWidth > 0)
                {
                    canvas.Width = Math.Min(Math.Max(1, scroll.ClientSize.Width), Math.Max(1, logicalWidth - Origin));
                    if (canvas.Left != 0) canvas.Left = 0;
                    LayoutDates();
                    foreach (var lane in lanes)
                        if (personButtons.TryGetValue(lane.Item1, out Button button))
                            button.Top = lane.Item2.Top + scroll.AutoScrollPosition.Y;
                }
                dateHeader.Invalidate(); personHeader.Invalidate(); canvas.Invalidate();
            }
            finally { refreshingHeaders = false; }
        }

        /// <summary>При открытии показывает начало создаваемого проекта, а не произвольный месяц до него.</summary>
        private void ScrollToPlan()
        {
            var first = Plan.OrderBy(r => r.Start).First();
            int y = bands.TryGetValue(first.Task.Id, out TaskButton band) ? Rectangles(band).Select(r => r.Top).DefaultIfEmpty(0).Min() : 0;
            scroll.AutoScrollPosition = new Point(CalendarCanvas.DateOffset(dates, first.Start), Math.Max(0, y - Constants.ROW_HIGHT));
            RefreshHeaders();
        }

        /// <summary>Общий механизм оформления подсказок с актуальным владельцем.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e); ThemeToolTips.ApplyComponent(hints, this);
        }
        /// <summary>Смена палитры не перестраивает данные.</summary>
        internal override void OnWindowPaletteChanged(ThemePalette previous, ThemePalette current)
        {
            base.OnWindowPaletteChanged(previous, current);
            CalendarThemeChanged(this, EventArgs.Empty);
        }

        /// <summary>Обновляет специализированные поверхности после общего оформления или смены активности.</summary>
        /// <param name="sender">Источник изменения темы.</param>
        /// <param name="e">Данные события.</param>
        private void CalendarThemeChanged(object sender, EventArgs e)
        {
            if (IsDisposed || Disposing) return;
            var palette = ThemeManager.PaletteFor(this);
            ApplyPersonHeaderColors(palette);
            foreach (var button in personButtons.Values) CalendarCanvas.ApplyPersonColors(button, palette);
            foreach (var date in dateCells.Values) CalendarCanvas.ApplyDateTheme(date, dateHeader.Font, palette);
            canvas.Invalidate(); RefreshHeaders();
        }

        /// <summary>Отказ операции сообщается пользователю с диагностикой.</summary>
        private void Safe(Action action)
        {
            try { action(); }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
            { System.Diagnostics.Trace.TraceWarning(ex.ToString()); ThemedMessageBox.Show(this, ex.Message); }
        }
        /// <summary>Копирование графа для отмены и изолированного расчета.</summary>
        private static List<TemplatePlanRow> Clone(IEnumerable<TemplatePlanRow> rows) => rows.Select(r => r.Copy()).ToList();
        /// <summary>Штатное дерево применяется только в режиме показа существующих задач.</summary>
        private void ChooseProjects()
        {
            if (TaskProjectPaths.ChooseFilter(this, settings.Tree, Plan.Select(r => r.ProjectPaths)
                .Concat(existing.Select(t => TaskProjectPaths.Format(t.GetTreeProjects()))), filter, out var selectedFilter))
            { filter = selectedFilter; Rebuild(); }
        }
        /// <summary>Проверяет видимость проектной принадлежности без изменения графа.</summary>
        private bool VisibleProject(string path) => !showExisting.Checked || filter == null || filter.Matches(path);

        /// <summary>Создает независимую штатную модель задачи для общей геометрии, не обращаясь к Program.</summary>
        private static Task Model(TemplatePlanRow r)
        {
            var task = new Task(TaskStatus.New, r.Task.Name, r.Task.Person, r.Task.Id, 0,
                r.Start, r.Finish, (r.Finish - r.Start).Days + 1, r.Task.Days, Color.FromArgb(r.Task.Argb), r.Task.Priority);
            task.SetTags(r.Task.Tags);
            task.SetComment(r.Task.Comment);
            task.SetPredecessors(r.Task.Previous, r.Task.Mode);
            return task;
        }

        /// <summary>Пересчитывает рабочие колонки и размещение пересекающихся полос по исполнителям.</summary>
        private void Rebuild()
        {
            if (selected > 0 && !Plan.Any(r => r.Task.Id == selected)) selected = 0;
            int oldOffset = -scroll.AutoScrollPosition.X;
            int oldColumn = oldOffset / Constants.COLUMN_WITH;
            DateTime? anchorDate = oldColumn < dates.Count ? (DateTime?)dates[oldColumn] : null;
            int oldY = -scroll.AutoScrollPosition.Y;
            DateTime first = Plan.Min(r => r.Start), last = Plan.Max(r => r.Finish);
            if (navigationDate.HasValue)
            {
                if (navigationDate.Value < first) first = navigationDate.Value;
                if (navigationDate.Value > last) last = navigationDate.Value;
            }
            DateTime begin = first.AddDays(-Math.Min(7, (first - DateTimePicker.MinimumDateTime).Days));
            DateTime finish = last;
            if (direction == TemplateDirection.FromStart)
                finish = last.AddDays(Math.Min(7, (DateTimePicker.MaximumDateTime - last).Days));
            else if (anchor > finish) finish = anchor;
            if ((finish - begin).Days > 28000) throw new InvalidDataException("Слишком большой диапазон для просмотра.");
            dates.Clear(); bands.Clear(); lanes.Clear();
            for (DateTime d = begin; d <= finish; d = d.AddDays(1))
                if (BatchTaskCreation.IsWorkingDay(d, settings.Holidays)) dates.Add(d);
            if (dates.Count > 20000) throw new InvalidDataException("Слишком большой диапазон для просмотра.");
            filteredIds.Clear();
            if (showExisting.Checked && filter != null)
            {
                foreach (var row in Plan.Where(r => !VisibleProject(r.ProjectPaths))) filteredIds.Add(row.Task.Id);
                foreach (var task in existing.Where(t => !VisibleProject(TaskProjectPaths.Format(t.GetTreeProjects())))) filteredIds.Add(-task.Number);
            }
            var visible = Plan.Where(r => !filteredIds.Contains(r.Task.Id)).Select(Model).ToList();
            if (showExisting.Checked)
                visible.AddRange(existing.Where(t => t.DateStart <= finish && t.DateFinish >= begin &&
                    !filteredIds.Contains(-t.Number)).Select(t => new Task(t.Status, t.Name, t.PersonFamaly,
                        -t.Number, -t.TaskNumberAfter, t.DateStart < begin ? begin : t.DateStart,
                        t.DateFinish > finish ? finish : t.DateFinish, t.CountDays, t.CountWorkingDays, t.Color, t.Priority)));
            rangeStart = begin; rangeFinish = finish; shown = visible;
            int y = 0;
            foreach (string person in persons.Concat(visible.Select(t => t.PersonFamaly)).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(name => visible.Any(t => string.Equals(t.PersonFamaly, name, StringComparison.OrdinalIgnoreCase))))
            {
                var tasks = new ListTasks();
                tasks.SetTasks(visible.Where(t => string.Equals(t.PersonFamaly, person, StringComparison.OrdinalIgnoreCase)).ToList());
                tasks.AssingPlace();
                foreach (var t in tasks.Tasks)
                    bands[t.Number] = new TaskButton(t, y + t.PlaceInSynchTask * Constants.ROW_HIGHT, begin, finish, settings.Holidays);
                int height = Math.Max(1, tasks.Tasks.Count == 0 ? 0 : tasks.Tasks.Max(t => t.PlaceInSynchTask) + 1) * Constants.ROW_HIGHT;
                lanes.Add(Tuple.Create(person, new Rectangle(0, y, PersonWidth - 1, height))); y += height + Constants.MIN_ROW_HIGHT;
            }
            logicalWidth = dates.Count * Constants.COLUMN_WITH;
            logicalHeight = Math.Max(Constants.ROW_HIGHT, y - Constants.MIN_ROW_HIGHT);
            scroll.AutoScrollMinSize = new Size(logicalWidth, logicalHeight);
            canvas.Height = logicalHeight;
            FitCalendarHeight();
            foreach (var date in dateCells.Values) date.TextBox.Dispose();
            dateCells.Clear();
            RebuildPersonButtons();
            first = Plan.Min(r => r.Start); last = Plan.Max(r => r.Finish);
            calculationCaption.Text = direction == TemplateDirection.FromStart ? "Расчёт по дате начала" : "Расчёт по дате завершения";
            info.Text = "Начало: " + TaskTableRow.DateText(first) + (direction == TemplateDirection.FromStart ? "   Задано начало: " : "   Задано окончание: ") + TaskTableRow.DateText(anchor) +
                "   Фактическое окончание: " + TaskTableRow.DateText(last) + "   Раб. дни: " +
                BatchTaskCreation.CountWorkingDays(first, last, settings.Holidays) + (first < DateTime.Today ? "   Работы уже должны были начаться." : "");
            if (anchorDate.HasValue)
            {
                int index = dates.FindIndex(d => d >= anchorDate.Value);
                scroll.AutoScrollPosition = new Point(Math.Max(0, index) * Constants.COLUMN_WITH + oldOffset % Constants.COLUMN_WITH, oldY);
            }
            canvas.Invalidate(); RefreshHeaders();
        }

        /// <summary>Располагает прокрутку краем под календарной сеткой, как в главном окне, не растягивая пустую область.</summary>
        private void FitCalendarHeight()
        {
            if (logicalHeight <= 0) return;
            int available = body.ClientSize.Height - body.Padding.Vertical - toolbar.Height - calculationCaption.Height -
                info.Height - navigation.Height - bottom.Height;
            int wanted = headerHost.Height + logicalHeight + SystemInformation.HorizontalScrollBarHeight + 2;
            int height = Math.Max(headerHost.Height + Constants.ROW_HIGHT, Math.Min(wanted, available));
            if (calendarHost.Height != height) calendarHost.Height = height;
        }

        /// <summary>Использует штатные прямоугольники, недельные стыки, заливку и текст задач.</summary>
        private Rectangle[] Rectangles(TaskButton button)
        {
            var segments = button.CanvasPilotSegments.ToArray();
            return segments.Select((r, i) => ThemeVisuals.TaskBandBounds(r, 0, 0, button.Task.PlaceInSynchTask == 0 && r.Y > 0,
                button.IsRightWeekSeparator(i), button.IsWeekSplit(i - 1), button.IsWeekSplit(i))).ToArray();
        }
        /// <summary>Переходит к любой допустимой дате, при необходимости расширяя рабочий диапазон.</summary>
        private void Navigate(DateTime date)
        {
            if (date < rangeStart || date > rangeFinish)
            {
                var old = navigationDate; navigationDate = date;
                try { Rebuild(); }
                catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
                { navigationDate = old; Rebuild(); throw; }
            }
            scroll.AutoScrollPosition = new Point(CalendarCanvas.DateOffset(dates, date), -scroll.AutoScrollPosition.Y);
            RefreshHeaders();
        }

        /// <summary>Колесо по датам, Shift+колесо по исполнителям — тот же шаг, что в главном календаре.</summary>
        private void ScrollWheel(int delta, bool vertical)
        {
            int steps = vertical ? CalendarCanvas.WheelSteps(delta, ref verticalWheel) : CalendarCanvas.WheelSteps(delta, ref horizontalWheel);
            if (steps != 0) ScrollBy(vertical ? 0 : -steps, vertical ? -steps : 0);
        }

        /// <summary>Общая шкала дат: сдвиг на рабочие столбцы и строки.</summary>
        private void ScrollBy(int columns, int rows)
        {
            scroll.AutoScrollPosition = new Point(Math.Max(0, Origin + columns * Constants.COLUMN_WITH),
                Math.Max(0, -scroll.AutoScrollPosition.Y + rows * Constants.ROW_HIGHT));
            RefreshHeaders();
            if (dragging) UpdateDrag(Pointer());
        }

        /// <summary>Материализует только видимые штатные ячейки DateTextBox.</summary>
        private void LayoutDates()
        {
            int first = Math.Max(0, Origin / Constants.COLUMN_WITH);
            int last = Math.Min(dates.Count - 1, (Origin + scroll.ClientSize.Width) / Constants.COLUMN_WITH);
            var unused = new Queue<TextBox>();
            foreach (int i in dateCells.Keys.Where(i => i < first || i > last).ToArray())
            {
                var cell = dateCells[i]; dateCells.Remove(i);
                dateHeader.Controls.Remove(cell.TextBox); unused.Enqueue(cell.TextBox);
            }
            for (int i = first; i <= last; i++)
            {
                if (!dateCells.TryGetValue(i, out DateTextBox date))
                {
                    date = new DateTextBox(dates[i], dateHeader.Height, i * Constants.COLUMN_WITH);
                    if (unused.Count > 0) date.ReuseTextBox(unused.Dequeue());
                    dateCells.Add(i, date);
                    dateHeader.Controls.Add(date.TextBox);
                    CalendarCanvas.ApplyDateTheme(date, dateHeader.Font, ThemeManager.PaletteFor(this));
                }
                date.TextBox.Location = new Point(i * Constants.COLUMN_WITH - Origin, 0);
            }
            while (unused.Count > 0) unused.Dequeue().Dispose();
        }

        /// <summary>Создаёт штатные кнопки только для исполнителей видимых задач.</summary>
        private void RebuildPersonButtons()
        {
            foreach (var button in personButtons.Values) button.Dispose();
            personButtons.Clear();
            foreach (var lane in lanes)
            {
                string name = lane.Item1;
                var button = new CalendarPersonButton { Text = name.Length == 0 ? "Без исполнителя" : name,
                    Bounds = lane.Item2, TabStop = false };
                personHeader.Controls.Add(button);
                CalendarCanvas.ApplyPersonTheme(button, Font, ThemeManager.PaletteFor(this));
                button.Click += (sender, args) => Safe(() =>
                {
                    var ids = Plan.Where(r => VisibleProject(r.ProjectPaths) && string.Equals(r.Task.Person, name, StringComparison.OrdinalIgnoreCase))
                        .Select(r => r.Task.Id).ToArray();
                    var real = showExisting.Checked ? existing.Where(t => shown.Any(v => v.Number == -t.Number) &&
                        string.Equals(t.PersonFamaly, name, StringComparison.OrdinalIgnoreCase)).ToList() : new List<Task>();
                    EditRows(ids, real, "Исполнитель: " + name);
                });
                personButtons.Add(name, button);
            }
        }

        /// <summary>Отделяет заголовок исполнителей от первой кнопки той же линией, что календарную шкалу.</summary>
        private void PaintPersonCaption(object sender, PaintEventArgs e)
        {
            using (var pen = new Pen(ThemeVisuals.CalendarHeaderLineFor(ThemeManager.PaletteFor(personCaption))))
            {
                e.Graphics.DrawLine(pen, 0, personCaption.Height - 1, personCaption.Width, personCaption.Height - 1);
                e.Graphics.DrawLine(pen, personCaption.Width - 1, 0, personCaption.Width - 1, personCaption.Height - 1);
            }
        }

        /// <summary>Граница шкалы за пределом последней ячейки.</summary>
        private void PaintDateGrid(object sender, PaintEventArgs e)
        {
            var palette = ThemeManager.PaletteFor(dateHeader);
            e.Graphics.Clear(palette.Window);
            using (var pen = new Pen(ThemeVisuals.CalendarHeaderLineFor(palette)))
                e.Graphics.DrawLine(pen, 0, dateHeader.Height - 1, Math.Max(0, Math.Min(dateHeader.Width, logicalWidth - Origin)), dateHeader.Height - 1);
        }

        /// <summary>Сохраняет зазоры между исполнителями и шапкой цветом окна, как в главной форме.</summary>
        /// <param name="palette">Палитра текущего окна.</param>
        private void ApplyPersonHeaderColors(ThemePalette palette)
        {
            personHeader.BackColor = palette.Window;
            personCaptionHost.BackColor = palette.Window;
            personCaption.BackColor = palette.Button;
            personCaption.ForeColor = palette.Text;
            personHeader.Invalidate();
            personCaption.Invalidate();
        }

        /// <summary>Рисует сетку, полосы и временную раскладку общим механизмом главного календаря.</summary>
        private void PaintCalendar(object sender, PaintEventArgs e)
        {
            var palette = ThemeManager.PaletteFor(canvas);
            using (var bg = new SolidBrush(palette.Window)) e.Graphics.FillRectangle(bg, e.ClipRectangle);
            CalendarCanvas.DrawGrid(e.Graphics, e.ClipRectangle,
                lanes.Select(l => (l.Item2.Top, l.Item2.Height, l.Item2.Bottom >= logicalHeight)),
                dates.Select((d, i) => (i * Constants.COLUMN_WITH - Origin, d)), palette);
            var union = new Dictionary<long, Rectangle[]>();
            var obstacles = new List<Rectangle>();
            var displayed = dragBands ?? bands;
            int segments = 0;
            foreach (var pair in displayed)
            {
                var rectangles = Rectangles(pair.Value);
                if (rectangles.Length == 0) continue;
                for (int i = 0; i < rectangles.Length; i++) rectangles[i].Offset(-Origin, 0);
                obstacles.AddRange(rectangles);
                union[pair.Key] = rectangles;
                bool temporary = dragging && dragBands != null && BandChanged(pair.Key, pair.Value);
                CalendarCanvas.DrawBand(e.Graphics, e.ClipRectangle, pair.Value, Origin, 0, BrushFor, TaskFont,
                    !dragging && hovered == pair.Key, temporary, temporary && pair.Key > 0 && (pair.Key == pressed || IsProjected(pair.Key)),
                    !dragging && selected == pair.Key, palette, ref segments);
            }
            connections.Draw(e.Graphics, canvas, Links(), union, obstacles, filteredIds, (CalendarLinkMode)linkMode.SelectedIndex, selected);
            using (var pen = new Pen(ThemeVisuals.CalendarHeaderLineFor(palette)))
            {
                e.Graphics.DrawLine(pen, 0, 0, 0, canvas.Height - 1);
                e.Graphics.DrawLine(pen, canvas.Width - 1, 0, canvas.Width - 1, canvas.Height - 1);
                e.Graphics.DrawLine(pen, 0, canvas.Height - 1, canvas.Width - 1, canvas.Height - 1);
            }
        }

        /// <summary>Отличает пересчитанную дату или исполнителя от одного только изменения дорожки.</summary>
        private bool IsProjected(long id) => dragPlan != null && dragPlan.Any(row => row.Task.Id == id &&
            Plan.Any(old => old.Task.Id == id && (old.Start != row.Start || old.Finish != row.Finish || old.Task.Person != row.Task.Person)));

        /// <summary>Не подсвечивает неизменённые соседние полосы при перетаскивании.</summary>
        private bool BandChanged(long id, TaskButton band) => !bands.TryGetValue(id, out TaskButton before) ||
            before.Task.DateStart != band.Task.DateStart || before.Task.DateFinish != band.Task.DateFinish ||
            before.Task.PersonFamaly != band.Task.PersonFamaly || !before.CanvasPilotSegments.SequenceEqual(band.CanvasPilotSegments);

        /// <summary>Кисти переиспользуются во время частой перерисовки жеста.</summary>
        private Brush BrushFor(Color color)
        {
            int key = color.ToArgb();
            if (!brushes.TryGetValue(key, out SolidBrush brush)) brushes.Add(key, brush = new SolidBrush(color));
            return brush;
        }

        /// <summary>Повторяет шрифты главного календаря без выделения ресурса на каждую полосу.</summary>
        private Font TaskFont(Task task)
        {
            FontStyle style = ThemeVisuals.CalendarTaskFontStyle(task);
            if (!taskFonts.TryGetValue(style, out Font font))
                taskFonts.Add(style, font = new Font(Control.DefaultFont, style));
            return font;
        }

        /// <summary>Граф с полным набором ссылок, в том числе скрытых фильтром.</summary>
        private IEnumerable<CalendarLink> Links()
        {
            var source = dragPlan ?? Plan;
            var current = source.ToDictionary(r => r.Task.Id);
            foreach (var row in source)
                foreach (long id in row.Task.Previous.Where(current.ContainsKey))
                    yield return new CalendarLink { From = id, To = row.Task.Id, FromText = Describe(current[id]), ToText = Describe(row) };
            if (!showExisting.Checked) yield break;
            var old = existing.ToDictionary(t => t.Number);
            foreach (var t in existing)
                foreach (long parent in t.Predecessors.Where(old.ContainsKey))
                    yield return new CalendarLink { From = -parent, To = -t.Number,
                        FromText = Describe(old[parent]), ToText = Describe(t) };
        }
        /// <summary>Понятная диагностика скрытых концов связи.</summary>
        private static string Describe(TemplatePlanRow r) => r.Task.Name + " — " + r.ProjectPaths;
        /// <summary>Понятная диагностика существующей задачи.</summary>
        private static string Describe(Task t) => "№ " + t.Number + ". " + t.Name + " — " + TaskProjectPaths.Format(t.GetTreeProjects());
        /// <summary>Hit-test использует тот же порядок сегментов, что и главный календарь.</summary>
        private long Hit(Point p) => CalendarCanvas.Hit(bands.Values, p)?.Task.Number ?? 0;

        /// <summary>Один щелчок выбирает задачу; захват определяется общим механизмом.</summary>
        private void Press(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                selected = Hit(new Point(e.X + Origin, e.Y)); canvas.Invalidate(); return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (connections.Hint(e.Location) != null) return;
            scroll.Focus();
            down = Pointer(); selected = pressed = Hit(down); dragKey = null;
            grabMode = pressed > 0 ? CalendarCanvas.Grab(bands[pressed], down) : CalendarGrabMode.Move;
            if (pressed > 0) dragOffset = CalendarCanvas.DragOffset(bands[pressed], down);
            canvas.Invalidate();
        }

        /// <summary>Перенос и растягивание показываются до отпускания мыши, без изменения черновика.</summary>
        private void MovePointer(object sender, MouseEventArgs e)
        {
            Point point = Pointer();
            if (pressed > 0 && (Control.MouseButtons & MouseButtons.Left) != 0 &&
                (dragging || CalendarCanvas.DragStarted(down, point)))
            {
                if (!dragging) { dragging = true; canvas.Capture = true; }
                canvas.Cursor = grabMode == CalendarGrabMode.Move ? Cursors.SizeAll : Cursors.SizeWE;
                UpdateDrag(point); return;
            }
            long id = Hit(point);
            var hint = connections.Hint(e.Location) ?? (id != 0 && bands.TryGetValue(id, out TaskButton band) ?
                CalendarCanvas.TaskHint(band.Task, id > 0) + (id > 0 ? "\nПредшественники: " + string.Join(", ", Plan.Single(r => r.Task.Id == id).Task.Previous.Select(p => Plan.Single(r => r.Task.Id == p).Task.Name)) : "") : "");
            if (hints.GetToolTip(canvas) != hint) hints.SetToolTip(canvas, hint);
            if (hovered != id) { hovered = id; canvas.Invalidate(); }
            canvas.Cursor = id <= 0 ? Cursors.Default :
                CalendarCanvas.Grab(bands[id], point) == CalendarGrabMode.Move ? Cursors.Hand : Cursors.SizeWE;
        }

        /// <summary>Создаёт временную копию и перераспределяет пересекающиеся задачи по штатным приоритетам.</summary>
        private void UpdateDrag(Point point)
        {
            int laneIndex = grabMode == CalendarGrabMode.Move ? lanes.FindIndex(l => point.Y >= l.Item2.Top && point.Y < l.Item2.Bottom) : 0;
            Point key = new Point(point.X < 0 ? -1 : point.X / Constants.COLUMN_WITH, laneIndex);
            if (dragKey == key) return;
            dragKey = key; dragError = null;
            try
            {
                dragPlan = BuildDragPlan(point);
                dragBands = dragPlan == null ? null : BuildDragBands(dragPlan);
            }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
            {
                System.Diagnostics.Trace.TraceWarning("Предпросмотр жеста: " + ex.Message);
                dragError = ex.Message; dragPlan = null; dragBands = null;
            }
            canvas.Invalidate();
        }

        /// <summary>Расчёт жеста из исходного состояния, включая все зависимости шаблона.</summary>
        private List<TemplatePlanRow> BuildDragPlan(Point point)
        {
            if (pressed <= 0 || dates.Count == 0) return null;
            var candidate = Clone(Plan); var row = candidate.Single(r => r.Task.Id == pressed);
            int column = CalendarCanvas.EdgeColumn(point.X, dates.Count);
            if (grabMode == CalendarGrabMode.Move)
            {
                column = point.X / Constants.COLUMN_WITH - dragOffset;
                if (point.X < 0 || column < 0 || column >= dates.Count) return null;
                DateTime date = dates[column];
                var lane = lanes.FirstOrDefault(l => point.Y >= l.Item2.Top && point.Y < l.Item2.Bottom);
                if (lane == null) return null;
                if (row.Start != date)
                {
                    row.Start = date; row.Finish = TemplateSchedule.Shift(date, row.Task.Days - 1, settings);
                    if (draftOwner.project && row.Task.Mode != TaskDependencyMode.Soft) { row.Task.Previous.Clear(); row.Task.Placement = TemplatePlacement.Automatic; row.Task.Offset = 0; }
                }
                row.Task.Person = lane.Item1;
            }
            else
            {
                if (grabMode == CalendarGrabMode.ResizeStart) row.Start = dates[column] > row.Finish ? row.Finish : dates[column];
                else row.Finish = dates[column] < row.Start ? row.Start : dates[column];
                row.Task.Days = BatchTaskCreation.CountWorkingDays(row.Start, row.Finish, settings.Holidays);
            }
            if (!draftOwner.project)
            {
                var model = new ProjectTemplate { Direction = direction, Tasks = Plan.Select(r => r.Task.Copy()).ToList() };
                model.Tasks.Single(t => t.Id == pressed).Person = row.Task.Person;
                var resolved = TemplateSchedule.ResolveDateEdits(model, new[] { row }, anchor, direction, settings);
                var paths = Plan.ToDictionary(r => r.Task.Id, r => r.ProjectPaths);
                foreach (var item in resolved) item.ProjectPaths = paths[item.Task.Id];
                return resolved;
            }
            var original = Plan.Single(r => r.Task.Id == pressed);
            if (grabMode != CalendarGrabMode.Move)
                TemplateSchedule.ReflowDateEdits(candidate, new[] { pressed }, Plan, direction, anchor, settings);
            else if (original.Finish != row.Finish)
                TemplateSchedule.Cascade(candidate, pressed, settings);
            TemplateSchedule.CheckEditedDates(candidate, settings);
            return candidate;
        }

        /// <summary>Планирует временные полосы тем же ListTasks.AssingPlace и TaskButton, что штатный календарь.</summary>
        private Dictionary<long, TaskButton> BuildDragBands(List<TemplatePlanRow> candidate)
        {
            var visible = candidate.Where(r => VisibleProject(r.ProjectPaths)).Select(Model)
                .Concat(shown.Where(t => t.Number < 0).Select(CloneTask)).ToList();
            var result = new Dictionary<long, TaskButton>();
            foreach (var lane in lanes)
            {
                var tasks = new ListTasks();
                tasks.SetTasks(visible.Where(t => string.Equals(t.PersonFamaly, lane.Item1, StringComparison.OrdinalIgnoreCase)).ToList());
                tasks.AssingPlace();
                foreach (var t in tasks.Tasks)
                    result[t.Number] = new TaskButton(t, lane.Item2.Top + t.PlaceInSynchTask * Constants.ROW_HIGHT, rangeStart, rangeFinish, settings.Holidays);
            }
            return result;
        }

        /// <summary>Копирует существующую задачу для раскладки, не изменяя показанный снимок.</summary>
        private static Task CloneTask(Task t)
        {
            var copy = new Task(t.Status, t.Name, t.PersonFamaly, t.Number, t.TaskNumberAfter,
                t.DateStart, t.DateFinish, t.CountDays, t.CountWorkingDays, t.Color, t.Priority);
            copy.CopyMetadataFrom(t, true);
            return copy;
        }

        /// <summary>Отменяет временную раскладку при Escape или потере захвата.</summary>
        private void CancelDrag()
        {
            dragging = false; pressed = 0; dragPlan = null; dragBands = null; dragKey = null; dragError = null;
            if (canvas.Capture) canvas.Capture = false;
            canvas.Invalidate();
        }

        /// <summary>Подтверждает рассчитанный жест только при отпускании мыши.</summary>
        private void Release(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || pressed <= 0) { CancelDrag(); return; }
            if (!dragging && !CalendarCanvas.DragStarted(down, Pointer())) { pressed = 0; return; }
            long id = pressed;
            UpdateDrag(Pointer());
            var candidate = dragPlan; string error = dragError;
            CancelDrag();
            if (candidate == null) { if (!string.IsNullOrEmpty(error)) ThemedMessageBox.Show(this, error); return; }
            Safe(() =>
            {
                if (candidate.Any(r => r.HasDateError)) throw new InvalidDataException("Перемещение нарушает зависимость.");
                var row = candidate.Single(r => r.Task.Id == id);
                if (row.Task.Previous.Count != Plan.Single(r => r.Task.Id == id).Task.Previous.Count &&
                    ThemedMessageBox.Show(this, "При перемещении входящие связи снимаются. Продолжить?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                if (!draftOwner.project && row.Task.Placement != Plan.Single(r => r.Task.Id == id).Task.Placement &&
                    ThemedMessageBox.Show(this, "Для переноса потребуется явная привязка к заданной границе проекта. Применить?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                ApplyPlan(candidate);
            });
        }

        /// <summary>Создаёт задачу в независимом черновике и открывает штатный редактор одной строки.</summary>
        private void AddTask()
        {
            var candidate = Clone(Plan);
            var active = candidate.FirstOrDefault(r => r.Task.Id == selected);
            var task = TemplateSchedule.NewTask(candidate.Select(r => r.Task), active?.Task.Person ?? persons.FirstOrDefault());
            DateTime date = TemplateSchedule.Working(goDate.Value.Date, 1, settings);
            candidate.Add(new TemplatePlanRow { Task = task, Start = date, Finish = date,
                ProjectPaths = active?.ProjectPaths ?? draftOwner.defaultProject });
            candidate = PrepareNewRows(candidate);
            var result = draftOwner.EditPreviewRows(this, candidate, new[] { task.Id }, new List<Task>(), "Новая задача");
            persons = draftOwner.persons;
            if (result == null) return;
            ApplyPlan(result); selected = task.Id; canvas.Invalidate();
        }

        /// <summary>Дублирует выбранную черновую задачу по общему правилу таблицы.</summary>
        /// <param name="id">Устойчивый ID черновой задачи.</param>
        private void DuplicateTask(long id)
        {
            if (id <= 0) return;
            var candidate = Clone(Plan);
            var copy = TemplateSchedule.DuplicateRow(candidate, id);
            candidate = PrepareNewRows(candidate);
            ApplyPlan(candidate); selected = copy.Task.Id; canvas.Invalidate();
        }

        /// <summary>Пересчитывает добавленные строки в режиме шаблона, сохраняя изоляцию и пути проектов.</summary>
        /// <param name="candidate">Полный независимый черновик с добавленными строками.</param>
        private List<TemplatePlanRow> PrepareNewRows(List<TemplatePlanRow> candidate)
        {
            if (draftOwner.project)
            {
                TemplateSchedule.CheckEditedDates(candidate, settings);
                return candidate;
            }
            var paths = candidate.ToDictionary(r => r.Task.Id, r => r.ProjectPaths);
            var model = new ProjectTemplate { Direction = direction, Tasks = candidate.Select(r => r.Task.Copy()).ToList() };
            var result = TemplateSchedule.CalculateDraft(model, anchor, settings, direction, out DateTime ignored);
            foreach (var row in result) row.ProjectPaths = paths[row.Task.Id];
            return result;
        }

        /// <summary>Одна команда отмены на подтверждённое изменение таблицы или жеста.</summary>
        /// <param name="candidate">Проверенный независимый результат редактирования.</param>
        private void ApplyPlan(List<TemplatePlanRow> candidate)
        {
            if (candidate.Any(r => r.HasDateError))
                throw new InvalidDataException(candidate.SelectMany(r => new[] { r.StartError, r.FinishError }).First(e => e.Length != 0));
            var before = Plan; Plan = candidate;
            try { Rebuild(); }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex)) { Plan = before; Rebuild(); throw; }
            undo.Push(Clone(before));
        }

        /// <summary>Двойной щелчок открывает один ряд общей таблицы, без доступа к реальной записи.</summary>
        private void EditSelected(object sender, MouseEventArgs e)
        {
            long id = Hit(new Point(e.X + Origin, e.Y));
            if (id == 0 || dragging || e.Button != MouseButtons.Left) return;
            Safe(() =>
            {
                if (id > 0) EditRows(new[] { id }, new List<Task>(), "Редактирование задачи");
                else EditRows(Array.Empty<long>(), existing.Where(t => t.Number == -id).ToList(), "Существующая задача — просмотр");
            });
        }

        /// <summary>Редактирует выбранные строки общего графа и возвращает готовую копию.</summary>
        private void EditRows(long[] ids, List<Task> real, string caption)
        {
            var result = draftOwner.EditPreviewRows(this, Plan, ids, real, caption);
            persons = draftOwner.persons;
            if (result != null && ids.Length > 0) ApplyPlan(result);
        }
    }
}
