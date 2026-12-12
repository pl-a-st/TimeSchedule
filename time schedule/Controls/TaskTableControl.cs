using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общая таблица задач: фильтры, выбор, редактирование и отображение подготовленных изменений.</summary>
    internal abstract class SharedTaskTable<T> : UserControl where T : class
    {
        /// <summary>Штатная таблица, автоматически оформляемая общей темой.</summary>
        private readonly DataGridView grid = new DataGridView();
        /// <summary>Отложенное выравнивание внешних фильтров после завершения смены DisplayIndex.</summary>
        private bool orderLayoutPending;
        /// <summary>Логический индекс заголовка под правой кнопкой мыши.</summary>
        private int headerContextColumn = -1;
        /// <summary>Синхронизируемая со столбцами строка поиска.</summary>
        private readonly Panel search = new Panel();
        /// <summary>Счётчик независимо от фильтров.</summary>
        private readonly Label count = new Label();
        /// <summary>Надписи поля поиска соответствуют индексам столбцов.</summary>
        private readonly List<TextBox> searches = new List<TextBox>();
        /// <summary>Независимые контейнеры фильтров, сохраняющие внутреннюю геометрию после оформления темы.</summary>
        private readonly List<Panel> slots = new List<Panel>();
        /// <summary>Активные точные даты; отсутствие ключа означает отключённый поиск.</summary>
        private readonly Dictionary<int, DateTime> dateSearches = new Dictionary<int, DateTime>();
        /// <summary>Компактные кнопки открытия штатного редактора точной даты.</summary>
        private readonly Dictionary<int, Button> dateButtons = new Dictionary<int, Button>();
        /// <summary>Подсказки и активность фильтров.</summary>
        private readonly ToolTip hints = new ToolTip();
        /// <summary>Тематическая справка для столбцов с явным значком информации.</summary>
        private readonly ToolTip headerHelp;
        /// <summary>Столбец текущей справки, чтобы не открывать её при каждом движении мыши.</summary>
        private int helpColumn = -1;
        /// <summary>Отложенный показ после остановки мыши на заголовке.</summary>
        private readonly System.Windows.Forms.Timer headerHelpTimer;
        /// <summary>Защита восстановления пользовательской геометрии от повторной записи.</summary>
        private bool layoutLoaded, layoutDirty;
        /// <summary>Подгонка по содержимому уже выполнена для первого набора задач данной формы.</summary>
        private bool initialWidthsFitted;
        /// <summary>Описание данных и поведения столбцов, без связи с моделью задач.</summary>
        private readonly TableColumn<T>[] columns;
        /// <summary>Отдельное имя конфигурации новых потребителей.</summary>
        private readonly string layoutKey;
        /// <summary>Чтение и запись отметки строки.</summary>
        private readonly Func<T, bool> isChecked;
        private readonly Action<T, bool> setChecked;
        /// <summary>Индекс проектного фильтра; -1 при его отсутствии.</summary>
        private int ProjectColumn => Array.FindIndex(columns, c => c.Project) < 0 ? -1 : 1 + Array.FindIndex(columns, c => c.Project);
        /// <summary>Логический индекс сохраняемой ширины наименования.</summary>
        private int NameColumn => 1 + Array.FindIndex(columns, c => c.NameWidth);
        /// <summary>Признак многострочного заголовка.</summary>
        private bool Wrapped(int index) => index > 0 && index <= columns.Length && columns[index - 1].Wrap;
        /// <summary>Тип фильтра по индексу изображения.</summary>
        private TaskFilterKind Kind(int index) => index == 0 ? TaskFilterKind.Text : columns[index - 1].Kind;
        /// <summary>Ограничение автоширины, чтобы длинная ветвь проекта или текст проверки не заняли всю таблицу.</summary>
        private const int MaximumInitialWidth = 420;
        /// <summary>Минимальный технологический запас ширины при масштабе 100%.</summary>
        private const int FilterWidthReserve = 1;
        /// <summary>Ширина отдельной области сортировки заголовка; не захватывает кромку изменения ширины.</summary>
        private const int SortButtonWidth = 16, SortEdge = 4;
        /// <summary>Высота отдельной области сортировки под текстом узкого многострочного заголовка.</summary>
        private const int WrappedSortHeight = 12;
        /// <summary>Вертикальный отступ надписи заголовка от рамки и пиктограммы.</summary>
        private const int HeaderTextInsetY = 2;
        /// <summary>Одинаковые параметры измерения и отрисовки многострочного заголовка без сокращения текста.</summary>
        private const TextFormatFlags WrappedHeaderFlags = TextFormatFlags.Left | TextFormatFlags.NoPrefix |
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;
        /// <summary>Логический индекс заголовка, на пиктограмме которого начато нажатие мышью.</summary>
        private int sortPressed = -1;
        /// <summary>Кнопки выбора значений для каждого столбца.</summary>
        private readonly List<Button> filterButtons = new List<Button>();
        /// <summary>Дополнительные критерии столбцов, включая диапазоны.</summary>
        private readonly Dictionary<int, TaskColumnCriterion> filters = new Dictionary<int, TaskColumnCriterion>();
        /// <summary>Снимок общего дерева открытого хранилища; фильтр работает на его отдельной копии.</summary>
        internal TreeProjects ProjectTree { get; set; }
        /// <summary>Критерий проектов на основе отмеченных ветвей, отдельно от текстового поиска.</summary>
        private TaskProjectPaths.FilterCriterion projectFilter;
        /// <summary>Полный независимый набор строк, включая скрытые.</summary>
        internal List<T> Items { get; private set; } = new List<T>();
        /// <summary>Режим импорта: флажок управляет участием, номер редактируется.</summary>
        internal bool ImportMode { get; private set; }
        /// <summary>Внешние фильтры формы списка.</summary>
        internal Func<T, bool> ExternalFilter;
        /// <summary>Изменение черновика: строка, поле (-1 для флажка), предыдущее значение.</summary>
        internal event Action<T, int, string> Edited;
        /// <summary>Окончательное закрытие таблицы; исключает отложенные события после освобождения.</summary>
        private bool closing;
        /// <summary>Таблица больше не принимает отложенные обновления.</summary>
        internal bool IsClosing => closing;
        /// <summary>Поток создания таблицы для диагностики жизненного цикла.</summary>
        private readonly int ownerThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
        /// <summary>Изменение активной строки списка.</summary>
        internal event EventHandler CurrentChanged;
        /// <summary>Изменена видимость после применения всех критериев, включая поиск формы.</summary>
        internal event EventHandler FiltersApplied;
        /// <summary>Не допускает обработки собственных изменений таблицы.</summary>
        private bool rendering;
        /// <summary>Разрешены ли изменения данных (флажки выбора доступны и читателю списка).</summary>
        private bool canEdit;
        /// <summary>Текущая строка, отдельно от выбранных флажками.</summary>
        internal T Current => grid.CurrentRow != null && grid.CurrentRow.Visible ? grid.CurrentRow.Tag as T : null;
        /// <summary>Все видимые строки (включая невыбранные).</summary>
        internal IEnumerable<T> VisibleItems => grid.Rows.Cast<DataGridViewRow>()
            .Where(r => r.Visible).Select(r => (T)r.Tag);
        /// <summary>Выбранные флажками строки, включая скрытые.</summary>
        internal IEnumerable<T> CheckedItems => Items.Where(r => isChecked(r));
        /// <summary>Есть хотя бы один установленный критерий поиска или фильтрации столбцов.</summary>
        internal bool IsSorted => grid.SortedColumn != null && grid.SortOrder != SortOrder.None;
        /// <summary>Есть хотя бы один установленный критерий.</summary>
        internal bool HasActiveFilters => filters.Count > 0 || dateSearches.Count > 0 || projectFilter != null ||
            searches.Any(t => t != null && t.TextLength > 0);
        /// <summary>Отмеченные строки, не скрытые фильтрами; порядок соответствует исходному набору.</summary>
        internal IEnumerable<T> CheckedVisibleItems
        {
            get
            {
                var visible = new HashSet<T>(VisibleItems);
                return Items.Where(r => isChecked(r) && visible.Contains(r));
            }
        }
        /// <summary>Выбранные мышью строки для общего редактирования импорта.</summary>
        internal IEnumerable<T> Highlighted => grid.SelectedRows.Cast<DataGridViewRow>()
            .Select(r => (T)r.Tag).Where(r => r != null);
        /// <summary>Создаёт общую таблицу согласно независимой схеме столбцов.</summary>
        protected SharedTaskTable(TableColumn<T>[] columns, Func<T, bool> isChecked, Action<T, bool> setChecked, string layoutKey = null)
        {
            this.columns = columns; this.isChecked = isChecked; this.setChecked = setChecked; this.layoutKey = layoutKey;
            search.Dock = DockStyle.Top; search.Height = 32;
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 30 };
            var reset = new Button { Text = "Сбросить фильтры", Dock = DockStyle.Right, Width = 145 };
            var select = new Button { Text = "Выбрать видимые", Dock = DockStyle.Right, Width = 145 };
            var clear = new Button { Text = "Снять видимые", Dock = DockStyle.Right, Width = 120 };
            count.Dock = DockStyle.Fill; count.TextAlign = ContentAlignment.MiddleLeft;
            footer.Controls.AddRange(new Control[] { count, clear, select, reset });
            grid.Dock = DockStyle.Fill; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false; grid.RowTemplate.Height = 27; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = true; grid.AllowUserToOrderColumns = true;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "selected", HeaderText = "✓", Width = 54, MinimumWidth = 44 });
            foreach (var column in columns)
            {
                var cell = new DataGridViewTextBoxColumn { Name = column.Key, HeaderText = column.HelpMarker ? "ⓘ " + column.Title : column.Title,
                    Width = column.Width, MinimumWidth = column.Minimum, ReadOnly = true,
                    SortMode = DataGridViewColumnSortMode.Programmatic };
                if (column.Wrap) cell.HeaderCell.Style.WrapMode = DataGridViewTriState.True;
                grid.Columns.Add(cell);
            }
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (column.SortMode == DataGridViewColumnSortMode.NotSortable) continue;
                column.SortMode = DataGridViewColumnSortMode.Programmatic;
                column.HeaderCell.ToolTipText = column.Index > 0 && columns[column.Index - 1].HelpMarker ? "" : (column.Index > 0 ? columns[column.Index - 1].Hint ?? column.HeaderText : column.HeaderText) + " — сортировка по треугольнику";
            }
            if (columns.Any(c => c.HelpMarker))
            {
                headerHelp = new ToolTip { ShowAlways = true };
                headerHelpTimer = new System.Windows.Forms.Timer { Interval = 350 };
                headerHelpTimer.Tick += (sender, args) => ShowHeaderHelpNow();
                grid.MouseClick += (sender, args) =>
                {
                    if (args.Button == MouseButtons.Left && HeaderHelpIndex(args.Location) > 0)
                    { ShowHeaderHelp(sender, args); ShowHeaderHelpNow(); }
                };
                grid.MouseMove += ShowHeaderHelp;
                grid.MouseLeave += (sender, args) => HideHeaderHelp();
                grid.MouseDown += (sender, args) => HideHeaderHelp();
                grid.Scroll += (sender, args) => HideHeaderHelp();
                grid.ColumnWidthChanged += (sender, args) => HideHeaderHelp();
                grid.ColumnDisplayIndexChanged += (sender, args) => HideHeaderHelp();
            }
            Controls.Add(grid); Controls.Add(search); Controls.Add(footer);
            AddSearches();
            grid.Scroll += (s, e) => LayoutSearches();
            grid.ColumnWidthChanged += (s, e) =>
            {
                if (Wrapped(e.Column.Index)) UpdateHeaderHeight();
                ColumnLayoutChanged();
            };
            grid.FontChanged += (s, e) => UpdateHeaderHeight();
            grid.ColumnDisplayIndexChanged += (s, e) => ColumnOrderChanged();
            grid.Resize += (s, e) => LayoutSearches();
            grid.Layout += (s, e) => LayoutSearches();
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += CheckChanged;
            grid.CellMouseDown += HeaderMouseDown;
            grid.CellMouseClick += HeaderMouseClick;
            grid.CellMouseDoubleClick += CellMouseDoubleClick;
            grid.KeyDown += (s, e) =>
            {
                if ((e.KeyCode == Keys.F2 || e.KeyCode == Keys.Enter) && grid.CurrentCell != null && grid.CurrentCell.ColumnIndex > 0)
                {
                    e.Handled = e.SuppressKeyPress = true;
                    EditCell(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex);
                }
            };
            grid.SelectionChanged += (s, e) => { if (!rendering) CurrentChanged?.Invoke(this, EventArgs.Empty); };
            grid.CellPainting += PaintChange;
            var context = new ContextMenuStrip();
            var apply = new ToolStripMenuItem("Значение текущей ячейки — выбранным задачам");
            apply.Click += (s, e) => CopyCurrentValue();
            var edit = new ToolStripMenuItem("Редактировать ячейку (F2)");
            edit.Click += (s, e) => { if (grid.CurrentCell != null) EditCell(grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex); };
            context.Items.Add(edit); context.Items.Add(apply);
            var left = new ToolStripMenuItem("Переместить столбец влево");
            var right = new ToolStripMenuItem("Переместить столбец вправо");
            left.Click += (s, e) => MoveHeader((int)left.Tag, -1);
            right.Click += (s, e) => MoveHeader((int)right.Tag, 1);
            context.Items.Add(left); context.Items.Add(right);
            context.Opening += (s, e) =>
            {
                bool header = headerContextColumn >= 0;
                edit.Visible = apply.Visible = !header;
                left.Visible = right.Visible = header;
                left.Tag = right.Tag = headerContextColumn;
                left.Enabled = header && HeaderNeighbor(headerContextColumn, -1) != null;
                right.Enabled = header && HeaderNeighbor(headerContextColumn, 1) != null;
            };
            context.Closed += (s, e) => headerContextColumn = -1;

            context.Opening += (s, e) => edit.Enabled = grid.CurrentCell != null && CanEditField(grid.CurrentCell.ColumnIndex);
            context.Opening += (s, e) => { apply.Enabled = canEdit && grid.CurrentCell != null &&
                grid.CurrentCell.ColumnIndex >= 2 && CanEditField(grid.CurrentCell.ColumnIndex); };
            grid.ContextMenuStrip = context;
            Disposed += (s, e) => { context.Dispose(); hints.Dispose(); headerHelpTimer?.Dispose(); headerHelp?.Dispose(); };
            grid.SortCompare += Compare;
            reset.Click += (s, e) => ResetFilters();
            select.Click += (s, e) => SetChecked(VisibleItems.ToArray(), true);
            clear.Click += (s, e) => SetChecked(VisibleItems.ToArray(), false);
            Configure(false, false);
            UpdateHeaderHeight();
        }

        /// <summary>Находит ближайший видимый сосед заголовка по пользовательскому порядку, не по индексу поля.</summary>
        /// <param name="columnIndex">Логический индекс перемещаемого поля.</param>
        /// <param name="direction">-1 влево, +1 вправо.</param>
        private DataGridViewColumn HeaderNeighbor(int columnIndex, int direction)
        {
            if (columnIndex < 0 || columnIndex >= grid.Columns.Count) return null;
            int index = grid.Columns[columnIndex].DisplayIndex;
            return direction < 0
                ? grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.DisplayIndex < index).OrderByDescending(c => c.DisplayIndex).FirstOrDefault()
                : grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.DisplayIndex > index).OrderBy(c => c.DisplayIndex).FirstOrDefault();
        }

        /// <summary>Альтернативная команда перемещения того же штатного столбца без изменения логических индексов.</summary>
        /// <param name="columnIndex">Логический индекс поля в открытом меню.</param>
        /// <param name="direction">Направление к ближайшему видимому столбцу.</param>
        private void MoveHeader(int columnIndex, int direction)
        {
            var neighbor = HeaderNeighbor(columnIndex, direction);
            if (neighbor != null && grid.AllowUserToOrderColumns)
                grid.Columns[columnIndex].DisplayIndex = neighbor.DisplayIndex;
        }

        /// <summary>Подключает общий оформитель подсказок вложенного контрола только в приложении.</summary>
        /// <param name="e">Данные создания HWND.</param>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (ThemeBasicControls.IsPilot(this)) ThemeToolTips.ApplyComponent(hints, this);
        }

        /// <summary>Настраивает права, режим и доступность специальных столбцов.</summary>
        /// <param name="import">Режим включения строк в пакет; иначе выбор задач.</param>
        /// <param name="editable">Право редактирования полей.</param>
        internal void Configure(bool import, bool editable)
        {
            ImportMode = import; canEdit = editable;
            grid.Columns[0].HeaderText = import ? "Вкл." : "Выбор";
            if (grid.Columns.Contains("source")) grid.Columns["source"].Visible = import;
            LayoutSearches();
            for (int i = 1; i <= columns.Length; i++)
                grid.Columns[i].ReadOnly = true;
        }

        /// <summary>Создаёт независимую ячейку фильтра для каждого логического столбца.</summary>
        private void AddSearches()
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                int index = column.Index;
                var slot = new Panel { Width = column.Width, Height = search.Height };
                var button = new Button { Text = "▾", Padding = Padding.Empty, Size = new Size(24, 25),
                    Location = new Point(slot.Width - 25, 3), Anchor = AnchorStyles.Top | AnchorStyles.Right };
                button.Click += (s, e) => ShowColumnFilter(index);
                hints.SetToolTip(button, "Фильтр: " + column.HeaderText);
                TextBox box = null;
                if (Kind(index) == TaskFilterKind.Date)
                {
                    var date = new Button { Text = "Дата", Padding = Padding.Empty, AutoEllipsis = true,
                        Location = new Point(1, 3), Size = new Size(slot.Width - 28, 25),
                        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
                    dateButtons.Add(index, date);
                    date.Click += (s, e) => ShowExactDate(index);
                    hints.SetToolTip(date, "Поиск по точной дате: " + column.HeaderText);
                    slot.Controls.Add(date);
                }
                else if (index != 0)
                {
                    box = new TextBox { BorderStyle = BorderStyle.FixedSingle, AutoSize = false, Location = new Point(1, 3),
                        Size = new Size(Math.Max(1, slot.Width - 28), 25), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
                    box.TextChanged += (s, e) => { if (!rendering) ApplyFilters(); };
                    slot.Controls.Add(box);
                }
                searches.Add(box); filterButtons.Add(button); slots.Add(slot);
                slot.Controls.Add(button); search.Controls.Add(slot);
            }
        }

        /// <summary>Синхронизирует внешние контейнеры после окончательной установки области просмотра, сохраняя рамки темы.</summary>
        private void LayoutSearches()
        {
            if (closing || rendering || orderLayoutPending || IsDisposed || Disposing || grid.IsDisposed || slots.Count != grid.Columns.Count) return;
            search.SuspendLayout();
            try
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    Rectangle full = grid.GetColumnDisplayRectangle(i, false);
                    Rectangle visible = grid.GetColumnDisplayRectangle(i, true);
                    slots[i].Visible = grid.Columns[i].Visible && visible.Width > 0 && full.Width == visible.Width && full.X == visible.X;
                    if (slots[i].Visible)
                    {
                        slots[i].SetBounds(full.X, 0, full.Width, search.Height);
                        if (dateButtons.ContainsKey(i)) UpdateDateButton(i);
                    }
                }
            }
            finally { search.ResumeLayout(); }
        }

        /// <summary>Отмечает перестановку немедленно, а фильтры выравнивает после завершения нативной операции DataGridView.</summary>
        private void ColumnOrderChanged()
        {
            if (layoutLoaded && !rendering) layoutDirty = true;
            if (closing || grid.IsDisposed || !grid.IsHandleCreated) return;
            if (orderLayoutPending) return;
            orderLayoutPending = true;
            grid.BeginInvoke(new Action(() =>
            {
                orderLayoutPending = false;
                LayoutSearches();
            }));
        }

        /// <summary>Обновляет геометрию и отмечает пользовательское изменение порядка либо ширины столбцов.</summary>
        private void ColumnLayoutChanged()
        {
            if (layoutLoaded && !rendering) layoutDirty = true;
            LayoutSearches();
        }

        /// <summary>Восстанавливает независимую конфигурацию списка или импорта при первом показе.</summary>
        /// <param name="e">Данные события загрузки.</param>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!layoutLoaded)
            {
                ReadLayout();
                layoutLoaded = true; layoutDirty = false;
            }
            UpdateHeaderHeight();
            LayoutSearches();
        }

        /// <summary>Подбирает начальный размер окна по восстановленной раскладке столбцов и строк, не выходя за рабочую область экрана.</summary>
        /// <param name="owner">Форма, содержащая таблицу.</param>
        internal void FitInitialWindow(Form owner)
        {
            if (owner.WindowState != FormWindowState.Normal) return;
            var area = Screen.FromControl(owner).WorkingArea;
            int height = grid.Rows.GetRowsHeight(DataGridViewElementStates.Visible) + grid.ColumnHeadersHeight +
                SystemInformation.HorizontalScrollBarHeight + GridBorderWidth();
            int desiredHeight = Math.Max(owner.Height, height + Math.Max(0, owner.Height - grid.ClientSize.Height));
            Point center = new Point(owner.Left + owner.Width / 2, owner.Top + owner.Height / 2);
            owner.Height = Math.Min(area.Height, desiredHeight);
            int reserve = Math.Min(2, Math.Max(FilterWidthReserve, (int)Math.Ceiling(FilterWidthReserve * grid.DeviceDpi / 96.0)));
            for (int pass = 0; pass < 2; pass++)
            {
                owner.PerformLayout();
                int desiredWidth = owner.Width - grid.ClientSize.Width + RequiredGridWidth() + reserve;
                owner.Width = Math.Min(area.Width, Math.Max(owner.MinimumSize.Width, desiredWidth));
            }
            owner.PerformLayout();
            FitTrailingColumn(reserve);
            EnsureTrailingFilter(owner, area.Width, reserve);
            LayoutSearches();
            owner.Location = new Point(Math.Max(area.Left, Math.Min(center.X - owner.Width / 2, area.Right - owner.Width)),
                Math.Max(area.Top, Math.Min(center.Y - owner.Height / 2, area.Bottom - owner.Height)));
        }

        /// <summary>Ширина обеих внутренних границ грида согласно его фактическому оформлению.</summary>
        private int GridBorderWidth() => grid.BorderStyle == BorderStyle.None ? 0 :
            2 * (grid.BorderStyle == BorderStyle.Fixed3D ? SystemInformation.Border3DSize.Width : SystemInformation.BorderSize.Width);

        /// <summary>Ширина таблицы с видимой полосой прокрутки, без резервирования места для отсутствующей полосы.</summary>
        private int RequiredGridWidth() => grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) + GridBorderWidth() +
            (grid.Controls.OfType<VScrollBar>().FirstOrDefault(b => b.Visible)?.Width ?? 0);

        /// <summary>При минимальной ширине окна заполняет лишнее место последним столбцом, сохраняя запас для фильтра.</summary>
        /// <param name="reserve">Ширина свободной области после крайнего столбца с учётом DPI.</param>
        private void FitTrailingColumn(int reserve)
        {
            int extra = grid.ClientSize.Width - RequiredGridWidth() - reserve;
            var last = LastVisibleColumn();
            if (extra <= 0 || last == null) return;
            bool previous = rendering; rendering = true;
            try { last.Width += extra; }
            finally { rendering = previous; }
            LayoutSearches();
        }

        /// <summary>Крайний отображаемый столбец с учётом пользовательской перестановки.</summary>
        private DataGridViewColumn LastVisibleColumn() => grid.Columns.Cast<DataGridViewColumn>()
            .Where(c => c.Visible).OrderByDescending(c => c.DisplayIndex).FirstOrDefault();

        /// <summary>Уточняет начальную ширину по фактической обрезке крайнего столбца, не поглощая поправку повторным расширением столбца.</summary>
        /// <param name="owner">Форма, содержащая таблицу.</param>
        /// <param name="maximumWidth">Ширина рабочей области экрана.</param>
        /// <param name="reserve">Минимальный запас после восстановления видимости.</param>
        private void EnsureTrailingFilter(Form owner, int maximumWidth, int reserve)
        {
            var last = LastVisibleColumn();
            if (last == null || owner.Width >= maximumWidth) return;
            int scrollOffset = grid.HorizontalScrollingOffset;
            grid.HorizontalScrollingOffset = 0;
            for (int pass = 0; pass <= 3; pass++)
            {
                owner.PerformLayout();
                grid.PerformLayout();
                Rectangle full = grid.GetColumnDisplayRectangle(last.Index, false);
                Rectangle visible = grid.GetColumnDisplayRectangle(last.Index, true);
                if (visible.Width > 0 && full.Width == visible.Width && full.X == visible.X) return;
                if (pass == 3 || owner.Width >= maximumWidth) break;
                int missing = Math.Max(1, (full.Width > 0 ? full.Width : last.Width) - visible.Width);
                int width = owner.Width;
                owner.Width = width + Math.Min(missing + reserve, maximumWidth - width);
                if (owner.Width <= width) break;
            }
            if (scrollOffset > 0) grid.HorizontalScrollingOffset = scrollOffset;
        }

        /// <summary>Путь конфигурации текущего пользователя, отдельно для каждой формы.</summary>
        private string LayoutPath() => Dals.TakeUserPath(layoutKey ?? (ImportMode ? "TaskTable.import.layout.txt" : "TaskTable.list.layout.txt"));

        /// <summary>Восстанавливает порядок известных столбцов и ширину наименования; остальные ширины вычисляются по данным.</summary>
        private void ReadLayout()
        {
            try
            {
                string file = LayoutPath();
                if (!File.Exists(file)) return;
                int index = 0;
                var seen = new HashSet<string>();
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    string[] parts = line.Split('|');
                    int width;
                    if (parts.Length != 2 || !grid.Columns.Contains(parts[0]) || !seen.Add(parts[0])) continue;
                    var column = grid.Columns[parts[0]];
                    column.DisplayIndex = index++;
                    if ((layoutKey != null || column.Index == NameColumn) && int.TryParse(parts[1], out width) &&
                        width >= column.MinimumWidth && width <= 2000) column.Width = width;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
            { Trace.TraceWarning("Настройки столбцов: " + ex); }
        }

        /// <summary>Сохраняет только геометрию интерфейса, без изменения данных задач.</summary>
        /// <param name="disposing">Освобождаются управляемые ресурсы.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && grid != null && grid.IsHandleCreated && grid.InvokeRequired)
            { grid.Invoke(new Action(() => Dispose(true))); return; }
            if (disposing && layoutLoaded && layoutDirty)
            {
                try
                {
                    var lines = grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex)
                        .Select(c => c.Name + "|" + c.Width.ToString(CultureInfo.InvariantCulture));
                    File.WriteAllText(LayoutPath(), string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(true));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
                { Trace.TraceWarning("Сохранение столбцов: " + ex); }
                layoutDirty = false;
            }
            if (disposing && grid != null && !closing && !grid.IsDisposed) PrepareToClose();
            base.Dispose(disposing);
        }

        /// <summary>Открывает независимый поиск по точной дате, не меняя фильтр диапазона или значений.</summary>
        /// <param name="index">Логический индекс столбца даты.</param>
        private void ShowExactDate(int index)
        {
            FinishEdit();
            DateTime date;
            DateTime? previous = dateSearches.TryGetValue(index, out date) ? (DateTime?)date : null;
            using (var dialog = new TaskExactDateSearch(grid.Columns[index].HeaderText, previous))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (dialog.SelectedDate.HasValue) dateSearches[index] = dialog.SelectedDate.Value;
                else dateSearches.Remove(index);
                ApplyFilters();
            }
        }

        /// <summary>Показывает отбор по значениям, восстанавливая диапазон и отметки.</summary>
        /// <param name="index">Логический индекс столбца, независимо от его позиции.</param>
        private void ShowColumnFilter(int index)
        {
            grid.EndEdit();
            var values = Items.Select(r => CellText(r, index)).Distinct().ToArray();
            if (index == ProjectColumn) { ShowProjectFilter(values); return; }
            TaskColumnCriterion old;
            filters.TryGetValue(index, out old);
            var kind = Kind(index);
            using (var dialog = new TaskColumnFilter(grid.Columns[index].HeaderText, values, old, kind))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (dialog.Filter == null) filters.Remove(index); else filters[index] = dialog.Filter;
                ApplyFilters();
            }
        }

        /// <summary>Применяет выбранное поддерево как независимый критерий, не меняя задачи или справочник.</summary>
        /// <param name="values">Все подготовленные значения столбца проектов.</param>
        private void ShowProjectFilter(string[] values)
        {
            TaskProjectPaths.FilterCriterion selected;
            try
            {
                if (!TaskProjectPaths.ChooseFilter(FindForm(), ProjectTree, values, projectFilter, out selected)) return;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException || ex is InvalidOperationException)
            {
                Trace.TraceWarning("Фильтр проектов: " + ex);
                if (!closing && !IsDisposed && !Disposing)
                    ThemedMessageBox.Show(FindForm(), "Не удалось открыть фильтр проектов: " + ex.Message);
                return;
            }
            if (closing || IsDisposed || Disposing) return;
            projectFilter = selected;
            ApplyFilters();
        }

        /// <summary>Возвращает отображаемое значение, а не зачёркнутый текст.</summary>
        private string CellText(T row, int index) => index == 0 ? (isChecked(row) ? "Да" : "Нет") :
            columns[index - 1].Value(row) ?? "";

        /// <summary>Устанавливает модель таблицы без публикации и без потери отображаемых фильтров.</summary>
        /// <param name="rows">Независимые черновики отображаемого набора.</param>
        internal void SetItems(IEnumerable<T> rows)
        {
            if (closing || IsDisposed || Disposing) return;
            Items = rows.ToList(); rendering = true;
            try
            {
                grid.Rows.Clear();
                foreach (var row in Items)
                {
                    int index = grid.Rows.Add();
                    grid.Rows[index].Tag = row;
                }
                FillCells();
                if (!ImportMode) FitInitialColumns();
            }
            finally { rendering = false; }
            ApplyFilters();
        }

        /// <summary>Обновляет независимые адаптеры строк с устойчивыми ключами, сохраняя сортировку и область просмотра.</summary>
        internal void ReplaceItems(IEnumerable<T> rows, Func<T, long> identity)
        {
            long? current = Current == null ? (long?)null : identity(Current);
            int column = grid.CurrentCell?.ColumnIndex ?? 0;
            int horizontal = grid.HorizontalScrollingOffset, top = grid.FirstDisplayedScrollingRowIndex;
            int leftColumn = grid.FirstDisplayedScrollingColumnIndex;
            int sorted = grid.SortedColumn?.Index ?? -1;
            SortOrder order = grid.SortOrder;
            SetItems(rows);
            if (sorted >= 0 && order != SortOrder.None)
                grid.Sort(grid.Columns[sorted], order == SortOrder.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending);
            if (current.HasValue)
            {
                var row = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Visible && identity((T)r.Tag) == current.Value);
                if (row != null && grid.Columns[column].Visible) grid.CurrentCell = row.Cells[column];
            }
            RestoreFilteredView(horizontal, top, leftColumn);
            LayoutSearches();
        }

        /// <summary>Удаляет заданные черновики без замены всей таблицы, сохраняя порядок, фильтры и оставшиеся отметки.</summary>
        /// <param name="rows">Точный набор строк, подтверждённый владельцем формы.</param>
        internal void RemoveItems(ISet<T> rows)
        {
            if (closing || IsDisposed || Disposing || rows.Count == 0) return;
            rendering = true;
            try
            {
                for (int i = grid.Rows.Count - 1; i >= 0; i--)
                    if (rows.Contains((T)grid.Rows[i].Tag)) grid.Rows.RemoveAt(i);
                Items.RemoveAll(rows.Contains);
            }
            finally { rendering = false; }
            ApplyFilters();
        }

        /// <summary>Завершает редактирование перед проверкой и подтверждением.</summary>
        internal void FinishEdit() { if (!closing && !grid.IsDisposed) grid.EndEdit(); }

        /// <summary>Перерисовывает проверенные значения, сохраняя активную строку и флажки.</summary>
        internal void RefreshItems()
        {
            if (closing || IsDisposed || Disposing) return;
            rendering = true;
            try
            {
                FillCells();
                FitInitialColumns();
            }
            finally { rendering = false; }
            ApplyFilters(); grid.Invalidate();
        }

        /// <summary>Заполняет значения редакторов из черновика; вычисленные значения рисуются отдельно.</summary>
        private void FillCells()
        {
            foreach (DataGridViewRow visual in grid.Rows)
            {
                var row = (T)visual.Tag;
                visual.Cells[0].Value = isChecked(row);
                for (int i = 0; i < columns.Length; i++)
                {
                    if (grid.IsCurrentCellInEditMode && visual.Cells[i + 1] == grid.CurrentCell) continue;
                    var column = columns[i];
                    string before = column.Before(row), after = CellText(row, i + 1);
                    visual.Cells[i + 1].Value = after;
                    visual.Cells[i + 1].ToolTipText = column.Error(row) || column.Information(row) ? column.Diagnostic(row) :
                        column.Calculated(row) ? "Рассчитано: " + after :
                        !string.IsNullOrEmpty(before) && before != after ? before + " → " + after :
                        (column.Hint == null || column.HelpMarker ? after : after + "\r\n" + column.Hint);
                }
                visual.Height = columns.Any(c => !string.IsNullOrEmpty(c.Before(row)) && c.Before(row) != c.Value(row)) ? 43 : 27;
            }
        }

        /// <summary>Один раз подбирает ширины штатного списка; независимые схемы используют заданные размеры и сохранённую раскладку.</summary>
        private void FitInitialColumns()
        {
            if (initialWidthsFitted || Items.Count == 0 || layoutKey != null) return;
            using (var graphics = grid.CreateGraphics())
            {
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    if (!column.Visible || column.Index == NameColumn) continue;
                    column.Width = PreferredInitialWidth(column, graphics);
                }
            }
            initialWidthsFitted = true;
            UpdateHeaderHeight();
        }

        /// <summary>Измеряет заголовок и прежние/подготовленные значения, включая цветовой образец.</summary>
        /// <param name="column">Измеряемый логический столбец.</param>
        /// <param name="graphics">Общий контекст измерения с реальным DPI таблицы.</param>
        /// <returns>Ограниченная ширина в пикселях.</returns>
        private int PreferredInitialWidth(DataGridViewColumn column, Graphics graphics)
        {
            int index = column.Index;
            Font headerFont = column.HeaderCell.InheritedStyle.Font ?? grid.Font;
            Font cellFont = column.InheritedStyle.Font ?? grid.Font;
            int limit = Kind(index) == TaskFilterKind.Date ? 180 : ImportMode && grid.Columns[index].Name == "error" ? 320 : MaximumInitialWidth;
            int width = Wrapped(index) ? column.MinimumWidth : MeasureTextWidth(graphics, column.HeaderText, headerFont) +
                (column.SortMode == DataGridViewColumnSortMode.NotSortable ? 12 : 26);
            if (index == 0) return Math.Max(column.MinimumWidth, width);
            int extra = Kind(index) == TaskFilterKind.Color ? 28 : 10;
            var measured = new HashSet<string>();
            foreach (var row in Items)
            {
                string value = CellText(row, index);
                if (!string.IsNullOrEmpty(value) && measured.Add(value))
                    width = Math.Max(width, MeasureTextWidth(graphics, value, cellFont) + extra);
                if (index <= columns.Length)
                {
                    string old = columns[index - 1].Before(row);
                    if (!string.IsNullOrEmpty(old) && measured.Add(old))
                        width = Math.Max(width, MeasureTextWidth(graphics, old, cellFont) + extra);
                }
                if (width >= limit) break;
            }
            return Math.Max(column.MinimumWidth, Math.Min(limit, width));
        }

        /// <summary>Измеряет одну строку в том же режиме, в котором таблица рисует значения.</summary>
        /// <param name="graphics">Контекст измерения.</param>
        /// <param name="value">Текст заголовка или ячейки.</param>
        /// <param name="font">Наследуемый шрифт таблицы.</param>
        private static int MeasureTextWidth(Graphics graphics, string value, Font font) =>
            TextRenderer.MeasureText(graphics, value, font, new Size(2000, 1000),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;

        /// <summary>Проверяет возможность редактирования логического столбца.</summary>
        /// <param name="column">Логический индекс столбца.</param>
        private bool CanEditField(int column) => canEdit && column >= 1 && column <= columns.Length && columns[column - 1].Editable && (ImportMode || column != 1);

        /// <summary>Открывает отдельный редактор значения, не изменяя черновик до подтверждения.</summary>
        /// <param name="rowIndex">Индекс строки таблицы.</param>
        /// <param name="columnIndex">Логический индекс столбца.</param>
        private void EditCell(int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || rowIndex >= grid.Rows.Count || !CanEditField(columnIndex) || grid.Rows[rowIndex].Tag == null) return;
            if (!grid.Rows[rowIndex].Visible) return;
            EditRows(new[] { (T)grid.Rows[rowIndex].Tag }, columnIndex - 1);
        }

        /// <summary>Двойной щелчок заголовка изменяет только отмеченные видимые задачи.</summary>
        /// <param name="column">Логический индекс столбца.</param>
        private void EditChecked(int column)
        {
            if (!CanEditField(column) || column == 1) return;
            var targets = CheckedVisibleItems.ToArray();
            if (targets.Length == 0) { ThemedMessageBox.Show(FindForm(), "Отметьте видимые задачи флажками."); return; }
            EditRows(targets, column - 1);
        }

        /// <summary>Открывает редактор, предоставленный адаптером данных.</summary>
        protected abstract void EditRows(T[] rows, int field);

        /// <summary>Передаёт значение текущей строки отмеченным видимым строкам.</summary>
        protected abstract void CopyValue(T source, T[] targets, int field);

        /// <summary>Групповое изменение через адаптер, без изменения скрытых строк.</summary>
        private void CopyCurrentValue()
        {
            FinishEdit();
            var source = Current;
            if (source == null || grid.CurrentCell == null || !CanEditField(grid.CurrentCell.ColumnIndex)) return;
            int field = grid.CurrentCell.ColumnIndex - 1;
            if (field <= 0) return;
            var targets = CheckedVisibleItems.Where(r => r != source).ToArray();
            if (targets.Length > 0) CopyValue(source, targets, field);
        }

        /// <summary>Снимает фокус и текущую ячейку до разрушения HWND таблицы на потоке владельца.</summary>
        internal void PrepareToClose()
        {
            if (closing || grid.IsDisposed) return;
            Trace.WriteLine("TaskTable closing: owner=" + ownerThread + "; caller=" +
                System.Threading.Thread.CurrentThread.ManagedThreadId + "; invoke=" + grid.InvokeRequired +
                "; handle=" + grid.IsHandleCreated);
            if (grid.InvokeRequired) { grid.Invoke(new Action(PrepareToClose)); return; }
            if (ownerThread != System.Threading.Thread.CurrentThread.ManagedThreadId)
            {
                var error = new InvalidOperationException("Закрытие таблицы вне потока её владельца.");
                BatchImportDiagnostics.Write("TaskTable: неверный поток закрытия", error);
                throw error;
            }
            HideHeaderHelp();
            closing = true; rendering = true;
            try
            {
                grid.EndEdit();
                if (grid.IsHandleCreated) grid.CurrentCell = null;
                grid.ClearSelection();
            }
            catch (InvalidOperationException ex)
            {
                BatchImportDiagnostics.Write("TaskTable: ошибка снятия фокуса перед закрытием; owner=" + ownerThread +
                    "; caller=" + System.Threading.Thread.CurrentThread.ManagedThreadId, ex);
                closing = false; rendering = false;
                throw;
            }
        }

        /// <summary>Фиксирует смену флажка, независимо от видимости и выделения мышью.</summary>
        private void CheckChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (closing || rendering || e.ColumnIndex != 0 || e.RowIndex < 0) return;
            var row = grid.Rows[e.RowIndex].Tag as T;
            if (row == null) return;
            setChecked(row, Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value));
            Edited?.Invoke(row, -1, null);
            UpdateCount();
            if (!ImportMode && IsHandleCreated) BeginInvoke(new Action(() => { if (!IsDisposed && !closing) ApplyFilters(); }));
        }

        /// <summary>Меняет флажки переданных строк, не затрагивая скрытые при групповых командах.</summary>
        private void SetChecked(IEnumerable<T> rows, bool value)
        {
            FinishEdit();
            foreach (var row in rows.ToArray())
            {
                if (isChecked(row) == value) continue;
                setChecked(row, value);
                if (ImportMode) Edited?.Invoke(row, -1, null);
            }
            RefreshItems();
        }

        /// <summary>Исключает только отображение строк; флажки и черновики не изменяются.</summary>
        internal void ApplyFilters()
        {
            if (closing || rendering || IsDisposed || Disposing) return;
            if (grid.IsCurrentCellInEditMode && !grid.EndEdit()) return;
            int horizontal = grid.HorizontalScrollingOffset;
            int top = grid.FirstDisplayedScrollingRowIndex;
            int leftColumn = grid.FirstDisplayedScrollingColumnIndex;
            rendering = true;
            try
            {
                var visible = grid.Rows.Cast<DataGridViewRow>().ToDictionary(r => r, r => Matches((T)r.Tag));
                if (grid.CurrentRow != null && !visible[grid.CurrentRow]) grid.CurrentCell = null;
                foreach (var pair in visible) if (pair.Key.Visible != pair.Value) pair.Key.Visible = pair.Value;
                RestoreFilteredView(horizontal, top, leftColumn);
                UpdateCount();
            }
            finally { rendering = false; }
            LayoutSearches();
            CurrentChanged?.Invoke(this, EventArgs.Empty);
            FiltersApplied?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Восстанавливает прежнюю область просмотра после изменения видимости строк и активной ячейки.</summary>
        /// <param name="horizontal">Смещение горизонтальной прокрутки до фильтрации.</param>
        /// <param name="top">Индекс прежней верхней строки.</param>
        /// <param name="leftColumn">Логический индекс прежнего первого отображаемого столбца.</param>
        private void RestoreFilteredView(int horizontal, int top, int leftColumn)
        {
            int row = grid.Rows.GetNextRow(Math.Max(-1, top - 1), DataGridViewElementStates.Visible);
            if (row < 0) row = grid.Rows.GetLastRow(DataGridViewElementStates.Visible);
            if (row >= 0)
            {
                if (grid.CurrentCell == null)
                {
                    if (leftColumn < 0 || !grid.Columns[leftColumn].Visible)
                        leftColumn = grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible).Index;
                    grid.CurrentCell = grid.Rows[row].Cells[leftColumn];
                }
                if (grid.FirstDisplayedScrollingRowIndex >= 0 && grid.FirstDisplayedScrollingRowIndex != row)
                    grid.FirstDisplayedScrollingRowIndex = row;
            }
            if (grid.HorizontalScrollingOffset != horizontal)
                grid.HorizontalScrollingOffset = horizontal;
        }

        /// <summary>Все заполненные поиски и фильтры применяются совместно.</summary>
        private bool Matches(T row)
        {
            if (ExternalFilter != null && !ExternalFilter(row)) return false;
            if (projectFilter != null && !projectFilter.Matches(CellText(row, ProjectColumn))) return false;
            for (int i = 0; i < searches.Count; i++)
            {
                if (!grid.Columns[i].Visible) continue;
                string value = CellText(row, i);
                if (searches[i] != null && value.IndexOf(searches[i].Text, StringComparison.CurrentCultureIgnoreCase) < 0) return false;
                DateTime exactDate;
                if (dateSearches.TryGetValue(i, out exactDate) && value != TaskTableRow.DateText(exactDate)) return false;
                TaskColumnCriterion match;
                if (filters.TryGetValue(i, out match) && !match.Matches(value)) return false;
            }
            return true;
        }

        /// <summary>Сбрасывает только табличные критерии.</summary>
        internal void ResetFilters()
        {
            rendering = true;
            try { filters.Clear(); dateSearches.Clear(); projectFilter = null; foreach (var text in searches) text?.Clear(); }
            finally { rendering = false; }
            ApplyFilters();
        }

        /// <summary>Показывает полный набор, видимые отмеченные строки и отдельно скрытые отметки.</summary>
        private void UpdateCount()
        {
            for (int i = 0; i < filterButtons.Count; i++)
            {
                bool active = filters.ContainsKey(i) || (searches[i] != null && searches[i].TextLength > 0) ||
                    dateSearches.ContainsKey(i) || (i == ProjectColumn && projectFilter != null);
                if (dateButtons.ContainsKey(i)) UpdateDateButton(i);
                filterButtons[i].Text = active ? "●" : "▾";
                hints.SetToolTip(filterButtons[i], (active ? "Активный фильтр: " : "Фильтр: ") + grid.Columns[i].HeaderText);
            }
            int selected = CheckedVisibleItems.Count(), hidden = CheckedItems.Count() - selected;
            count.Text = "Всего: " + Items.Count + "   Видно: " + VisibleItems.Count() + "   Выбрано: " + selected +
                (hidden > 0 ? "   Скрыто выбранных: " + hidden : "");
        }

        /// <summary>Показывает выбранную дату либо компактный индикатор, если столбец узкий; полная дата доступна в подсказке.</summary>
        /// <param name="index">Логический индекс столбца даты.</param>
        private void UpdateDateButton(int index)
        {
            var button = dateButtons[index];
            DateTime date;
            bool active = dateSearches.TryGetValue(index, out date);
            string text = active ? TaskTableRow.DateText(date) : "Дата";
            if (active && TextRenderer.MeasureText(text, button.Font).Width + 8 > button.Width) text = "●";
            if (button.Text != text) button.Text = text;
            hints.SetToolTip(button, active ? "Точная дата: " + TaskTableRow.DateText(date) + " (изменить или очистить)" :
                "Поиск по точной дате: " + grid.Columns[index].HeaderText);
        }

        /// <summary>Находит информационный заголовок, исключая область сортировки.</summary>
        private int HeaderHelpIndex(Point location)
        {
            var hit = grid.HitTest(location.X, location.Y);
            int i = hit.Type == DataGridViewHitTestType.ColumnHeader ? hit.ColumnIndex : -1;
            return i > 0 && i <= columns.Length && columns[i - 1].HelpMarker &&
                !SortButtonBounds(grid.GetCellDisplayRectangle(i, -1, false), Wrapped(i)).Contains(location) ? i : -1;
        }

        /// <summary>Отложенная справка не конкурирует с нативной подсказкой DataGridView.</summary>
        private void ShowHeaderHelp(object sender, MouseEventArgs e)
        {
            int index = closing || Control.MouseButtons != MouseButtons.None ? -1 : HeaderHelpIndex(e.Location);
            if (index == helpColumn) return;
            HideHeaderHelp();
            if (index < 0) return;
            helpColumn = index;
            grid.ShowCellToolTips = false;
            headerHelpTimer.Start();
        }

        /// <summary>Проверяет актуальное положение мыши непосредственно перед показом.</summary>
        private void ShowHeaderHelpNow()
        {
            headerHelpTimer.Stop();
            if (closing || grid.IsDisposed || Control.MouseButtons != MouseButtons.None || helpColumn < 0 || HeaderHelpIndex(grid.PointToClient(Control.MousePosition)) != helpColumn)
            { HideHeaderHelp(); return; }
            try
            {
                Rectangle header = grid.GetCellDisplayRectangle(helpColumn, -1, true);
                ThemeToolTips.ShowHelp(headerHelp, grid, columns[helpColumn - 1].Title, columns[helpColumn - 1].Hint,
                    new Point(Math.Max(0, header.Left), header.Bottom + 3));
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
            { Trace.TraceWarning("Подсказка столбца: " + ex); HideHeaderHelp(); }
        }

        /// <summary>Убирает справку и восстанавливает штатные подсказки ячеек.</summary>
        private void HideHeaderHelp()
        {
            headerHelpTimer?.Stop();
            if (helpColumn < 0) return;
            helpColumn = -1;
            if (!grid.IsDisposed && !grid.Disposing)
            {
                if (grid.IsHandleCreated) headerHelp?.Hide(grid);
                grid.ShowCellToolTips = true;
            }
        }

        /// <summary>Возвращает точную область сортировки: справа от однострочного текста либо под многострочным.</summary>
        /// <param name="header">Полные границы заголовка, до ограничения видимой областью.</param>
        /// <param name="wrapped">Многострочный заголовок с отдельным нижним местом для треугольника.</param>
        private static Rectangle SortButtonBounds(Rectangle header, bool wrapped) =>
            new Rectangle(header.Right - SortEdge - SortButtonWidth,
                wrapped ? header.Bottom - 1 - WrappedSortHeight : header.Top + 1,
                SortButtonWidth, wrapped ? WrappedSortHeight : Math.Max(0, header.Height - 2));

        /// <summary>Задаёт одинаковую область текста при измерении высоты и последующей отрисовке заголовка.</summary>
        /// <param name="header">Полные границы заголовка.</param>
        /// <param name="wrapped">Нужна вся ширина для переноса слов; пиктограмма помещается ниже.</param>
        private static Rectangle HeaderTextBounds(Rectangle header, bool wrapped)
        {
            Rectangle button = SortButtonBounds(header, wrapped);
            return Rectangle.FromLTRB(header.Left + 4, header.Top + HeaderTextInsetY,
                Math.Max(header.Left + 4, wrapped ? header.Right - 4 : button.Left - 1),
                Math.Max(header.Top + HeaderTextInsetY, wrapped ? button.Top - 1 : header.Bottom - HeaderTextInsetY));
        }

        /// <summary>Пересчитывает высоту по фактической ширине многострочного заголовка, не меняя ширину столбцов.</summary>
        private void UpdateHeaderHeight()
        {
            if (closing || IsDisposed || Disposing || grid.IsDisposed || grid.Disposing) return;
            int height = grid.Font.Height * 2 + 8;
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (!column.Visible || !Wrapped(column.Index)) continue;
                Font font = column.HeaderCell.InheritedStyle.Font ?? grid.Font;
                var bounds = HeaderTextBounds(new Rectangle(0, 0, column.Width, 32768), true);
                Size proposed = new Size(Math.Max(1, bounds.Width), bounds.Height);
                Size measured;
                if (grid.IsHandleCreated)
                    using (var graphics = grid.CreateGraphics())
                        measured = TextRenderer.MeasureText(graphics, column.HeaderText, font, proposed, WrappedHeaderFlags);
                else measured = TextRenderer.MeasureText(column.HeaderText, font, proposed, WrappedHeaderFlags);
                height = Math.Max(height, measured.Height + 2 * HeaderTextInsetY + WrappedSortHeight);
            }
            height = Math.Min(32768, height);
            if (grid.ColumnHeadersHeight != height) grid.ColumnHeadersHeight = height;
        }

        /// <summary>Проверяет попадание в нарисованную пиктограмму на фактически видимом заголовке при любом порядке столбцов.</summary>
        /// <param name="e">Событие мыши над ячейкой.</param>
        private bool IsSortButton(DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex != -1 || e.ColumnIndex < 0 ||
                grid.Columns[e.ColumnIndex].SortMode == DataGridViewColumnSortMode.NotSortable) return false;
            Rectangle full = grid.GetCellDisplayRectangle(e.ColumnIndex, -1, false);
            Rectangle visible = grid.GetCellDisplayRectangle(e.ColumnIndex, -1, true);
            Point point = grid.PointToClient(Cursor.Position);
            return visible.Contains(point) && SortButtonBounds(full, Wrapped(e.ColumnIndex)).Contains(point);
        }

        /// <summary>Запоминает начало нажатия именно на сортировке, исключая перетаскивание заголовка из его текстовой части.</summary>
        /// <param name="sender">Внутренняя таблица.</param>
        /// <param name="e">Координаты и кнопка мыши в ячейке или заголовке.</param>
        private void HeaderMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            headerContextColumn = e.Button == MouseButtons.Right && e.RowIndex == -1 ? e.ColumnIndex : -1;
            sortPressed = e.Button == MouseButtons.Left && IsSortButton(e) ? e.ColumnIndex : -1;
        }

        /// <summary>Сортирует только по завершённому левому щелчку на пиктограмме, меняя направление повторным щелчком.</summary>
        /// <param name="sender">Внутренняя таблица.</param>
        /// <param name="e">Координаты и кнопка мыши в ячейке или заголовке.</param>
        private void HeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            int pressed = sortPressed;
            sortPressed = -1;
            if (closing || rendering || e.Button != MouseButtons.Left || pressed < 0 ||
                pressed != e.ColumnIndex || !IsSortButton(e)) return;
            try
            {
                if (!grid.EndEdit()) return;
                var column = grid.Columns[pressed];
                var order = grid.SortedColumn == column && grid.SortOrder == SortOrder.Ascending
                    ? ListSortDirection.Descending : ListSortDirection.Ascending;
                int horizontal = grid.HorizontalScrollingOffset;
                grid.Sort(column, order);
                if (grid.HorizontalScrollingOffset != horizontal) grid.HorizontalScrollingOffset = horizontal;
                grid.Invalidate();
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
            {
                BatchImportDiagnostics.Write("Сортировка таблицы задач", ex);
                ThemedMessageBox.Show(FindForm(), "Не удалось отсортировать задачи: " + ex.Message);
            }
        }

        /// <summary>Двойной щелчок по тексту заголовка открывает групповой редактор; пиктограмма и кромка его не открывают.</summary>
        /// <param name="sender">Внутренняя таблица.</param>
        /// <param name="e">Координаты и кнопка мыши в ячейке или заголовке.</param>
        private void CellMouseDoubleClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (closing || rendering || e.Button != MouseButtons.Left) return;
            if (e.RowIndex >= 0) { EditCell(e.RowIndex, e.ColumnIndex); return; }
            if (e.ColumnIndex < 0 || IsSortButton(e)) return;
            Rectangle full = grid.GetCellDisplayRectangle(e.ColumnIndex, -1, false);
            Point point = grid.PointToClient(Cursor.Position);
            if (point.X - full.Left < SortEdge || full.Right - point.X <= SortEdge) return;
            EditChecked(e.ColumnIndex);
        }

        /// <summary>Рисует независимую пиктограмму сортировки и сохраняет контур/фон заголовка текущей темы.</summary>
        /// <param name="e">Фактические границы и стили заголовка таблицы.</param>
        private void PaintSortHeader(DataGridViewCellPaintingEventArgs e)
        {
            e.Paint(e.ClipBounds, e.PaintParts & ~(DataGridViewPaintParts.ContentForeground | DataGridViewPaintParts.Border));
            Rectangle bounds = e.CellBounds;
            if ((e.PaintParts & DataGridViewPaintParts.Border) != 0)
                using (var pen = new Pen(grid.GridColor))
                {
                    e.Graphics.DrawLine(pen, bounds.Left, bounds.Top, bounds.Right - 1, bounds.Top);
                    e.Graphics.DrawLine(pen, bounds.Right - 1, bounds.Top, bounds.Right - 1, bounds.Bottom - 1);
                    e.Graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
                }
            if ((e.PaintParts & DataGridViewPaintParts.ContentForeground) != 0)
                PaintSortHeaderContent(e);
            e.Handled = true;
        }

        /// <summary>Размещает надпись и указатель направления в непересекающихся областях; пустой треугольник доступен до первой сортировки.</summary>
        /// <param name="e">Оформляемый заголовок.</param>
        private void PaintSortHeaderContent(DataGridViewCellPaintingEventArgs e)
        {
            bool wrapped = Wrapped(e.ColumnIndex);
            Rectangle button = SortButtonBounds(e.CellBounds, wrapped);
            Rectangle text = HeaderTextBounds(e.CellBounds, wrapped);
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            Color ink = selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping |
                (wrapped ? WrappedHeaderFlags : TextFormatFlags.Left | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            if (text.Width > 0 && text.Height > 0)
                TextRenderer.DrawText(e.Graphics, Convert.ToString(e.FormattedValue), e.CellStyle.Font ?? grid.Font, text, ink, flags);
            bool active = grid.SortedColumn == grid.Columns[e.ColumnIndex] && grid.SortOrder != SortOrder.None;
            bool ascending = active && grid.SortOrder == SortOrder.Ascending;
            int x = button.Left + button.Width / 2, y = button.Top + button.Height / 2;
            var triangle = ascending
                ? new[] { new Point(x - 4, y + 2), new Point(x + 4, y + 2), new Point(x, y - 3) }
                : new[] { new Point(x - 4, y - 2), new Point(x + 4, y - 2), new Point(x, y + 3) };
            if (active) using (var brush = new SolidBrush(ink)) e.Graphics.FillPolygon(brush, triangle);
            else using (var pen = new Pen(ThemeManager.PaletteFor(grid).MutedText)) e.Graphics.DrawPolygon(pen, triangle);
        }

        /// <summary>Сортирует по фактическим подготовленным значениям, включая числа и даты.</summary>
        private void Compare(object sender, DataGridViewSortCompareEventArgs e)
        {
            var first = grid.Rows[e.RowIndex1].Tag as T;
            var second = grid.Rows[e.RowIndex2].Tag as T;
            if (first == null || second == null) return;
            string a = CellText(first, e.Column.Index);
            string b = CellText(second, e.Column.Index);
            e.SortResult = CompareValues(a, b); e.Handled = true;
        }

        /// <summary>Сравнение используется и для сортировки, и для границ фильтра.</summary>
        internal static int CompareValues(string a, string b)
        {
            long an, bn; DateTime ad, bd;
            if (long.TryParse(a, out an) && long.TryParse(b, out bn)) return an.CompareTo(bn);
            if (DateTime.TryParseExact(a, "dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out ad) &&
                DateTime.TryParseExact(b, "dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out bd)) return ad.CompareTo(bd);
            return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
        }

        /// <summary>Рисует пиктограммы заголовков и старое значение зачёркнутым над новым с учётом цветов темы.</summary>
        private void PaintChange(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.Handled) return;
            if (e.RowIndex == -1 && e.ColumnIndex >= 0 &&
                grid.Columns[e.ColumnIndex].SortMode != DataGridViewColumnSortMode.NotSortable)
            { PaintSortHeader(e); return; }
            if (e.RowIndex < 0 || e.ColumnIndex < 1 || e.ColumnIndex > columns.Length) return;
            var row = grid.Rows[e.RowIndex].Tag as T;
            if (row == null) return;
            int i = e.ColumnIndex - 1;
            var column = columns[i];
            string old = column.Before(row) ?? "", value = column.Value(row) ?? "";
            bool changed = old != value && old.Length > 0;
            bool error = column.Error(row);
            bool calculated = column.Calculated(row);
            bool information = column.Information(row);
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            if (!changed && !error && !calculated && !information && value == Convert.ToString(e.FormattedValue) && column.Kind != TaskFilterKind.Color) return;
            bool focus = ThemeDataControls.HasGridFocusOutline(grid, e);
            var parts = e.PaintParts & ~DataGridViewPaintParts.ContentForeground;
            if (focus) parts &= ~DataGridViewPaintParts.Focus;
            if (error || calculated || information)
            {
                using (var brush = new SolidBrush(information && !error && !calculated ? ThemeVisuals.TableInformationColor(selected) : ThemeVisuals.TableValidationColor(error, selected)))
                    e.Graphics.FillRectangle(brush, Rectangle.Intersect(e.CellBounds, e.ClipBounds));
                parts &= ~(DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground);
            }
            e.Paint(e.ClipBounds, parts);
            Rectangle rect = Rectangle.Inflate(e.CellBounds, -4, -2);
            Color color = error || calculated || information ? ThemeVisuals.TableValidationInk :
                selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
            const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping;
            Font cellFont = e.CellStyle.Font ?? grid.Font;
            if (changed)
            {
                int half = rect.Height / 2;
                using (var font = new Font(cellFont, cellFont.Style | FontStyle.Strikeout))
                    TextRenderer.DrawText(e.Graphics, old, font, new Rectangle(rect.X, rect.Y, rect.Width, half), color, flags);
                rect.Y += half; rect.Height -= half;
            }
            if (column.Kind == TaskFilterKind.Color && value.StartsWith("#") && value.Length == 7)
            {
                int rgb;
                if (int.TryParse(value.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out rgb) && rect.Width > 20)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(unchecked((int)0xff000000) | rgb)))
                        e.Graphics.FillRectangle(brush, rect.X, rect.Y + 2, 14, Math.Max(1, rect.Height - 4));
                    rect.X += 18; rect.Width -= 18;
                }
            }
            TextRenderer.DrawText(e.Graphics, value, cellFont, rect, color, flags);
            if (focus) ThemeDataControls.DrawGridFocusOutline(grid, e);
            e.Handled = true;
        }
    }


    /// <summary>Конфигурация одного столбца общей таблицы.</summary>
    internal sealed class TableColumn<T>
    {
        /// <summary>Устойчивый ключ и пользовательский заголовок.</summary>
        internal string Key, Title, Hint;
        /// <summary>Начальная и минимальная ширина.</summary>
        internal int Width = 100, Minimum = 60;
        /// <summary>Режимы редактирования, переноса и проектного фильтра.</summary>
        internal bool Editable = true, Wrap, NameWidth, Project;
        /// <summary>Выводит значок и развёрнутую тематическую справку вместо обычной подсказки заголовка.</summary>
        internal bool HelpMarker;
        /// <summary>Тип фильтра и визуального представления.</summary>
        internal TaskFilterKind Kind;
        /// <summary>Значение, прежнее значение и диагностика строки.</summary>
        internal Func<T, string> Value, Before = r => "", Diagnostic = r => "";
        /// <summary>Визуальные признаки проверки.</summary>
        internal Func<T, bool> Error = r => false, Calculated = r => false, Information = r => false;
    }

    /// <summary>Адаптер списка задач и Excel к общему табличному механизму.</summary>
    internal sealed class TaskTableControl : SharedTaskTable<TaskTableRow>
    {
        /// <summary>Заголовки прежних полей в прежнем порядке.</summary>
        private static readonly string[] Headers = { "Номер", "Наименование", "Начало", "Окончание", "Раб. дни",
            "Исполнитель", "Начать после №", "Проект", "Цвет", "Статус", "Приоритет" };
        /// <summary>Исходные ширины, совместимые с R8.</summary>
        private static readonly int[] Widths = { 90, 300, 100, 100, 85, 155, 60, 220, 110, 145, 90 };
        /// <summary>Справочник исполнителей.</summary>
        internal string[] Persons { get; set; } = Array.Empty<string>();
        /// <summary>Открытие специализированного редактора проекта или цвета.</summary>
        internal event Action<int, TaskTableRow[]> SpecialEdit;
        /// <summary>Подтверждённое изменение значения.</summary>
        internal event Action<TaskTableRow[], int, string, TaskDateMode> EditRequested;
        /// <summary>Сохраняет прежний конструктор для Designer.</summary>
        public TaskTableControl() : base(BuildColumns(), r => r.Checked, (r, v) => r.Checked = v) { }
        /// <summary>Сопоставляет поля прежней модели с общей схемой.</summary>
        private static TableColumn<TaskTableRow>[] BuildColumns()
        {
            var result = Headers.Select((title, i) => new TableColumn<TaskTableRow> {
                Key = ((TaskField)i).ToString(), Title = title, Width = Widths[i],
                Minimum = i == 2 || i == 3 ? 76 : 60, NameWidth = i == 1, Wrap = i == 6, Project = i == 7,
                Kind = i == 2 || i == 3 ? TaskFilterKind.Date : i == 0 || i == 4 || i == 6 || i == 10 ? TaskFilterKind.Number :
                    i == 8 ? TaskFilterKind.Color : TaskFilterKind.Text,
                Value = r => r.Display[i], Before = r => r.Before[i], Diagnostic = r => r.Error,
                Error = r => r.SourceRow != 0 && r.ErrorFields.Contains((TaskField)i),
                Calculated = r => r.SourceRow != 0 && r.CalculatedFields.Contains((TaskField)i),
                Hint = i == 6 ? "Номер задачи, после завершения которой начинается данная задача." : null
            }).ToList();
            result.Add(new TableColumn<TaskTableRow> { Key = "action", Title = "Действие", Width = 125, Minimum = 5, Editable = false, Value = r => r.Action });
            result.Add(new TableColumn<TaskTableRow> { Key = "error", Title = "Проверка", Width = 260, Minimum = 5, Editable = false, Value = r => r.Error });
            result.Add(new TableColumn<TaskTableRow> { Key = "source", Title = "Строка Excel", Width = 95, Minimum = 5, Editable = false, Kind = TaskFilterKind.Number, Value = r => r.SourceRow == 0 ? "" : r.SourceRow.ToString() });
            return result.ToArray();
        }
        /// <summary>Открывает один диалог для заданного набора строк; номер допускается менять только индивидуально.</summary>
        /// <param name="rows">Редактируемые черновики.</param>
        /// <param name="field">Логический индекс поля.</param>
        protected override void EditRows(TaskTableRow[] rows, int field)
        {
            if (IsClosing || rows.Length == 0) return;
            FinishEdit();
            if (field == (int)TaskField.Project || field == (int)TaskField.Color)
            { SpecialEdit?.Invoke(field, rows); return; }
            var row = rows[0];
            string initial = row.CalculatedFields.Contains((TaskField)field) && string.IsNullOrWhiteSpace(row.Input[field])
                ? row.Display[field] ?? "" : row.Input[field] ?? row.Display[field] ?? "";
            var persons = Persons.Concat(Items.Select(r => r.Input[(int)TaskField.Person]))
                .Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase).ToArray();
            using (var dialog = new TaskCellEditor(Headers[field], (TaskField)field, initial, row.Display[field], persons, rows.Length))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                EditRequested?.Invoke(rows, field, dialog.Value, dialog.DateMode);
            }
        }

        /// <summary>Копирует значение текущего поля отмеченным задачам через тот же календарный пересчёт.</summary>
        protected override void CopyValue(TaskTableRow source, TaskTableRow[] targets, int field)
        {
            EditRequested?.Invoke(targets, field, (source.CalculatedFields.Contains((TaskField)field) ? source.Display[field] : source.Input[field] ?? source.Display[field]), TaskDateMode.KeepDays);
        }

    }
}
