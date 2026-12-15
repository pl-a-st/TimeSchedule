using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общий редактор профилей Excel; импорт показывает выборку, экспорт подтверждает область записи.</summary>
    internal partial class fmExcelMapping : UnifiedWindowForm
    {
        /// <summary>Направление редактора и исходная книга, если она существует.</summary>
        private readonly bool exportMode;
        /// <summary>Исходная книга Excel либо путь штатного XLSM-шаблона.</summary>
        private readonly string bookPath;
        /// <summary>Количество отмеченных задач при экспорте.</summary>
        private readonly int taskCount;
        /// <summary>Названия листов источника или шаблона.</summary>
        private string[] sheetNames;
        /// <summary>Обозначение отсутствующего назначения длительности; расчёт выполняет календарь предпросмотра.</summary>
        private const string CalculateDaysLabel = "Рассчитать по датам";
        /// <summary>Исходная сохранённая версия для проверки конкурирующего редактирования.</summary>
        private ExcelMapping original;
        /// <summary>Рабочий идентификатор редактируемой раскладки.</summary>
        private string editingId;
        /// <summary>Защита программного заполнения от событий выбора.</summary>
        private bool filling;
        /// <summary>Отмена чтения выборки или закрытие после проверки экспорта.</summary>
        private CancellationTokenSource work;
        /// <summary>Результат выбора только после применения.</summary>
        internal ExcelMapping Selected { get; private set; }
        /// <summary>Проверенный план для экспорта в рабочем потоке.</summary>
        internal ExcelExportPlan ExportPlan { get; private set; }
        /// <summary>Целевой файл XLSM после подтверждения.</summary>
        internal string OutputPath => output.Text;

        /// <summary>Создаёт статическую компоновку для Designer без чтения пользовательских файлов.</summary>
        public fmExcelMapping() { InitializeComponent(); }

        /// <summary>Открывает общую форму без обращения к таблице задач владельца.</summary>
        /// <param name="export">Направление редактора.</param>
        /// <param name="source">Путь выбранной книги или штатного шаблона.</param>
        /// <param name="current">Текущий персональный или стандартный профиль.</param>
        /// <param name="currentSheet">Открытая вкладка стандартного импорта.</param>
        /// <param name="names">Прочитанные имена рабочих листов.</param>
        /// <param name="resultPath">Предлагаемое назначение экспорта XLSM.</param>
        /// <param name="count">Количество отмеченных задач.</param>
        internal fmExcelMapping(bool export, string source, ExcelMapping current, string currentSheet,
            string[] names, string resultPath = null, int count = 0) : this()
        {
            exportMode = export; bookPath = source; taskCount = count;
            sheetNames = names ?? Array.Empty<string>();
            Text = export ? "Экспорт задач в Excel — шаблон" : "Импорт — настройка шаблона Excel";
            apply.Text = export ? "Проверить и экспортировать" : "Применить шаблон";
            destinationModePanel.Visible = destinationPanel.Visible = export;
            templatePath.Text = bookPath ?? "";
            if (!export)
            {
                mappings.Columns.RemoveAt(0);
                mappings.Columns.Insert(0, new DataGridViewTextBoxColumn { HeaderText = "Поле TimeSchedule", FillWeight = 42, ReadOnly = true });
            }
            configure.Visible = export;
            ShowEditor(!export);
            add.Visible = remove.Visible = export; sample.Visible = calculateDays.Visible = !export;
            mappings.Columns[2].HeaderText = export ? "Заголовок Excel" : "Пример значений";
            mappings.Columns[2].ReadOnly = !export;
            output.Text = resultPath ?? "";
            sheets.Items.AddRange(sheetNames.Cast<object>().ToArray());
            if (!export && sheetNames.Length > 0) sheets.DropDownStyle = ComboBoxStyle.DropDownList;
            profiles.SelectedIndexChanged += ProfileChanged;
            configure.Click += (s, e) => ShowEditor(true);
            create.Click += (s, e) => NewProfile(false);
            copy.Click += (s, e) => NewProfile(true);
            save.Click += (s, e) => RunAction(() => SaveProfile());
            delete.Click += DeleteProfile;
            standard.Click += (s, e) => RunAction(() => { if (CanDiscard()) { Reload(ExcelMapping.StandardId); SelectProfile(ExcelMapping.Standard(exportMode)); } });
            add.Click += (s, e) => RunAction(AddMapping);
            remove.Click += (s, e) => RunAction(() =>
            { foreach (var row in mappings.SelectedRows.Cast<DataGridViewRow>().ToArray()) mappings.Rows.Remove(row); });
            sample.Click += Sample;
            calculateDays.Click += (s, e) => RunAction(SetCalculatedDays);
            apply.Click += Apply;
            browse.Click += (s, e) => RunAction(() => Browse(s, e));
            headers.CheckedChanged += (s, e) => { if (!filling) EnableFields(); };
            clearTail.CheckedChanged += (s, e) => { if (!filling) EnableFields(); };
            sheetMode.SelectedIndexChanged += (s, e) => UpdateSheetChoice();
            writeMode.SelectedIndexChanged += (s, e) => { if (!filling && exportMode) RunAction(UpdateWorkbookMode); };
            Reload(current.Id);
            SelectProfile(current, currentSheet);
            if (!current.IsStandard)
                original = profiles.Items.Cast<ExcelMapping>().FirstOrDefault(p => p.Id == current.Id)?.Copy();
            EnableFields();
        }

        /// <summary>Открывает полный конструктор только по команде настройки; импорт сразу открывается в редакторе.</summary>
        private void ShowEditor(bool expanded)
        {
            configure.Visible = !expanded && exportMode;
            settingsPanel.Visible = mappings.Visible = mappingActions.Visible = expanded;
            exportOptions.Visible = expanded && exportMode;
            compactPanel.Visible = !expanded;
            MinimumSize = new System.Drawing.Size(700, expanded ? 590 : 380);
            ClientSize = new System.Drawing.Size(Math.Max(850, ClientSize.Width), expanded ? 650 : 365);
        }

        /// <summary>Восстанавливает параметры после ошибки записи книги, требуя нового подтверждения.</summary>
        internal void RestoreExportSettings(ExcelExportPlan previous)
        {
            ShowEditor(true);
            exportJournal.Checked = previous != null && previous.JournalSheetName != null;
            if (previous != null && previous.ClearThrough > 0)
            {
                clearThrough.Value = previous.ClearThrough;
                clearTail.Checked = true;
            }
            EnableFields();
        }

        /// <summary>Перечитывает настройки после изменения, сохраняя нужный идентификатор.</summary>
        private void Reload(string id)
        {
            var store = ExcelMappingStore.Load();
            filling = true;
            try
            {
                profiles.Items.Clear(); profiles.Items.AddRange(store.Choices(exportMode).Cast<object>().ToArray());
                profiles.SelectedItem = profiles.Items.Cast<ExcelMapping>().FirstOrDefault(p => p.Id == id);
            }
            finally { filling = false; }
            if (store.Warning != null) status.Text = store.Warning;
        }

        /// <summary>Проверяет потерю несохранённых настроек перед переходом к другой раскладке.</summary>
        private void ProfileChanged(object sender, EventArgs e)
        {
            if (filling || !(profiles.SelectedItem is ExcelMapping profile)) return;
            RunAction(() =>
            {
                if (!CanDiscard())
                {
                    filling = true;
                    try { profiles.SelectedItem = profiles.Items.Cast<ExcelMapping>().FirstOrDefault(p => p.Id == editingId); }
                    finally { filling = false; }
                    return;
                }
                Reload(profile.Id); SelectProfile(profile);
            });
        }

        /// <summary>Заполняет редактор копией профиля, не модифицируя сохранённые данные.</summary>
        /// <param name="profile">Загружаемая независимая раскладка.</param>
        /// <param name="currentSheet">Выбранный рабочий лист стандартного импорта.</param>
        private void SelectProfile(ExcelMapping profile, string currentSheet = null)
        {
            filling = true;
            try
            {
                original = profile.IsStandard ? null : profile.Copy(); editingId = profile.Id;
                var item = profiles.Items.Cast<ExcelMapping>().FirstOrDefault(p => p.Id == profile.Id);
                if (item == null)
                {
                    item = profile.Copy(); item.Name += " (не сохранён)";
                    profiles.Items.Add(item);
                }
                profiles.SelectedItem = item;
                profileName.Text = profile.Name;
                writeMode.SelectedIndex = profile.CreateWithoutTemplate ||
                    (exportMode && profile.IsStandard && !File.Exists(bookPath)) ? 1 : 0;
                if (exportMode) UpdateWorkbookMode();
                string sheet = string.IsNullOrEmpty(profile.Sheet) ? currentSheet : profile.Sheet;
                if (string.IsNullOrEmpty(sheet)) sheet = sheetNames.FirstOrDefault() ?? "Задачи";
                sheetMode.SelectedIndex = profile.SheetNumber > 0 || (profile.IsStandard && string.IsNullOrEmpty(profile.Sheet)) ? 1 : 0;
                sheetNumber.Value = profile.SheetNumber > 0 ? profile.SheetNumber : Math.Max(1, Array.IndexOf(sheetNames, sheet) + 1);
                if (sheetNames.Contains(sheet)) sheets.SelectedIndex = Array.IndexOf(sheetNames, sheet);
                else if (sheets.DropDownStyle != ComboBoxStyle.DropDownList) sheets.Text = sheet;
                else { sheets.SelectedIndex = -1; status.Text = "Лист «" + sheet + "» отсутствует. Выберите другой."; }
                firstRow.Value = profile.FirstRow; headers.Checked = profile.WriteHeaders; headerRow.Value = profile.HeaderRow;
                mappings.Rows.Clear();
                profile = profile.WithUnifiedPrevious();
                if (exportMode)
                {
                    foreach (var column in profile.Columns) mappings.Rows.Add(ExcelMapping.Labels[(int)column.Field],
                        ExcelMapping.ColumnName(column.Column), column.Header);
                }
                else foreach (TaskField supported in ExcelMapping.VisibleFields.Where(f => f != TaskField.NameWithMainTag && f != TaskField.RecentDateChanges))
                {
                    int i = (int)supported;
                    var column = profile.Columns.FirstOrDefault(c => (int)c.Field == i);
                    mappings.Rows.Add(ExcelMapping.Labels[i], column == null ? (i == (int)TaskField.Days ? CalculateDaysLabel : "Не использовать") : ExcelMapping.ColumnName(column.Column), "");
                    mappings.Rows[mappings.Rows.Count - 1].Cells[0].ReadOnly = true;
                }
                clearTail.Checked = false;
                clearThrough.Value = Math.Min(ExcelMapping.MaxRow, Math.Max(1L, (long)profile.FirstRow + taskCount - 1));
            }
            finally { filling = false; }
            UpdateSheetChoice();
            EnableFields();
            if (exportMode)
            {
                compactSummary.Text = "Задач для экспорта: " + taskCount + Environment.NewLine +
                    "Лист: " + (sheetMode.SelectedIndex == 1 ? "№ " + sheetNumber.Value : sheets.Text) + Environment.NewLine +
                    "Строки: " + profile.FirstRow + "–" + ((long)profile.FirstRow + taskCount - 1) + Environment.NewLine +
                    (profile.WriteHeaders ? "Заголовки: строка " + profile.HeaderRow : "Без записи заголовков") + Environment.NewLine +
                    string.Join(", ", profile.Columns.Select(c => ExcelMapping.ColumnName(c.Column) + " — " + c.Header));
            }
        }

        /// <summary>Блокирует редактирование встроенного стандарта и недоступных параметров направления.</summary>
        private void EnableFields()
        {
            bool custom = editingId != ExcelMapping.StandardId;
            profileName.Enabled = firstRow.Enabled = save.Enabled = custom;
            delete.Enabled = custom && original != null;
            sheets.Enabled = sheetNumber.Enabled = sheetMode.Enabled = true;
            mappings.ReadOnly = !custom;
            if (!exportMode) { mappings.Columns[0].ReadOnly = true; mappings.Columns[2].ReadOnly = true; }
            add.Enabled = exportMode; remove.Enabled = custom && exportMode;
            headers.Enabled = clearTail.Enabled = custom && exportMode;
            headerRow.Enabled = custom && exportMode && headers.Checked;
            clearThrough.Enabled = custom && exportMode && clearTail.Checked;
            sample.Enabled = !exportMode && File.Exists(bookPath);
            calculateDays.Enabled = !exportMode && custom;
        }

        /// <summary>Создаёт черновик с новым идентификатором из стандартной или редактируемой раскладки.</summary>
        private void NewProfile(bool fromCurrent)
        {
            RunAction(() =>
            {
                ExcelMapping profile = fromCurrent ? ReadProfile(false) : ExcelMapping.Standard(exportMode);
                if (!fromCurrent && !CanDiscard()) return;
                profile.Id = Guid.NewGuid().ToString("N"); profile.Name = fromCurrent ? profile.Name + " — копия" : "Новый шаблон";
                profile.SheetNumber = sheetMode.SelectedIndex == 1 ? (int)sheetNumber.Value : 0;
                profile.Sheet = profile.SheetNumber == 0 ? (string.IsNullOrWhiteSpace(sheets.Text) ? sheetNames.FirstOrDefault() ?? "Задачи" : sheets.Text) : null;
                profile.CreateWithoutTemplate = exportMode && writeMode.SelectedIndex == 1;
                Reload(profile.Id); SelectProfile(profile); original = null; EnableFields(); profileName.SelectAll(); profileName.Focus();
            });
        }

        /// <summary>Обновляет список листов только из используемого шаблона; режим пустой книги не открывает его.</summary>
        private void UpdateWorkbookMode()
        {
            string selectedName = sheets.Text;
            bool withoutTemplate = writeMode.SelectedIndex == 1;
            templatePath.Text = withoutTemplate ? "Не используется" : bookPath;
            sheetNames = Array.Empty<string>();
            status.Text = "";
            if (!withoutTemplate)
            {
                try
                {
                    if (File.Exists(bookPath)) sheetNames = ExcelTaskImport.SheetNames(bookPath);
                    else status.Text = "Книга-шаблон не найдена. Можно создать книгу без шаблона.";
                }
                catch (Exception ex) when (Recoverable(ex))
                {
                    BatchImportDiagnostics.Write("Чтение листов шаблона Excel", ex);
                    status.Text = "Не удалось прочитать листы книги-шаблона: " + ex.Message;
                }
            }
            sheets.Items.Clear(); sheets.Items.AddRange(sheetNames.Cast<object>().ToArray());
            sheets.Text = selectedName;
        }

        /// <summary>Переключает имя и номер листа через их контейнеры, включая декоративные рамки.</summary>
        private void UpdateSheetChoice()
        {
            namedSheetPanel.Visible = sheetMode.SelectedIndex != 1;
            numberedSheetPanel.Visible = sheetMode.SelectedIndex == 1;
        }

        /// <summary>Добавляет видимое назначение, при необходимости создавая копию неизменяемого стандарта.</summary>
        private void AddMapping()
        {
            if (editingId == ExcelMapping.StandardId) NewProfile(true);
            if (editingId == ExcelMapping.StandardId) return;
            mappings.EndEdit();
            var used = new HashSet<string>(mappings.Rows.Cast<DataGridViewRow>()
                .Select(r => Convert.ToString(r.Cells[1].Value).Trim()), StringComparer.OrdinalIgnoreCase);
            string column = Enumerable.Range(0, ExcelMapping.ColumnCount).Select(ExcelMapping.ColumnName)
                .FirstOrDefault(name => !used.Contains(name));
            if (column == null) throw new InvalidDataException("Все столбцы Excel уже назначены.");
            int index = mappings.Rows.Add(ExcelMapping.Labels[0], column, ExcelMapping.Labels[0]);
            mappings.ClearSelection(); mappings.CurrentCell = mappings.Rows[index].Cells[0];
            mappings.Rows[index].Selected = true;
            mappings.FirstDisplayedScrollingRowIndex = index;
            mappings.Focus();
        }

        /// <summary>Убирает назначение рабочих дней, оставляя расчёт из двух дат при импорте.</summary>
        private void SetCalculatedDays()
        {
            mappings.EndEdit();
            mappings.Rows[(int)TaskField.Days].Cells[1].Value = CalculateDaysLabel;
        }

        /// <summary>Считывает только назначенные столбцы; пустая ячейка назначения означает «Не использовать».</summary>
        private ExcelMapping ReadProfile(bool validate = true)
        {
            mappings.EndEdit();
            var profile = editingId == ExcelMapping.StandardId ? ExcelMapping.Standard(exportMode) :
                new ExcelMapping { Id = editingId, Name = profileName.Text.Trim(), Export = exportMode,
                    FirstRow = (int)firstRow.Value, WriteHeaders = headers.Checked, HeaderRow = (int)headerRow.Value };
            profile.SheetNumber = sheetMode.SelectedIndex == 1 ? (int)sheetNumber.Value : 0;
            profile.Sheet = profile.SheetNumber == 0 ? sheets.Text : null;
            profile.CreateWithoutTemplate = exportMode && writeMode.SelectedIndex == 1;
            if (!profile.IsStandard) foreach (DataGridViewRow row in mappings.Rows)
            {
                string column = Convert.ToString(row.Cells[1].Value).Trim();
                if (column.Length == 0 || string.Equals(column, "Не использовать", StringComparison.OrdinalIgnoreCase)) continue;
                int index = Array.IndexOf(ExcelMapping.Labels, Convert.ToString(row.Cells[0].Value));
                if (index < 0) throw new InvalidDataException("Выберите поле задачи.");
                if (!exportMode && index == (int)TaskField.Days &&
                    string.Equals(column, CalculateDaysLabel, StringComparison.OrdinalIgnoreCase)) continue;
                profile.Columns.Add(new ExcelColumnMapping { Field = (TaskField)index, Column = ExcelMapping.ParseColumn(column),
                    Header = exportMode ? Convert.ToString(row.Cells[2].Value) : ExcelMapping.Labels[index] });
            }
            if (validate) profile.Validate(exportMode ? taskCount : 0);
            return profile;
        }

        /// <summary>Сохраняет профиль под проверкой ревизии без изменения последнего использованного.</summary>
        private ExcelMapping SaveProfile()
        {
            var profile = ReadProfile();
            if (profile.IsStandard) return profile;
            if (original == null || !SameProfile(profile, original))
                ExcelMappingStore.Save(profile, original);
            original = profile.Copy(); Reload(profile.Id); EnableFields(); status.Text = "Шаблон сохранён.";
            return profile;
        }

        /// <summary>Сравнивает все параметры, включая индивидуальные заголовки.</summary>
        private static bool SameProfile(ExcelMapping a, ExcelMapping b) => a.Id == b.Id && a.Name == b.Name &&
            a.Sheet == b.Sheet && a.SheetNumber == b.SheetNumber && a.CreateWithoutTemplate == b.CreateWithoutTemplate && a.FirstRow == b.FirstRow && a.WriteHeaders == b.WriteHeaders && a.HeaderRow == b.HeaderRow &&
            a.Columns.Select(c => Tuple.Create(c.Field, c.Column, c.Header)).SequenceEqual(
                b.Columns.Select(c => Tuple.Create(c.Field, c.Column, c.Header)));

        /// <summary>Подтверждает отказ от несохранённых изменений редактора.</summary>
        private bool CanDiscard()
        {
            if (editingId == ExcelMapping.StandardId) return true;
            try { if (original != null && SameProfile(ReadProfile(false), original)) return true; }
            catch (InvalidDataException) { }
            return ThemedMessageBox.Show(this, "Отменить несохранённые настройки шаблона?", "Шаблон Excel",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        /// <summary>Удаляет сохранённый профиль только после явного подтверждения.</summary>
        private void DeleteProfile(object sender, EventArgs e)
        {
            RunAction(() =>
            {
                if (original == null || ThemedMessageBox.Show(this, "Удалить шаблон «" + original.Name + "»?",
                    "Шаблон Excel", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                ExcelMappingStore.Delete(original); Reload(ExcelMapping.StandardId); SelectProfile(ExcelMapping.Standard(exportMode));
            });
        }

        /// <summary>Показывает несколько реальных непустых строк, не загружая полный пакет задач.</summary>
        private async void Sample(object sender, EventArgs e)
        {
            try
            {
                var profile = ReadProfile(); int index = profile.ResolveSheetIndex(sheetNames);
                if (index < 0 || index >= sheetNames.Length) throw new InvalidDataException("Выберите рабочий лист книги.");
                BeginWork();
                var result = await System.Threading.Tasks.Task.Run(() =>
                    ExcelTaskImport.Read(bookPath, index, work.Token, profile, 3), work.Token);
                if (IsDisposed || Disposing || work.IsCancellationRequested || Maintenance.ShutdownRequested) return;
                foreach (DataGridViewRow row in mappings.Rows)
                {
                    int field = Array.IndexOf(ExcelMapping.Labels, Convert.ToString(row.Cells[0].Value));
                    row.Cells[2].Value = string.Join(" | ", result.Rows.Select(r => r.Values.Length > field ? r.Values[field] ?? "" : ""));
                }
                status.Text = result.Rows.Count == 0 ? "Нет данных в назначенных столбцах." :
                    "Выборка строк: " + string.Join(", ", result.Rows.Select(r => r.Row)) + ". " +
                    string.Join("; ", result.Rows.SelectMany(r => r.Errors).Take(4));
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (Recoverable(ex)) { Report(ex); }
            finally { FinishWork(); }
        }

        /// <summary>Сохраняет выбранный профиль и подтверждает итоговую область экспорта до записи.</summary>
        private async void Apply(object sender, EventArgs e)
        {
            try
            {
                var profile = ReadProfile();
                if (!exportMode)
                {
                    if (sheetNames.Length > 0 && (profile.ResolveSheetIndex(sheetNames) < 0 ||
                        profile.ResolveSheetIndex(sheetNames) >= sheetNames.Length))
                        throw new InvalidDataException("Выберите существующий рабочий лист.");
                    Selected = SaveProfile();
                    DialogResult = DialogResult.OK; Close(); return;
                }
                string path = OutputPath;
                if (!string.Equals(Path.GetExtension(path), ".xlsm", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Выберите файл результата XLSM.");
                int clear = !profile.IsStandard && clearTail.Checked ? (int)clearThrough.Value : 0;
                BeginWork();
                bool journal = exportJournal.Checked;
                var plan = await System.Threading.Tasks.Task.Run(() => ExcelTaskExport.Preview(bookPath, path, profile, taskCount, clear, journal));
                if (IsDisposed || Disposing || work.IsCancellationRequested || Maintenance.ShutdownRequested) return;
                FinishWork();
                string details = ExportSummary(plan);
                if (ThemedMessageBox.Show(this, details, "Подтвердить экспорт Excel", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                Selected = SaveProfile(); ExportPlan = plan;
                DialogResult = DialogResult.OK; Close();
            }
            catch (Exception ex) when (Recoverable(ex)) { Report(ex); }
            finally { FinishWork(); }
        }

        /// <summary>Указывает точный лист, назначенные столбцы, заголовки и последствия подтверждения.</summary>
        private string ExportSummary(ExcelExportPlan plan)
        {
            var p = plan.Mapping; int last = p.FirstRow + taskCount - 1;
            string columns = string.Join(", ", p.Columns.OrderBy(c => c.Column).Select(c =>
                ExcelMapping.ColumnName(c.Column) + (p.WriteHeaders ? " — " + c.Header : "")));
            return "Файл: " + OutputPath + "\nЛист: " + plan.SheetName + (plan.CreateSheet ? " (создать листов: " + plan.NewSheetNames.Length + ")" : "") +
                "\nЗадач: " + taskCount + "\nСтроки: " + p.FirstRow + "–" + last + "\nСтолбцы: " + columns +
                "\n" + (p.WriteHeaders ? "Заголовки: строка " + p.HeaderRow : "Заголовки не изменяются.") +
                (p.IsStandard ? "\nСтандартная очистка назначенных столбцов с 2-й строки; служебные столбцы сохраняются." :
                    "\nБудет заменено заполненных ячеек: " + plan.Occupied +
                    ". Ниже области останется: " + plan.Tail + (plan.ClearThrough > 0 ? ". Очистка до " + plan.ClearThrough : "")) +
                (p.CreateWithoutTemplate ? "\nНовая книга без шаблона." : "\nНовая книга на основе шаблона; шаблон остаётся неизменным.") +
                (plan.JournalSheetName != null ? "\nПолная история выбранных задач: лист «" + plan.JournalSheetName + "»." : "") +
                (plan.OutputHash != null ? "\nСуществующая книга результата будет заменена." : "");
        }

        /// <summary>Выбирает путь новой книги, не изменяя данные до подтверждения.</summary>
        private void Browse(object sender, EventArgs e)
        {
            using (var dialog = new fmFolderChoice { Text = "Сохранить новую книгу Excel (*.xlsm)",
                FilePattern = "*.xlsm", InitialName = Path.GetFileName(output.Text),
                InitialDirectory = Path.GetDirectoryName(output.Text), AllowExistingFile = true,
                FileNameFor = name => fmFolderChoice.NameWithExtension(name, ".xlsm") })
                if (dialog.ShowDialog(this) == DialogResult.OK) output.Text = dialog.SelectedFilePath;
        }

        /// <summary>Запрещает повторный запуск и изменение параметров во время фоновой проверки.</summary>
        private void BeginWork() { work = new CancellationTokenSource(); body.Enabled = false; status.Text = "Проверка книги…"; }
        /// <summary>Освобождает отмену и восстанавливает редактор, если он ещё открыт.</summary>
        private void FinishWork()
        {
            if (work == null) return;
            work.Dispose(); work = null;
            if (!IsDisposed && !Disposing) body.Enabled = true;
        }

        /// <summary>Отменяет чтение и не применяет настройки при закрытии формы.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (work != null) work.Cancel();
            base.OnFormClosing(e);
        }

        /// <summary>Исполняет команды редактирования с пользовательской диагностикой.</summary>
        private void RunAction(Action action)
        { try { action(); } catch (Exception ex) when (Recoverable(ex)) { Report(ex); } }
        /// <summary>Не преобразует критические исключения процесса в штатное сообщение.</summary>
        private static bool Recoverable(Exception ex) => !(ex is OutOfMemoryException) && !(ex is StackOverflowException) &&
            !(ex is AccessViolationException) && !(ex is ThreadAbortException);
        /// <summary>Журналирует и показывает ошибку без изменения задач.</summary>
        private void Report(Exception ex)
        {
            BatchImportDiagnostics.Write("Шаблоны Excel", ex);
            if (!IsDisposed && !Disposing && !Maintenance.ShutdownRequested)
            { status.Text = ex.Message; ThemedMessageBox.Show(this, ex.Message); }
        }
    }
}
