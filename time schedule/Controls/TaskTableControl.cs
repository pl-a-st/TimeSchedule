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
        /// <summary>Строка тематической подсказки; -1 для заголовка.</summary>
        private int helpRow = -1;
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
        /// <summary>Признак режима просмотра без команд выбора строк.</summary>
        private readonly bool hasSelection;
        /// <summary>Отдельные схемы файловой таблицы допускают настройку видимости столбцов.</summary>
        private readonly bool customizableColumns;
        private readonly Action<T, bool> setChecked;
        /// <summary>Индекс проектного фильтра; -1 при его отсутствии.</summary>
        private int ProjectColumn => Array.FindIndex(columns, c => c.Project) < 0 ? -1 : 1 + Array.FindIndex(columns, c => c.Project);
        /// <summary>Логический индекс сохраняемой ширины наименования.</summary>
        private int NameColumn => 1 + Array.FindIndex(columns, c => c.NameWidth);
        /// <summary>Фактические многострочные заголовки при текущей ширине, включая явно заданные переносы.</summary>
        private readonly HashSet<int> wrappedHeaders = new HashSet<int>();
        /// <summary>Признак многострочного заголовка для рисования, подсказок и области сортировки.</summary>
        private bool Wrapped(int index) => wrappedHeaders.Contains(index);
        /// <summary>Отложенное расширение окна после установки раскладки или включения столбца.</summary>
        private bool widthFitPending, initialContentFitRequested;
        /// <summary>Флажок отображения префикса, создаваемый только в таблицах задач.</summary>
        private CheckBox showMainTag;
        /// <summary>Текущий режим представления данной таблицы.</summary>
        private bool mainTagVisible;
        /// <summary>Столбец представления, не изменяющего редактируемое название.</summary>
        private int MainTagColumn => 1 + Array.FindIndex(columns, c => c.TaggedName != null);
        /// <summary>Тип фильтра по индексу изображения.</summary>
        private TaskFilterKind Kind(int index) => index == 0 ? TaskFilterKind.Text :
            !ImportMode && columns[index - 1].Key == "Previous" && columns[index - 1].Kind == TaskFilterKind.Number
                ? TaskFilterKind.Predecessors : columns[index - 1].Kind;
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
        protected SharedTaskTable(TableColumn<T>[] columns, Func<T, bool> isChecked, Action<T, bool> setChecked, string layoutKey = null, bool hasSelection = true, bool customizableColumns = false, bool singleSelection = false)
        {
            this.customizableColumns = customizableColumns;
            this.columns = columns; this.isChecked = isChecked; this.setChecked = setChecked; this.layoutKey = layoutKey; this.hasSelection = hasSelection;
            search.Dock = DockStyle.Top; search.Height = 32;
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 30 };
            var reset = new Button { Text = "Сбросить фильтры", Dock = DockStyle.Right, Width = 145 };
            var select = new Button { Text = "Выбрать видимые", Dock = DockStyle.Right, Width = 145 };
            var clear = new Button { Text = "Снять видимые", Dock = DockStyle.Right, Width = 120 };
            count.Dock = DockStyle.Fill; count.TextAlign = ContentAlignment.MiddleLeft;
            footer.Controls.AddRange(new Control[] { count, clear, select, reset });
            clear.Visible = select.Visible = hasSelection;
            if (customizableColumns) AddColumnsMenu(footer);
            grid.Dock = DockStyle.Fill; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
            grid.RowHeadersVisible = false; grid.RowTemplate.Height = 27; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = !singleSelection; grid.AllowUserToOrderColumns = true;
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
            if (columns.Any(c => c.HelpMarker || c.Detail != null))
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
            if (MainTagColumn > 0) AddMainTagControl();
            AddSearches();
            grid.Scroll += (s, e) => LayoutSearches();
            grid.ColumnWidthChanged += (s, e) =>
            {
                UpdateHeaderHeight();
                ColumnLayoutChanged();
            };
            grid.FontChanged += (s, e) => UpdateHeaderHeight();
            grid.ColumnStateChanged += (s, e) =>
            {
                if ((e.StateChanged & DataGridViewElementStates.Visible) != 0) UpdateHeaderHeight();
            };
            grid.ColumnDisplayIndexChanged += (s, e) => ColumnOrderChanged();
            grid.Resize += (s, e) => LayoutSearches();
            grid.Layout += (s, e) => LayoutSearches();
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += CheckChanged;
            grid.CellMouseDown += HeaderMouseDown;
            grid.CellMouseClick += HeaderMouseClick;
            grid.CellMouseClick += (s, e) =>
            {
                if (!closing && e.Button == MouseButtons.Left && e.RowIndex >= 0 && e.RowIndex < grid.Rows.Count &&
                    grid.Rows[e.RowIndex].Tag is T row) RowClicked(row);
            };
            grid.CellMouseDoubleClick += CellMouseDoubleClick;
            grid.KeyDown += (s, e) =>
            {
                HandleGridKey(e);
                if (e.Handled) return;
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
                edit.Visible = apply.Visible = !header && hasSelection;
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
            if (!hasSelection) HideColumn("selected");
            if (customizableColumns)
                foreach (var column in columns.Where(c => c.InitiallyHidden)) HideColumn(column.Key);
            UpdateHeaderHeight();
        }

        /// <summary>Добавляет настройки видимости только для схем, которые явно их поддерживают.</summary>
        private void AddColumnsMenu(Panel footer)
        {
            var button = new Button { Text = "Столбцы ▾", Dock = DockStyle.Right, Width = 104 };
            var menu = new ContextMenuStrip();
            button.ContextMenuStrip = menu;
            button.Click += (sender, args) =>
            {
                foreach (ToolStripItem old in menu.Items.Cast<ToolStripItem>().ToArray()) old.Dispose();
                menu.Items.Clear();
                foreach (var column in columns)
                {
                    if (column.AlwaysVisible) continue;
                    var item = new ToolStripMenuItem(column.Title) { Checked = grid.Columns[column.Key].Visible, CheckOnClick = true };
                    item.Click += (s, e) =>
                    {
                        if (item.Checked) ShowColumn(column.Key); else HideColumn(column.Key);
                        layoutDirty = true;
                        ApplyFilters();
                        if (item.Checked) RequestWindowWidth();
                    };
                    menu.Items.Add(item);
                }
                ThemeContainerControls.ShowContextMenu(menu, button, new Point(0, button.Height));
            };
            Disposed += (sender, args) => menu.Dispose();
            footer.Controls.Add(button);
        }

        /// <summary>Уведомляет адаптер о явном щелчке по строке, а не изменении текущей ячейки из-за фильтра.</summary>
        protected virtual void RowClicked(T row) { }

        /// <summary>Выборочный потребитель может обработать навигационные клавиши до обычного редактора.</summary>
        protected virtual void HandleGridKey(KeyEventArgs e) { }

        /// <summary>Отличает фокус сетки от фокуса поискового поля.</summary>
        protected bool GridFocused => grid.Focused;

        /// <summary>Обновляет независимые строки просмотра с прежней сортировкой и явным выделением.</summary>
        /// <param name="rows">Снимок нового набора.</param>
        /// <param name="selected">Строка для восстановления выделения либо null.</param>
        protected void SetViewRows(IEnumerable<T> rows, T selected)
        {
            int sorted = grid.SortedColumn?.Index ?? -1;
            SortOrder order = grid.SortOrder;
            SetItems(rows);
            if (sorted > 0 && order != SortOrder.None && grid.Columns[sorted].Visible)
                grid.Sort(grid.Columns[sorted], order == SortOrder.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending);
            SelectViewRow(selected);
        }

        /// <summary>Не подставляет первую строку вместо текущей папки при открытии нового каталога.</summary>
        protected void SelectViewRow(T selected)
        {
            rendering = true;
            try
            {
                grid.CurrentCell = null;
                grid.ClearSelection();
                if (selected == null) return;
                var row = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Visible && ReferenceEquals(r.Tag, selected));
                if (row == null) return;
                grid.CurrentCell = row.Cells[grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible).Index];
                row.Selected = true;
            }
            finally
            {
                rendering = false;
                CurrentChanged?.Invoke(this, EventArgs.Empty);
            }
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
            for (int i = 0; i < columns.Length; i++)
                if (columns[i].ListOnly) grid.Columns[i + 1].Visible = !import;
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
            if (showMainTag != null && !DesignMode) LoadMainTagPreference();
            RequestWindowWidth();
        }

        /// <summary>Запрашивает расширение общего окна после завершения текущего цикла компоновки.</summary>
        private void RequestWindowWidth()
        {
            if (DesignMode || widthFitPending || closing || !IsHandleCreated || IsDisposed || Disposing) return;
            widthFitPending = true;
            BeginInvoke(new Action(ApplyWindowWidthRequest));
        }

        /// <summary>Передаёт родительскому окну требуемую ширину после завершения компоновки таблицы.</summary>
        private void ApplyWindowWidthRequest()
        {
            widthFitPending = false;
            if (closing || IsDisposed || Disposing || !Visible) return;
            Form owner = FindForm();
            if (owner == null || owner.IsDisposed || owner.Disposing || owner.WindowState != FormWindowState.Normal ||
                owner.FormBorderStyle == FormBorderStyle.FixedDialog || owner.FormBorderStyle == FormBorderStyle.FixedSingle) return;
            owner.PerformLayout();
            int reserve = Math.Max(FilterWidthReserve, (int)Math.Ceiling(FilterWidthReserve * grid.DeviceDpi / 96.0));
            int desired = owner.Width + Math.Max(0, RequiredGridWidth() + reserve - grid.ClientSize.Width);
            UnifiedWindowForm.ExpandForTable(owner, desired);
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
                int index = 0;
                var seen = new HashSet<string>();
                foreach (string line in File.Exists(file) ? File.ReadAllLines(file, Encoding.UTF8) : Array.Empty<string>())
                {
                    string[] parts = line.Split('|');
                    int width;
                    if ((parts.Length != 2 && !(customizableColumns && parts.Length == 3)) ||
                        !grid.Columns.Contains(parts[0]) || !seen.Add(parts[0])) continue;
                    var column = grid.Columns[parts[0]];
                    column.DisplayIndex = index++;
                    if ((layoutKey != null || column.Index == NameColumn) && int.TryParse(parts[1], out width) &&
                        width >= column.MinimumWidth && width <= 2000) column.Width = width;
                    if (customizableColumns && column.Index > 0 && parts.Length == 3 &&
                        !columns[column.Index - 1].AlwaysVisible && bool.TryParse(parts[2], out bool visible))
                    {
                        if (visible) ShowColumn(column.Name); else HideColumn(column.Name);
                    }
                }
                PlaceNewColumn(seen, "Tags", "Name");
                PlaceNewColumn(seen, "Comment", "Tags");
                PlaceNewColumn(seen, "Dependency", "Previous");
                PlaceNewColumn(seen, "DateJournal", "Finish");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
            { Trace.TraceWarning("Настройки столбцов: " + ex); }
        }

        /// <summary>При первом появлении столбца размещает его рядом со связанным полем, не ломая сохранённый порядок остальных.</summary>
        /// <param name="seen">Ключи прежней раскладки.</param>
        /// <param name="key">Новый столбец.</param>
        /// <param name="after">Предшествующий столбец.</param>
        private void PlaceNewColumn(HashSet<string> seen, string key, string after)
        {
            if (seen.Contains(key) || !grid.Columns.Contains(key) || !grid.Columns.Contains(after)) return;
            var column = grid.Columns[key];
            int target = grid.Columns[after].DisplayIndex;
            column.DisplayIndex = target + (column.DisplayIndex > target ? 1 : 0);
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
                        .Select(c => c.Name + "|" + c.Width.ToString(CultureInfo.InvariantCulture) +
                            (customizableColumns ? "|" + c.Visible.ToString() : ""));
                    File.WriteAllText(LayoutPath(), string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(true));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is ArgumentException)
                { Trace.TraceWarning("Сохранение столбцов: " + ex); }
                layoutDirty = false;
            }
            if (disposing && showMainTag != null) TableDisplayPreferences.Changed -= ApplyMainTagPreference;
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
            filters.TryGetValue(index, out TaskColumnCriterion old);
            bool tagged = index > 0 && index == MainTagColumn && (old?.TaggedNameCriterion ?? mainTagVisible);
            var values = Items.Select(r => CellText(r, index, tagged)).Distinct().ToArray();
            if (index == ProjectColumn) { ShowProjectFilter(values); return; }
            var kind = Kind(index);
            if (kind == TaskFilterKind.Tags)
                values = values.SelectMany(v => string.IsNullOrEmpty(v) ? new[] { "" } : TaskMetadata.TagsFromText(v))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (kind == TaskFilterKind.Predecessors)
            {
                values = values.SelectMany(TaskMetadata.PredecessorFilterValues).Distinct().ToArray();
                if (TryChoosePredecessorFilter(values, old, out TaskColumnCriterion selected, out bool applied))
                {
                    if (applied)
                    {
                        if (selected == null) filters.Remove(index); else filters[index] = selected;
                        ApplyFilters();
                    }
                    return;
                }
            }
            ShowValueFilter(index, values, old, kind, tagged);
        }

        /// <summary>Открывает общий редактор значений с сохранением режима имени, в котором был установлен фильтр.</summary>
        /// <param name="index">Логический индекс столбца.</param>
        /// <param name="values">Доступные значения.</param>
        /// <param name="old">Ранее подтверждённый критерий.</param>
        /// <param name="kind">Тип фильтра.</param>
        /// <param name="tagged">Режим представления имён.</param>
        private void ShowValueFilter(int index, string[] values, TaskColumnCriterion old, TaskFilterKind kind, bool tagged)
        {
            string title = grid.Columns[index].HeaderText;
            if (index > 0 && index == MainTagColumn && tagged != mainTagVisible)
                title += tagged ? " (с основным тегом)" : " (без основного тега)";
            using (var dialog = new TaskColumnFilter(title, values, old, kind))
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (dialog.Filter == null) filters.Remove(index);
                else
                {
                    if (index > 0 && index == MainTagColumn) dialog.Filter.TaggedNameCriterion = tagged;
                    filters[index] = dialog.Filter;
                }
                ApplyFilters();
            }
        }

        /// <summary>Дополнительные строки полного снимка, например задачи других исполнителей.</summary>
        internal Func<IEnumerable<T>> PredecessorFilterSource { get; set; }
        /// <summary>Создаёт независимую таблицу той же схемы для выбора по реквизитам.</summary>
        protected virtual SharedTaskTable<T> CreatePredecessorFilterTable() => null;
        /// <summary>Копирует строку без изменения её отметки в исходной таблице.</summary>
        protected virtual T CopyPredecessorFilterRow(T row) => throw new NotSupportedException();

        /// <summary>Создаёт строку отсутствующей связи для общей выборки и фильтров.</summary>
        protected virtual T CreateEmptyPredecessorFilterRow() => throw new NotSupportedException();

        /// <summary>Скрывает колонку вместе с её поиском и критерием; используется в таблице выбора предшественников.</summary>
        /// <param name="key">Семантический ключ колонки.</param>
        internal void HideColumn(string key)
        {
            if (!grid.Columns.Contains(key)) return;
            var column = grid.Columns[key];
            int i = column.Index;
            filters.Remove(i); dateSearches.Remove(i);
            if (searches[i] != null) searches[i].Text = "";
            column.Visible = false;
            LayoutSearches();
        }

        /// <summary>Включает применимый к конкретному потребителю столбец.</summary>
        internal void ShowColumn(string key)
        {
            if (!grid.Columns.Contains(key)) return;
            grid.Columns[key].Visible = true;
            LayoutSearches();
        }

        /// <summary>Открывает выбор только встречающихся в столбце номеров, дополняя их реквизитами из снимка.</summary>
        /// <param name="values">Разобранные значения фильтруемого столбца, включая отсутствие связи.</param>
        /// <param name="previous">Прежний критерий.</param>
        /// <param name="result">Подтверждённый или исходный критерий.</param>
        /// <param name="applied">Пользователь подтвердил выбор.</param>
        /// <returns>True, если для данной таблицы доступен табличный выбор.</returns>
        private bool TryChoosePredecessorFilter(string[] values, TaskColumnCriterion previous, out TaskColumnCriterion result, out bool applied)
        {
            result = previous; applied = false;
            var selection = CreatePredecessorFilterTable();
            if (selection == null) return false;
            selection.ProjectTree = ProjectTree;
            using (selection)
            {
                var observed = new HashSet<string>(values, StringComparer.Ordinal);
                var rows = Items.Concat(PredecessorFilterSource?.Invoke() ?? Enumerable.Empty<T>())
                    .Where(r => observed.Contains(CellText(r, 1)) && long.TryParse(CellText(r, 1), out long n) && n > 0)
                    .GroupBy(r => CellText(r, 1)).Select(g => CopyPredecessorFilterRow(g.First())).ToList();
                if (observed.Contains("0")) rows.Insert(0, CreateEmptyPredecessorFilterRow());
                using (var dialog = new PredecessorColumnFilter<T>(selection, rows.ToArray(), r => CellText(r, 1), r => CellText(r, 2), setChecked, values, previous))
                {
                    applied = dialog.ShowDialog(FindForm()) == DialogResult.OK;
                    if (applied) result = dialog.Filter;
                }
            }
            return true;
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
        private string CellText(T row, int index) => CellText(row, index, mainTagVisible);

        /// <summary>Получает подпись в заданном режиме независимо от исходного редактируемого значения.</summary>
        /// <param name="row">Строка независимого черновика.</param>
        /// <param name="index">Логический индекс столбца.</param>
        /// <param name="tagged">Использовать представление с основным тегом при наличии.</param>
        private string CellText(T row, int index, bool tagged) => index == 0 ? (isChecked(row) ? "Да" : "Нет") :
            (tagged && columns[index - 1].TaggedName != null ? columns[index - 1].TaggedName(row) : columns[index - 1].Value(row)) ?? "";

        /// <summary>Показывает исходное имя с тем же представлением, не создавая ложного изменения при включении префикса.</summary>
        /// <param name="row">Строка источника.</param>
        /// <param name="index">Индекс поля, исключая выбор.</param>
        private string BeforeText(T row, int index)
        {
            var column = columns[index - 1];
            string before = column.Before(row) ?? "";
            if (!mainTagVisible || column.TaggedName == null || before.Length == 0) return before;
            if (before == column.Value(row)) return CellText(row, index);
            return column.TaggedBeforeName?.Invoke(row) ?? before;
        }

        /// <summary>Размещает персональную отметку непосредственно над таблицей, отдельно от календаря.</summary>
        private void AddMainTagControl()
        {
            var bar = new Panel { Dock = DockStyle.Top, Height = 28 };
            showMainTag = new CheckBox { Text = "Показывать основной тег в наименовании", AutoSize = true, Location = new Point(4, 4) };
            bar.Controls.Add(showMainTag); Controls.Add(bar);
            showMainTag.CheckedChanged += ChangeMainTagPreference;
        }

        /// <summary>Восстанавливает пользовательский режим и подписывает таблицу до её освобождения.</summary>
        private void LoadMainTagPreference()
        {
            try { TableDisplayPreferences.Load(); }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex)) { Trace.TraceWarning("Настройка тегов таблицы: " + ex); }
            TableDisplayPreferences.Changed -= ApplyMainTagPreference;
            TableDisplayPreferences.Changed += ApplyMainTagPreference;
            ApplyMainTagPreference(null, EventArgs.Empty);
        }

        /// <summary>Сохраняет настройку только по действию пользователя и не меняет календарь.</summary>
        private void ChangeMainTagPreference(object sender, EventArgs e)
        {
            if (showMainTag.Checked == mainTagVisible) return;
            try { TableDisplayPreferences.SetShowMainTag(showMainTag.Checked); }
            catch (Exception ex) when (PersonalPreferenceFiles.IsError(ex))
            {
                Trace.TraceWarning("Настройка тегов таблицы: " + ex);
                showMainTag.Checked = mainTagVisible;
                ThemedMessageBox.Show(FindForm(), "Не удалось сохранить настройку основного тега: " + ex.Message);
            }
        }

        /// <summary>Согласует все открытые таблицы, сохраняя отобранные строки и исходные поля задачи.</summary>
        private void ApplyMainTagPreference(object sender, EventArgs e)
        {
            if (closing || IsDisposed || Disposing || mainTagVisible == TableDisplayPreferences.ShowMainTag) return;
            mainTagVisible = TableDisplayPreferences.ShowMainTag;
            showMainTag.Checked = mainTagVisible;
            try
            {
                RefreshItems();
                if (grid.SortedColumn?.Index == MainTagColumn && grid.SortOrder != SortOrder.None)
                    grid.Sort(grid.Columns[MainTagColumn], grid.SortOrder == SortOrder.Ascending ? ListSortDirection.Ascending : ListSortDirection.Descending);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
            {
                Trace.TraceWarning("Обновление основного тега таблицы: " + ex);
                if (!closing && !IsDisposed && !Disposing)
                    ThemedMessageBox.Show(FindForm(), "Не удалось обновить отображение основного тега. Повторно откройте таблицу. " + ex.Message);
            }
        }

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
            if (!initialContentFitRequested && Items.Count > 0)
            {
                initialContentFitRequested = true;
                RequestWindowWidth();
            }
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
                    string before = BeforeText(row, i + 1), after = CellText(row, i + 1);
                    visual.Cells[i + 1].Value = column.Kind == TaskFilterKind.Tags
                        ? string.Join("; ", TaskMetadata.TagsFromText(after)) :
                        column.Key == "Comment" ? after.Replace("\r", "").Replace("\n", " ") : after;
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
            if (!ImportMode && index > 0 && index <= columns.Length && columns[index - 1].CompactWidth)
                return Math.Max(column.MinimumWidth, columns[index - 1].Width);
            Font headerFont = column.HeaderCell.InheritedStyle.Font ?? grid.Font;
            Font cellFont = column.InheritedStyle.Font ?? grid.Font;
            int limit = Kind(index) == TaskFilterKind.Date ? 180 : ImportMode && grid.Columns[index].Name == "error" ? 320 : MaximumInitialWidth;
            int width = index > 0 && columns[index - 1].Wrap ? column.MinimumWidth : MeasureTextWidth(graphics, column.HeaderText, headerFont) +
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
        private bool CanEditField(int column) => canEdit && column >= 1 && column <= columns.Length &&
            grid.Columns[column].Visible && columns[column - 1].Editable && (ImportMode || column != 1);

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

        /// <summary>Позволяет открыть подробности неизменяемого поля, независимо от прав редактирования.</summary>
        protected virtual bool OpenReadOnlyCell(T row, string key) => false;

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
        /// <param name="rows">Строки этой таблицы, без учёта их текущей видимости.</param>
        /// <param name="value">Новое состояние отметки.</param>
        internal void SetChecked(IEnumerable<T> rows, bool value)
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
                if (filters.TryGetValue(i, out match) && !match.Matches(match.TaggedNameCriterion.HasValue
                    ? CellText(row, i, match.TaggedNameCriterion.Value) : value)) return false;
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
                string title = grid.Columns[i].HeaderText;
                if (filters.TryGetValue(i, out TaskColumnCriterion criterion) && criterion.TaggedNameCriterion.HasValue &&
                    criterion.TaggedNameCriterion.Value != mainTagVisible)
                    title += criterion.TaggedNameCriterion.Value ? " (значения с основным тегом)" : " (значения без основного тега)";
                hints.SetToolTip(filterButtons[i], (active ? "Активный фильтр: " : "Фильтр: ") + title);
            }
            if (!hasSelection) { count.Text = "Всего: " + Items.Count + "   Видно: " + VisibleItems.Count(); return; }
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
            int row = -1;
            int index = closing || Control.MouseButtons != MouseButtons.None ? -1 : HelpIndex(e.Location, out row);
            if (index == helpColumn && row == helpRow) return;
            HideHeaderHelp();
            if (index < 0) return;
            helpColumn = index; helpRow = row;
            grid.ShowCellToolTips = false;
            headerHelpTimer.Start();
        }

        /// <summary>Находит информационный заголовок либо ячейку с тематическими подробностями.</summary>
        /// <param name="point">Положение указателя в координатах таблицы.</param>
        /// <param name="row">Строка ячейки или -1 для заголовка.</param>
        private int HelpIndex(Point point, out int row)
        {
            row = -1;
            int header = HeaderHelpIndex(point);
            if (header >= 0) return header;
            var hit = grid.HitTest(point.X, point.Y);
            if (hit.Type != DataGridViewHitTestType.Cell || hit.ColumnIndex <= 0 ||
                hit.ColumnIndex > columns.Length || hit.RowIndex < 0 || hit.RowIndex >= grid.Rows.Count) return -1;
            if (grid.Rows[hit.RowIndex].Tag is T value && !string.IsNullOrEmpty(columns[hit.ColumnIndex - 1].Detail?.Invoke(value)))
            { row = hit.RowIndex; return hit.ColumnIndex; }
            return -1;
        }

        /// <summary>Проверяет актуальное положение мыши непосредственно перед показом.</summary>
        private void ShowHeaderHelpNow()
        {
            headerHelpTimer.Stop();
            if (closing || grid.IsDisposed || Control.MouseButtons != MouseButtons.None || helpColumn < 0 ||
                HelpIndex(grid.PointToClient(Control.MousePosition), out int row) != helpColumn || row != helpRow)
            { HideHeaderHelp(); return; }
            try
            {
                Rectangle cell = grid.GetCellDisplayRectangle(helpColumn, helpRow, true);
                var column = columns[helpColumn - 1];
                string description = helpRow < 0 ? column.Hint : column.Detail((T)grid.Rows[helpRow].Tag);
                ThemeToolTips.ShowHelp(headerHelp, grid, column.Title, description,
                    new Point(Math.Max(0, cell.Left), cell.Bottom + 3));
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
            { Trace.TraceWarning("Подсказка столбца: " + ex); HideHeaderHelp(); }
        }

        /// <summary>Убирает справку и восстанавливает штатные подсказки ячеек.</summary>
        private void HideHeaderHelp()
        {
            headerHelpTimer?.Stop();
            if (helpColumn < 0) return;
            helpColumn = helpRow = -1;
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

        /// <summary>Пересчитывает высоту и размещение сортировки для всех видимых заголовков при изменении ширины.</summary>
        private void UpdateHeaderHeight()
        {
            if (closing || IsDisposed || Disposing || grid.IsDisposed || grid.Disposing) return;
            if (grid.Columns.Count != columns.Length + 1) return;
            wrappedHeaders.Clear();
            int height = grid.Font.Height * 2 + 8;
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (!column.Visible || column.Index == 0) continue;
                Font font = column.HeaderCell.InheritedStyle.Font ?? grid.Font;
                int measured = MeasureHeaderHeight(column, font);
                if (measured > 0) height = Math.Max(height, measured);
            }
            height = Math.Min(32768, height);
            if (grid.ColumnHeadersHeight != height) grid.ColumnHeadersHeight = height;
            grid.Invalidate();
        }

        /// <summary>Выбирает однострочную или многострочную область текста по текущей ширине, сохраняя явный перенос.</summary>
        /// <param name="column">Видимый столбец.</param>
        /// <param name="font">Фактический шрифт заголовка.</param>
        private int MeasureHeaderHeight(DataGridViewColumn column, Font font)
        {
            int oneLineWidth = HeaderTextBounds(new Rectangle(0, 0, column.Width, 100), false).Width;
            bool explicitWrap = columns[column.Index - 1].Wrap || column.HeaderText.Contains("\n");
            if (!explicitWrap && TextRenderer.MeasureText(column.HeaderText, font,
                Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width <= oneLineWidth) return 0;
            wrappedHeaders.Add(column.Index);
            var bounds = HeaderTextBounds(new Rectangle(0, 0, column.Width, 32768), true);
            Size proposed = new Size(Math.Max(1, bounds.Width), bounds.Height);
            Size measured = TextRenderer.MeasureText(column.HeaderText, font, proposed, WrappedHeaderFlags);
            return measured.Height + 2 * HeaderTextInsetY + WrappedSortHeight;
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
            if (e.RowIndex >= 0)
            {
                if (e.ColumnIndex > 0 && e.ColumnIndex <= columns.Length && e.RowIndex < grid.Rows.Count &&
                    grid.Rows[e.RowIndex].Tag is T row && OpenReadOnlyCell(row, columns[e.ColumnIndex - 1].Key)) return;
                EditCell(e.RowIndex, e.ColumnIndex); return;
            }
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
            e.SortResult = Kind(e.Column.Index) == TaskFilterKind.Tags
                ? StringComparer.CurrentCultureIgnoreCase.Compare(TaskMetadata.TagsFromText(a).FirstOrDefault() ?? "",
                    TaskMetadata.TagsFromText(b).FirstOrDefault() ?? "")
                : Kind(e.Column.Index) == TaskFilterKind.Predecessors
                    ? CompareValues(TaskMetadata.PredecessorFilterValues(a).First(), TaskMetadata.PredecessorFilterValues(b).First())
                    : CompareValues(a, b);
            e.Handled = true;
        }

        /// <summary>Сравнение используется и для сортировки, и для границ фильтра.</summary>
        internal static int CompareValues(string a, string b)
        {
            long an, bn; DateTime ad, bd;
            if (long.TryParse(a, out an) && long.TryParse(b, out bn)) return an.CompareTo(bn);
            if (TaskColumnCriterion.TryTimestamp(a, out ad) && TaskColumnCriterion.TryTimestamp(b, out bd)) return ad.CompareTo(bd);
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
            string old = BeforeText(row, i + 1), value = CellText(row, i + 1);
            bool changed = old != value && old.Length > 0;
            bool error = column.Error(row);
            bool calculated = column.Calculated(row);
            bool information = column.Information(row);
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            if (!changed && !error && !calculated && !information && value == Convert.ToString(e.FormattedValue) && column.Kind != TaskFilterKind.Color &&
                column.Kind != TaskFilterKind.Tags && column.Key != "Comment") return;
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
            if (column.Kind == TaskFilterKind.Tags)
            {
                old = string.Join("; ", TaskMetadata.TagsFromText(old));
                value = string.Join("; ", TaskMetadata.TagsFromText(value));
            }
            else if (column.Key == "Comment")
            {
                old = (old ?? "").Replace("\r", "").Replace("\n", " ");
                value = (value ?? "").Replace("\r", "").Replace("\n", " ");
            }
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
        /// <summary>Столбец только списка задач до подключения маппинга Excel.</summary>
        internal bool ListOnly;
        /// <summary>В настраиваемой схеме задаёт начальную видимость и защищает обязательный столбец.</summary>
        internal bool InitiallyHidden, AlwaysVisible;
        /// <summary>Выводит значок и развёрнутую тематическую справку вместо обычной подсказки заголовка.</summary>
        internal bool HelpMarker;
        /// <summary>Ограничивает начальную ширину заданным размером в списке, не изменяя ручную настройку.</summary>
        internal bool CompactWidth;
        /// <summary>Тип фильтра и визуального представления.</summary>
        internal TaskFilterKind Kind;
        /// <summary>Значение, прежнее значение и диагностика строки.</summary>
        internal Func<T, string> Value, Before = r => "", Diagnostic = r => "";
        /// <summary>Необязательное представление имени задачи с основным тегом; редакторы пользуются прежними полями.</summary>
        internal Func<T, string> TaggedName, TaggedBeforeName;
        /// <summary>Развёрнутая тематическая подсказка для значения строки, если предусмотрена.</summary>
        internal Func<T, string> Detail;
        /// <summary>Визуальные признаки проверки.</summary>
        internal Func<T, bool> Error = r => false, Calculated = r => false, Information = r => false;
    }

    /// <summary>Адаптер списка задач и Excel к общему табличному механизму.</summary>
    internal sealed class TaskTableControl : SharedTaskTable<TaskTableRow>
    {
        /// <summary>Заголовки прежних полей в прежнем порядке.</summary>
        private static readonly string[] Headers = { "Номер", "Наименование", "Начало", "Окончание", "Раб. дни",
            "Исполнитель", "Начать после №", "Проект", "Цвет", "Статус", "Приоритет", "Теги", "Комментарий", "Режим связи" };
        /// <summary>Исходные ширины, совместимые с R8.</summary>
        private static readonly int[] Widths = { 90, 300, 100, 100, 85, 155, 85, 150, 110, 145, 90, 100, 120, 78 };
        /// <summary>Справочник исполнителей.</summary>
        internal string[] Persons { get; set; } = Array.Empty<string>();
        /// <summary>Открытие специализированного редактора проекта или цвета.</summary>
        internal event Action<int, TaskTableRow[]> SpecialEdit;
        /// <summary>Подтверждённое изменение значения.</summary>
        internal event Action<TaskTableRow[], int, string, TaskDateMode> EditRequested;
        /// <summary>Открытие неизменяемого журнала из актуальной строки списка.</summary>
        internal event Action<TaskTableRow> JournalRequested;
        /// <summary>Сохраняет прежний конструктор для Designer и скрывает историю вне реального списка задач.</summary>
        public TaskTableControl() : base(BuildColumns(), r => r.Checked, (r, v) => r.Checked = v) { HideColumn("DateJournal"); }
        /// <summary>Создаёт независимую раскладку для окна выбора предшественников.</summary>
        /// <param name="layoutKey">Имя отдельной конфигурации столбцов.</param>
        internal TaskTableControl(string layoutKey) : base(BuildColumns(), r => r.Checked, (r, v) => r.Checked = v, layoutKey) { HideColumn("DateJournal"); }
        /// <summary>Независимая схема общей таблицы без рекурсивного фильтра.</summary>
        protected override SharedTaskTable<TaskTableRow> CreatePredecessorFilterTable() =>
            new TaskTableControl("TaskTable.predecessorFilter.layout.txt");

        /// <summary>Сохраняет отображаемые данные, в том числе результаты предпросмотра импорта.</summary>
        protected override TaskTableRow CopyPredecessorFilterRow(TaskTableRow row)
        {
            var copy = row.CopyDraft();
            copy.CopyPreview(row);
            return copy;
        }

        /// <summary>Представляет отсутствие предшественников как строку с номером 0, без записи в базу.</summary>
        protected override TaskTableRow CreateEmptyPredecessorFilterRow() =>
            new TaskTableRow(new[] { "0", "Без предшественников" });

        /// <summary>Сопоставляет поля прежней модели с общей схемой.</summary>
        private static TableColumn<TaskTableRow>[] BuildColumns()
        {
            var result = Headers.Select((title, i) => new TableColumn<TaskTableRow> {
                Key = ((TaskField)i).ToString(), Title = i == (int)TaskField.Dependency ? "Режим\r\nсвязи" : title, Width = Widths[i],
                Minimum = i == 2 || i == 3 ? 76 : 60, NameWidth = i == 1, Wrap = i == 6 || i == (int)TaskField.Dependency, Project = i == 7,
                CompactWidth = i == 7 || i == (int)TaskField.Tags || i == (int)TaskField.Comment ||
                    i == (int)TaskField.Dependency || i == (int)TaskField.Previous,
                HelpMarker = i == (int)TaskField.Previous || i == (int)TaskField.Dependency,
                ListOnly = false,
                Editable = true,
                Kind = i == (int)TaskField.Tags ? TaskFilterKind.Tags : i == (int)TaskField.Previous ? TaskFilterKind.Predecessors : i == 2 || i == 3 ? TaskFilterKind.Date : i == 0 || i == 4 || i == 6 || i == 10 ? TaskFilterKind.Number :
                    i == 8 ? TaskFilterKind.Color : TaskFilterKind.Text,
                Value = r => r.Display[i], Before = r => r.Before[i], Diagnostic = r => r.Error,
                TaggedName = i == (int)TaskField.Name ? (Func<TaskTableRow, string>)(r =>
                    TaskMetadata.NameWithMainTag(r.Display[i], TaskMetadata.TagsFromText(r.Display[(int)TaskField.Tags]))) : null,
                TaggedBeforeName = i == (int)TaskField.Name ? (Func<TaskTableRow, string>)(r =>
                    TaskMetadata.NameWithMainTag(r.Before[i], TaskMetadata.TagsFromText(r.Before[(int)TaskField.Tags]))) : null,
                Error = r => r.SourceRow != 0 && r.ErrorFields.Contains((TaskField)i),
                Calculated = r => r.SourceRow != 0 && r.CalculatedFields.Contains((TaskField)i),
                Hint = i == (int)TaskField.Previous
                    ? "Номера всех задач-предшественников. Начало возможно не раньше первого рабочего дня после наиболее позднего окончания.\r\n\r\nВыберите задачи флажками в окне выбора; поиск по номеру или наименованию. Несколько номеров отображаются через точку с запятой."
                    : i == (int)TaskField.Dependency
                    ? "Жёсткая — начало точно в первый рабочий день после последнего предшественника.\r\n\r\nМягкая — начало может быть позже; сдвиг происходит только при исчерпании резерва.\r\n\r\nРежим можно изменить в карточке задачи или в таблице." : null
            }).ToList();
            result.Add(new TableColumn<TaskTableRow> { Key = "action", Title = "Действие", Width = 125, Minimum = 5, Editable = false, Value = r => r.Action });
            result.Add(new TableColumn<TaskTableRow> { Key = "error", Title = "Проверка", Width = 260, Minimum = 5, Editable = false, Value = r => r.Error });
            result.Add(new TableColumn<TaskTableRow> { Key = "source", Title = "Строка Excel", Width = 95, Minimum = 5, Editable = false, Kind = TaskFilterKind.Number, Value = r => r.SourceRow == 0 ? "" : r.SourceRow.ToString() });
            result.Add(new TableColumn<TaskTableRow> { Key = "DateJournal", Title = "Последнее\r\nизменение", Width = 140,
                Editable = false, CompactWidth = true, Wrap = true, Kind = TaskFilterKind.Text,
                Value = r => r.LatestJournal?.Change.Changes ?? "", Detail = r => r.LatestJournal?.Detail() });
            return result.ToArray();
        }

        /// <summary>Открывает журнал реальной задачи по двойному щелчку, в том числе в режиме чтения.</summary>
        protected override bool OpenReadOnlyCell(TaskTableRow row, string key)
        {
            if (key != "DateJournal" || row.Original == null || JournalRequested == null) return false;
            JournalRequested(row);
            return true;
        }

        /// <summary>Открывает один диалог для заданного набора строк; номер допускается менять только индивидуально.</summary>
        /// <param name="rows">Редактируемые черновики.</param>
        /// <param name="field">Логический индекс поля.</param>
        protected override void EditRows(TaskTableRow[] rows, int field)
        {
            if (IsClosing || rows.Length == 0) return;
            FinishEdit();
            if (field == (int)TaskField.Project || field == (int)TaskField.Color ||
                field == (int)TaskField.Tags || field == (int)TaskField.Comment || !ImportMode && field == (int)TaskField.Previous)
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
