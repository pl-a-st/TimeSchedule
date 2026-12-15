using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общая форма редактирования изолированного графа и его календарного представления.</summary>
    public partial class TemplateDraftForm : UnifiedWindowForm
    {
        /// <summary>Подбирает начальный размер после загрузки пользовательской раскладки.</summary>
        /// <param name="e">Данные события первого показа.</param>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            table?.FitInitialWindow(this);
        }

        /// <summary>Согласованный снимок настроек и исполнителей.</summary>
        internal BatchSettings settings;
        /// <summary>Данные текущего хранилища только для чтения.</summary>
        internal ListTasks existing;
        /// <summary>Доступные исполнители.</summary>
        internal string[] persons;
        /// <summary>Явное изменение общего справочника, независимо от сохранения шаблона.</summary>
        internal bool PersonsChanged { get; private set; }
        /// <summary>Путь базы для проверки предпросмотра.</summary>
        internal string taskFile;
        /// <summary>Общая таблица с независимым адаптером.</summary>
        internal TemplateTable table;
        /// <summary>Текущий логический граф и его независимый план.</summary>
        internal ProjectTemplate template;
        /// <summary>Даты и принадлежность черновика; при редакторе только демонстрация.</summary>
        internal List<TemplatePlanRow> plan = new List<TemplatePlanRow>();
        /// <summary>Управление повторной обработкой событий при заполнении.</summary>
        internal bool loading;
        /// <summary>Режим формирования реального проекта.</summary>
        internal bool project;
        /// <summary>Направление расчёта и заданная пользователем граница.</summary>
        internal TemplateDirection Direction => calculationMode.SelectedIndex == 1 ? TemplateDirection.FromStart : TemplateDirection.FromFinish;
        /// <summary>Дата активного поля.</summary>
        internal DateTime AnchorDate => Direction == TemplateDirection.FromStart ? begin.Value.Date : end.Value.Date;
        /// <summary>Расчётная противоположная граница последнего расчёта.</summary>
        private DateTime? oppositeDate;
        /// <summary>Заданная дата, которой соответствует текущий черновик проекта.</summary>
        private DateTime? planAnchor;
        /// <summary>Ограничение представления календарным выбором, полный граф остаётся в plan.</summary>
        private HashSet<long> previewIds;
        /// <summary>Существующие задачи выбранного исполнителя, доступные только для чтения.</summary>
        private List<Task> previewExisting;
        /// <summary>Первоначальная принадлежность добавляемых задач.</summary>
        internal string defaultProject = "";
        /// <summary>Создаёт только интерфейс, включая режим визуального конструктора.</summary>
        public TemplateDraftForm() { InitializeComponent(); }

        /// <summary>Привязывает готовую форму к снимку выбранного хранилища.</summary>
        internal void InitializeDraft(string file, bool projectMode)
        {
            taskFile = file; project = projectMode;
            settings = BatchSettings.Read(file);
            existing = TaskStore.ReadProject(file, out ListPersons people);
            persons = people.Persons.Select(p => p.PersonFamaly).ToArray();
            InitializeTable();
        }

        /// <summary>Подключает общий контрол и команды к уже назначенному снимку.</summary>
        private void InitializeTable()
        {
            table = new TemplateTable(project) { Dock = DockStyle.Fill, ProjectTree = settings.Tree };
            tableHost.Controls.Add(table);
            table.EditValue += EditValue;
            calculationMode.SelectedIndex = 0;
            begin.Value = DateTime.Today;
            end.Value = DateTime.Today.AddMonths(1);
            calculationMode.SelectedIndexChanged += (s, e) => { if (!loading) Safe(ChangeDirection); };
            begin.ValueChanged += (s, e) => { if (!loading && template != null && Direction == TemplateDirection.FromStart) Safe(ChangeBoundary); };
            end.ValueChanged += (s, e) => { if (!loading && template != null && Direction == TemplateDirection.FromFinish) Safe(ChangeBoundary); };
            btnAdd.Click += (s, e) => Safe(() => ChangeRows(0));
            btnDuplicate.Click += (s, e) => Safe(() => ChangeRows(1));
            btnRemove.Click += (s, e) => Safe(() => ChangeRows(2));
            btnUp.Click += (s, e) => Safe(() => MoveRow(-1));
            btnDown.Click += (s, e) => Safe(() => MoveRow(1));
            btnPreview.Click += (s, e) => Safe(Preview);
            accept.Click += (s, e) => Safe(AcceptDraft);
        }

        /// <summary>Локально обрабатывает ошибки ввода/доступа, не гасит критические исключения.</summary>
        protected void Safe(Action action)
        {
            try { action(); }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
            { System.Diagnostics.Trace.TraceWarning(ex.ToString()); ThemedMessageBox.Show(this, ex.Message); }
        }
        /// <summary>Сообщение с безопасным ответом по умолчанию.</summary>
        internal bool Confirm(string text) => ThemedMessageBox.Show(this, text, Text, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        /// <summary>Переключает активное поле без потери последней рассчитанной даты.</summary>
        private void ChangeDirection()
        {
            bool forward = Direction == TemplateDirection.FromStart;
            loading = true;
            try
            {
                DateTime? previousBoundary = oppositeDate ?? (plan.Count == 0 ? (DateTime?)null :
                    forward ? plan.Min(r => r.Start) : plan.Max(r => r.Finish));
                if (previousBoundary.HasValue)
                {
                    if (forward) begin.Value = previousBoundary.Value; else end.Value = previousBoundary.Value;
                }
                UpdateDirectionControls();
            }
            finally { loading = false; }
            if (template == null) return;
            template.Direction = Direction;
            if (project && plan.Count > 0 && planAnchor.HasValue)
            {
                oppositeDate = TemplateSchedule.Working(planAnchor.Value, forward ? -1 : 1, settings);
                planAnchor = AnchorDate;
                RefreshDraft();
            }
            else Recalculate();
        }

        /// <summary>Устанавливает сохранённый режим без промежуточного расчёта и переноса старой границы.</summary>
        /// <param name="direction">Сохранённое направление расчёта.</param>
        /// <param name="example">Необязательная демонстрационная дата, не записываемая в шаблон.</param>
        internal void SelectDirection(TemplateDirection direction, DateTime? example = null)
        {
            bool wasLoading = loading; loading = true;
            try
            {
                calculationMode.SelectedIndex = (int)direction;
                if (example.HasValue) { if (direction == TemplateDirection.FromStart) begin.Value = example.Value; else end.Value = example.Value; }
                UpdateDirectionControls();
            }
            finally { loading = wasLoading; }
        }

        /// <summary>Показывает только редактируемую границу выбранного направления.</summary>
        private void UpdateDirectionControls()
        {
            bool forward = Direction == TemplateDirection.FromStart;
            begin.Visible = calculatedFinish.Visible = forward; end.Visible = start.Visible = !forward;
            startCaption.Text = forward ? "Дата начала проекта" : "Расчётное начало проекта";
            finishCaption.Text = forward ? "Расчётное завершение" : "Дата завершения проекта";
        }

        /// <summary>При смене общей даты переносит текущий проект, не заменяя его исходным шаблоном.</summary>
        private void ChangeBoundary()
        {
            if (!project || plan.Count == 0 || !planAnchor.HasValue) { Recalculate(); return; }
            DateTime previous = planAnchor.Value;
            if (previous == AnchorDate) return;
            List<TemplatePlanRow> candidate;
            DateTime? calculated;
            try
            {
                candidate = TemplateSchedule.TranslateDraft(plan, previous, AnchorDate, Direction, settings, oppositeDate, out calculated);
            }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
            {
                loading = true;
                try { if (Direction == TemplateDirection.FromStart) begin.Value = previous; else end.Value = previous; }
                finally { loading = false; }
                throw;
            }
            plan = candidate; oppositeDate = calculated; planAnchor = AnchorDate;
            RefreshDraft();
        }

        /// <summary>Построение нового демонстрационного или начального плана.</summary>
        protected void Recalculate()
        {
            try
            {
                var old = plan.ToDictionary(r => r.Task.Id, r => r.ProjectPaths);
                plan = TemplateSchedule.CalculateDraft(template, AnchorDate, settings, Direction, out DateTime calculated);
                oppositeDate = calculated;
                var initialNumbers = project ? plan.Select((r, i) => new { r.Task.Id, Number = i + 1 }).ToDictionary(r => r.Id, r => r.Number) : null;
                foreach (var row in plan)
                {
                    row.ProjectPaths = old.TryGetValue(row.Task.Id, out string p) ? p : defaultProject;
                    if (project)
                    {
                        row.Task.Placement = TemplatePlacement.Automatic; row.Task.Offset = 0;
                        row.Initial = row.Copy();
                        row.InitialNumbers = initialNumbers;
                    }
                }
                planAnchor = project ? AnchorDate : (DateTime?)null;
                message.Text = "";
            }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
            { plan.Clear(); oppositeDate = planAnchor = null; message.Text = ex.Message; }
            RefreshDraft();
        }

        /// <summary>Показывает полный граф, сохраняя отметки по устойчивому ID.</summary>
        protected void RefreshDraft()
        {
            var checkedIds = new HashSet<long>(table.CheckedItems.Select(r => r.Task.Id));
            var numbers = template == null ? new Dictionary<long, int>() :
                template.Tasks.Select((t, i) => new { t.Id, Number = i + 1 }).ToDictionary(t => t.Id, t => t.Number);
            var rows = project && plan.Count > 0 ? plan.Select(r => r.Task).ToList() : template?.Tasks ?? new List<TemplateTask>();
            var planById = plan.ToDictionary(r => r.Task.Id);
            DateTime boundary = project && plan.Count > 0 ? TemplateSchedule.Working(AnchorDate, Direction == TemplateDirection.FromStart ? 1 : -1, settings) : DateTime.MinValue;
            var visual = rows.Select((t, i) => new TemplateTableRow {
                Task = t, Plan = planById.TryGetValue(t.Id, out TemplatePlanRow p) ? p : null, Number = i + 1,
                Checked = checkedIds.Contains(t.Id), Previous = TemplateTable.PreviousText(t, numbers),
                Check = plan.Count == 0 ? message.Text : project && !persons.Any(n => string.Equals(n, t.Person, StringComparison.OrdinalIgnoreCase)) ? "Исполнитель будет создан" : ""
            }).ToArray();
            foreach (var row in visual)
            {
                if (project && row.Plan != null)
                {
                    row.ProjectOffset = TemplateSchedule.ProjectOffset(row.Plan, boundary, Direction, settings).ToString();
                    if (row.Plan.Initial != null)
                        row.InitialOffset = TemplateSchedule.ProjectOffset(row.Plan.Initial, boundary, Direction, settings).ToString();
                }
                if (plan.Count == 0 && !string.IsNullOrEmpty(row.Check)) row.CheckKind = TemplateCheckKind.Error;
                else if (plan.Count > 0 && project && !persons.Any(n => string.Equals(n, row.Task.Person, StringComparison.OrdinalIgnoreCase))) row.CheckKind = TemplateCheckKind.Information;
            }
            foreach (var row in visual.Where(r => r.Plan != null && r.Plan.HasDateError))
            {
                row.CheckKind = TemplateCheckKind.Error;
                row.Check = string.Join(" ", new[] { row.Plan.StartError, row.Plan.FinishError }.Where(e => e.Length != 0).Distinct());
            }
            bool valid = plan.Count > 0 && !plan.Any(r => r.HasDateError);
            if (project && valid)
            {
                try
                {
                    var batch = BatchTaskCreation.Prepare(taskFile, TemplateSchedule.Specs(plan, settings));
                    foreach (var row in visual)
                    {
                        var check = batch.Rows.Single(r => r.Spec.Id == row.Task.Id);
                        row.Check = check.Errors.Count > 0 ? string.Join("; ", check.Errors) :
                            check.NewPerson ? "Исполнитель будет создан" : "Будет создана";
                        row.CheckKind = check.Errors.Count > 0 ? TemplateCheckKind.Error : check.NewPerson ? TemplateCheckKind.Information : TemplateCheckKind.Normal;
                        if (check.Spec.PredecessorId != 0 && numbers.TryGetValue(check.Spec.PredecessorId, out int number))
                        {
                            row.Check += "; связь в календаре: № " + number + " (по итоговым срокам)";
                            if (row.CheckKind != TemplateCheckKind.Error) row.CheckKind = TemplateCheckKind.Information;
                        }
                    }
                    valid = batch.IsValid;
                }
                catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
                { valid = false; foreach (var row in visual) { row.Check = ex.Message; row.CheckKind = TemplateCheckKind.Error; } }
            }
            if (previewIds != null) visual = visual.Where(r => previewIds.Contains(r.Task.Id)).Concat(ExistingPreviewRows()).ToArray();
            table.ReplaceItems(visual, r => r.Task.Id);
            accept.Enabled = valid;
            if (plan.Count == 0) { start.Text = calculatedFinish.Text = duration.Text = "—"; return; }
            DateTime first = plan.Min(r => r.Start), last = plan.Max(r => r.Finish);
            start.Text = TaskTableRow.DateText(oppositeDate ?? first);
            calculatedFinish.Text = TaskTableRow.DateText(oppositeDate ?? last);
            duration.Text = BatchTaskCreation.CountWorkingDays(first, last, settings.Holidays).ToString();
            var warnings = new List<string>();
            if (first < DateTime.Today) warnings.Add("Работы уже должны были начаться.");
            if (plan.Any(r => r.HasDateError)) warnings.Add("Конфликт дат: проверьте выделенные ячейки.");
            if (Direction == TemplateDirection.FromFinish && last > AnchorDate) warnings.Add("Фактическое окончание: " + TaskTableRow.DateText(last));
            if (Direction == TemplateDirection.FromStart && first < AnchorDate) warnings.Add("Фактическое начало: " + TaskTableRow.DateText(first));
            var effective = TemplateSchedule.Working(AnchorDate, Direction == TemplateDirection.FromStart ? 1 : -1, settings);
            if (effective != AnchorDate) warnings.Add("Заданная рабочая граница: " + TaskTableRow.DateText(effective));
            message.Text = string.Join(" ", warnings);
        }

        /// <summary>Выбор отмеченных видимых строк либо текущей строки.</summary>
        private long[] Selected() => table.CheckedVisibleItems.Any() ? table.CheckedVisibleItems.Select(r => r.Task.Id).ToArray() :
            table.Current == null ? Array.Empty<long>() : new[] { table.Current.Task.Id };

        /// <summary>Добавление, дублирование и удаление в логическом порядке.</summary>
        private void ChangeRows(int operation)
        {
            if (template == null) return;
            if (project && plan.Count == 0 && template.Tasks.Count > 0)
                throw new InvalidDataException("Сначала выберите направление, в котором определяются обе даты проекта.");
            var ids = Selected();
            if (operation == 2 && ids.Length > 0 && !Confirm("Удалить выбранные задачи и ссылки на них?")) return;
            var tasks = project ? plan.Select(r => r.Task).ToList() : template.Tasks;
            if (operation == 0)
            {
                var task = TemplateSchedule.NewTask(tasks, persons.FirstOrDefault());
                if (project) plan.Add(new TemplatePlanRow { Task = task, Start = TemplateSchedule.Working(AnchorDate, Direction == TemplateDirection.FromStart ? 1 : -1, settings),
                    Finish = TemplateSchedule.Working(AnchorDate, Direction == TemplateDirection.FromStart ? 1 : -1, settings), ProjectPaths = defaultProject });
                else tasks.Add(task);
            }
            else if (operation == 1)
            {
                foreach (var t in tasks.Where(t => ids.Contains(t.Id)).ToArray())
                {
                    if (project) TemplateSchedule.DuplicateRow(plan, t.Id);
                    else tasks.Insert(tasks.FindIndex(r => r.Id == t.Id) + 1, TemplateSchedule.DuplicateTask(t, tasks));
                }
            }
            else if (operation == 2)
            {
                if (project)
                {
                    var candidate = plan.Select(r => r.Copy()).ToList();
                    TemplateSchedule.RemoveRows(candidate, ids, settings);
                    plan = candidate;
                }
                else
                {
                    tasks.RemoveAll(t => ids.Contains(t.Id));
                    foreach (var t in tasks) t.Previous.RemoveAll(ids.Contains);
                }
            }
            if (project) { TemplateSchedule.CheckEditedDates(plan, settings); oppositeDate = null; SyncGraph(); RefreshDraft(); } else Recalculate();
        }

        /// <summary>Переставляет строку только при однозначном логическом порядке.</summary>
        private void MoveRow(int direction)
        {
            if (project && plan.Count == 0) return;
            if (table.HasActiveFilters) { ThemedMessageBox.Show(this, "Снимите фильтры перед изменением порядка."); return; }
            if (table.IsSorted && !Confirm("Изменить логический порядок шаблона, независимо от сортировки?")) return;
            if (table.Current == null) return;
            long id = table.Current.Task.Id;
            if (project) Move(plan, plan.FindIndex(r => r.Task.Id == id), direction);
            else Move(template.Tasks, template.Tasks.FindIndex(t => t.Id == id), direction);
            if (project) SyncGraph();
            RefreshDraft();
        }
        /// <summary>Перестановка в пределах списка без изменения устойчивых ID.</summary>
        private static void Move<T>(List<T> rows, int index, int direction)
        {
            int target = index + direction;
            if (index < 0 || target < 0 || target >= rows.Count) return;
            T row = rows[index]; rows.RemoveAt(index); rows.Insert(target, row);
        }
        /// <summary>Синхронизирует модель порядка и графа с изменениями создаваемого проекта.</summary>
        private void SyncGraph() => template.Tasks = plan.Select(r => r.Task.Copy()).ToList();

        /// <summary>Получает ввод через существующие редакторы и проверяет изменение на копии.</summary>
        private void EditValue(TemplateTableRow[] rows, TemplateField field, TemplateTableRow source)
        {
            Safe(() =>
            {
                if (rows.Any(r => r.ReadOnly) || source?.ReadOnly == true) throw new InvalidDataException("Существующие задачи можно редактировать только в основном календаре.");
                if (plan.Count == 0 && (field == TemplateField.Start || field == TemplateField.Finish))
                    throw new InvalidDataException("Сначала рассчитайте даты проекта.");
                if (project && plan.Count == 0) throw new InvalidDataException("Сначала выберите направление расчёта.");
                var ids = rows.Select(r => r.Task.Id).ToArray();
                bool dateEdit = field == TemplateField.Start || field == TemplateField.Finish;
                var candidate = project || dateEdit ? plan.Select(r => r.Copy()).ToList() : template.Tasks.Select(t => new TemplatePlanRow { Task = t.Copy() }).ToList();
                var targets = candidate.Where(r => ids.Contains(r.Task.Id)).ToArray();
                TaskDateMode mode = TaskDateMode.KeepDays;
                string value = source == null ? ReadValue(rows, field, out mode) : field == TemplateField.Tags
                    ? TaskMetadata.TagText(source.Task.Tags) : TemplateTable.Text(source, field);
                if (value == null) return;
                foreach (var row in targets) ApplyValue(row, field, value, candidate, mode);
                if (project)
                {
                    foreach (var r in candidate) { r.Task.Placement = TemplatePlacement.Automatic; r.Task.Offset = 0; }
                    if (field == TemplateField.Previous || field == TemplateField.Dependency)
                    {
                        TemplateSchedule.Order(candidate.Select(r => r.Task).ToList());
                        var byId = candidate.ToDictionary(r => r.Task.Id);
                        foreach (var r in targets.Where(r => r.Task.Previous.Count > 0))
                        {
                            DateTime earliest = TaskMetadata.FirstWorkingAfter(r.Task.Previous.Max(id => byId[id].Finish), settings.Holidays);
                            if (r.Task.Mode != TaskDependencyMode.Soft || r.Start < earliest) r.Start = earliest;
                            r.Finish = TemplateSchedule.Shift(r.Start, r.Task.Days - 1, settings);
                        }
                    }
                    if (dateEdit || field == TemplateField.Offset)
                        TemplateSchedule.ReflowDateEdits(candidate, targets.Select(r => r.Task.Id), plan, Direction, AnchorDate, settings, allowBackward: true);
                    else if (field == TemplateField.Days || field == TemplateField.Previous || field == TemplateField.Dependency)
                        TemplateSchedule.Cascade(candidate, targets.Select(r => r.Task.Id), settings);
                    else TemplateSchedule.Order(candidate.Select(r => r.Task).ToList());
                    TemplateSchedule.CheckEditedDates(candidate, settings);
                    if ((dateEdit || field == TemplateField.Offset || field == TemplateField.Days || field == TemplateField.Previous || field == TemplateField.Dependency) &&
                        !ConfirmCascade(candidate, ids)) return;
                    oppositeDate = null;
                    plan = candidate; SyncGraph(); RefreshDraft();
                }
                else if (dateEdit)
                {
                    var model = template.Copy();
                    TemplateSchedule.ResolveDateEdits(model, targets, AnchorDate, Direction, settings);
                    if (model.Tasks.Any(t => t.Placement != template.Tasks.Single(o => o.Id == t.Id).Placement) &&
                        !Confirm("Для выбранных дат потребуется явная привязка к заданной границе проекта. Применить?")) return;
                    template = model; Recalculate();
                }
                else
                {
                    template.Tasks = candidate.Select(r => r.Task).ToList(); Recalculate();
                }
            });
        }

        /// <summary>Предупреждает о фактических изменениях связанных задач до замены текущего черновика.</summary>
        /// <param name="candidate">Полный независимый результат пересчёта.</param>
        /// <param name="ids">Задачи, которые пользователь редактировал явно.</param>
        private bool ConfirmCascade(List<TemplatePlanRow> candidate, long[] ids)
        {
            var before = plan.ToDictionary(r => r.Task.Id);
            var edited = new HashSet<long>(ids);
            var affected = candidate.Where(r => !edited.Contains(r.Task.Id) &&
                (r.Start != before[r.Task.Id].Start || r.Finish != before[r.Task.Id].Finish || r.Task.Days != before[r.Task.Id].Task.Days)).ToArray();
            if (affected.Length == 0) return true;
            string names = string.Join("\r\n", affected.Take(8).Select(r => "• " + r.Task.Name + ": " +
                TaskTableRow.DateText(r.Start) + " — " + TaskTableRow.DateText(r.Finish)));
            if (affected.Length > 8) names += "\r\nИ ещё " + (affected.Length - 8) + " задач.";
            return Confirm("Изменятся даты связанных задач (" + affected.Length + "). Их длительность сохраняется. " +
                "Смещение от заданной границы будет пересчитано.\r\n\r\n" + names + "\r\n\r\nПрименить изменения?");
        }

        /// <summary>Выбирает штатный или специфический редактор поля.</summary>
        private string ReadValue(TemplateTableRow[] rows, TemplateField field, out TaskDateMode mode)
        {
            var row = rows[0]; int count = rows.Length;
            mode = TaskDateMode.KeepDays;
            string initial = TemplateTable.Text(row, field);
            if (field == TemplateField.Tags)
            {
                using (var dialog = new TaskTagsEditor(taskFile, row.Task.Tags, true))
                    return dialog.ShowDialog(this) == DialogResult.OK ? TaskMetadata.TagText(dialog.Tags) : null;
            }
            if (field == TemplateField.Comment)
            {
                using (var dialog = new TaskCommentEditor(row.Task.Comment, true))
                    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Comment : null;
            }
            if (field == TemplateField.Dependency)
            {
                if (rows.Any(r => r.Task.Previous.Count == 0)) throw new InvalidDataException("Сначала выберите предшественников.");
                using (var dialog = new TaskCellEditor("Режим связи", TaskField.Dependency, initial, initial, Array.Empty<string>(), count))
                    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Value : null;
            }
            if (field == TemplateField.Color)
            {
                using (var dialog = new TaskColorPaletteForm(Color.FromArgb(row.Task.Argb)))
                { dialog.PositionBeforeShow(this); return dialog.ShowDialog(this) == DialogResult.OK ? TaskTableRow.ColorText(dialog.SelectedColor) : null; }
            }
            if (field == TemplateField.Project)
                return TaskProjectPaths.Choose(this, settings.Tree, initial, out string path) ? path : null;
            if (field == TemplateField.Previous || field == TemplateField.Placement)
                return ChooseRule(rows, field);
            TaskField actual;
            switch (field)
            {
                case TemplateField.Name: actual = TaskField.Name; break;
                case TemplateField.Person: actual = TaskField.Person; break;
                case TemplateField.Days: actual = project ? TaskField.Days : TaskField.Priority; break;
                case TemplateField.Start: actual = TaskField.Start; break;
                case TemplateField.Finish: actual = TaskField.Finish; break;
                default: actual = TaskField.Priority; break;
            }
            using (var dialog = new TaskCellEditor(field == TemplateField.Offset ? "Смещение, раб. дн." :
                field == TemplateField.Days ? "Рабочие дни" : field == TemplateField.Name ? "Наименование" :
                field == TemplateField.Person ? "Исполнитель" : field == TemplateField.Start ? "Начало" :
                field == TemplateField.Finish ? "Окончание" : "Приоритет", actual, initial, initial, persons, count, field == TemplateField.Person ? (Func<IWin32Window, string, Tuple<string, string[]>>)AddPerson : null,
                field == TemplateField.Offset ? (project ? TemplateTable.ProjectOffsetHint : TemplateTable.OffsetHint) : (field == TemplateField.Start || field == TemplateField.Finish) ? DateEditHint(row) : null))
                { if (dialog.ShowDialog(this) != DialogResult.OK) return null; mode = dialog.DateMode; return dialog.Value; }
        }
        /// <summary>Поясняет реальные ограничения редактируемой даты до выбора значения.</summary>
        /// <param name="row">Строка, для которой редактируется дата.</param>
        private string DateEditHint(TemplateTableRow row)
        {
            string linkHint = row.Task.Previous.Count == 0 ? "" : row.Task.Mode == TaskDependencyMode.Soft
                ? " Мягкая связь: допускается более позднее начало после всех предшественников."
                : " Начало — следующий рабочий день после последнего предшественника; пауза запрещена.";
            if (project) return (Direction == TemplateDirection.FromFinish ? "При изменении дат пересчитываются связанные задачи; заданное завершение проекта сохраняется." : "При изменении дат пересчитываются связанные задачи; заданное начало проекта сохраняется.") + linkHint;
            string primary = TaskTableRow.DateText(TemplateSchedule.Working(AnchorDate, Direction == TemplateDirection.FromStart ? 1 : -1, settings));
            if (row.Task.HasSoftOffset)
                return "Автоматическая мягкая связь. Изменение даты сохраняет правило и рабочий резерв после последнего предшественника." + linkHint;
            if (row.Task.Placement == TemplatePlacement.Automatic)
                return "Автоматическое размещение. Сохраняется, если выбранные даты воспроизводятся расчётом. Иначе предложена явная привязка. Заданная граница: " + primary + "." + linkHint;
            DateTime boundary = row.Task.Placement == TemplatePlacement.AfterStart
                ? (Direction == TemplateDirection.FromStart ? TemplateSchedule.Working(AnchorDate, 1, settings) : oppositeDate.Value)
                : (Direction == TemplateDirection.FromFinish ? TemplateSchedule.Working(AnchorDate, -1, settings) : oppositeDate.Value);
            return "Правило: " + TemplateTable.Placements[(int)row.Task.Placement] + ". Граница: " +
                TaskTableRow.DateText(boundary) + ". Меняются смещение и/или длительность; правило и связи сохраняются." + linkHint;
        }

        /// <summary>Явно добавляет исполнителя штатным диалогом и обновляет локальный справочник открытого проекта.</summary>
        private Tuple<string, string[]> AddPerson(IWin32Window owner, string initial)
        {
            try
            {
                if (Program.UserType != UserType.Admin || Maintenance.ShutdownRequested) return null;
                string file = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(taskFile)), Constants.PERSONS_BIN);
                using (var dialog = new fmAddPerson(file, initial))
                {
                    dialog.ShowDialog(owner);
                    if (dialog.CreatePerson != CreatePerson.yes) return null;
                    persons = dialog.SavedPersons.Persons.Select(p => p.PersonFamaly).ToArray();
                    PersonsChanged = true;
                    return Tuple.Create(dialog.GetPersonName(), persons);
                }
            }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
            { System.Diagnostics.Trace.TraceWarning(ex.ToString()); ThemedMessageBox.Show(this, ex.Message); return null; }
        }

        /// <summary>Выбор нескольких предшественников или способа размещения.</summary>
        private string ChooseRule(TemplateTableRow[] rows, TemplateField field)
        {
            if (field == TemplateField.Placement)
                using (var dialog = new TemplateRuleForm(rows[0].Task, Direction, oppositeDate.HasValue))
                    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Value : null;

            var all = project ? plan.Select(r => r.Task).ToList() : template.Tasks;
            var excluded = new HashSet<long>(rows.Select(r => r.Task.Id));
            var children = all.SelectMany(t => t.Previous.Select(id => new { id, t.Id })).ToLookup(x => x.id, x => x.Id);
            var queue = new Queue<long>(excluded);
            while (queue.Count > 0)
                foreach (long id in children[queue.Dequeue()]) if (excluded.Add(id)) queue.Enqueue(id);
            var visual = table.Items.Where(r => !r.ReadOnly).ToDictionary(r => r.Task.Id);
            var numbers = all.Select((t, i) => new { t.Id, Number = i + 1 }).ToDictionary(t => t.Id, t => t.Number);
            var choices = all.Select(t => visual.TryGetValue(t.Id, out TemplateTableRow row) ? row :
                new TemplateTableRow { Task = t, Number = numbers[t.Id], Previous = TemplateTable.PreviousText(t, numbers) });
            using (var dialog = new TemplatePredecessorForm(choices, rows[0].Task.Previous, excluded, project, settings.Tree))
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Value : null;
        }

        /// <summary>Применяет поле к копии строки, сохраняя семантику временных ключей.</summary>
        private void ApplyValue(TemplatePlanRow row, TemplateField field, string value, List<TemplatePlanRow> candidate, TaskDateMode mode)
        {
            var t = row.Task;
            switch (field)
            {
                case TemplateField.Tags: t.Tags = TaskMetadata.TagsFromText(value); break;
                case TemplateField.Comment: t.Comment = value; break;
                case TemplateField.Dependency:
                    t.Mode = t.Previous.Count == 0 ? TaskDependencyMode.Unspecified :
                        value == TaskMetadata.DependencyLabel(TaskDependencyMode.Hard) ? TaskDependencyMode.Hard : TaskDependencyMode.Soft;
                    if (t.Placement == TemplatePlacement.Automatic && !t.HasSoftOffset) t.Offset = 0;
                    break;
                case TemplateField.Name: t.Name = value.Trim(); break;
                case TemplateField.Person: t.Person = value.Trim(); break;
                case TemplateField.Priority: t.Priority = ParseNumber(value, false); break;
                case TemplateField.Color: t.Argb = ColorTranslator.FromHtml(value).ToArgb(); break;
                case TemplateField.Placement: t.Placement = (TemplatePlacement)Array.IndexOf(TemplateTable.Placements, value); if (t.Placement == TemplatePlacement.Automatic) t.Offset = 0; break;
                case TemplateField.Offset:
                    if (project) TemplateSchedule.MoveToOffset(row, ParseNumber(value, false), AnchorDate, Direction, settings);
                    else
                    {
                        if (t.Placement == TemplatePlacement.Automatic && !t.HasSoftOffset) throw new InvalidDataException(TemplateTable.OffsetHint);
                        t.Offset = ParseNumber(value, false);
                    }
                    break;
                case TemplateField.Previous:
                    t.Previous = string.IsNullOrWhiteSpace(value) ? new List<long>() : value.Split(new[] { ',', ';' }).Select(v =>
                    {
                        long n = ParseNumber(v, true);
                        if (n > candidate.Count) throw new InvalidDataException("Нет задачи с номером " + n);
                        return candidate[(int)n - 1].Task.Id;
                    }).ToList();
                    if (t.Previous.Count == 0) { t.Mode = TaskDependencyMode.Unspecified; if (t.Placement == TemplatePlacement.Automatic) t.Offset = 0; }
                    else if (t.Mode == TaskDependencyMode.Unspecified) t.Mode = TaskDependencyMode.Soft;
                    if (project && t.Previous.Count > 0) { t.Placement = TemplatePlacement.Automatic; t.Offset = 0; }
                    break;
                case TemplateField.Project: row.ProjectPaths = value; break;
                case TemplateField.Days:
                    if (project && mode == TaskDateMode.CalculateDays) t.Days = BatchTaskCreation.CountWorkingDays(row.Start, row.Finish, settings.Holidays);
                    else { t.Days = ParseNumber(value, true); if (project) row.Finish = TemplateSchedule.Shift(row.Start, t.Days - 1, settings); }
                    break;
                case TemplateField.Start:
                    if (!TaskColumnCriterion.TryDate(value, out DateTime first)) throw new InvalidDataException("Некорректная дата.");
                    row.Start = TemplateSchedule.Working(first, 1, settings);
                    if (mode == TaskDateMode.KeepOtherDate) { if (row.Start > row.Finish) throw new InvalidDataException("Начало позже окончания."); t.Days = BatchTaskCreation.CountWorkingDays(row.Start, row.Finish, settings.Holidays); }
                    else row.Finish = TemplateSchedule.Shift(row.Start, t.Days - 1, settings); break;
                case TemplateField.Finish:
                    if (!TaskColumnCriterion.TryDate(value, out DateTime last)) throw new InvalidDataException("Некорректная дата.");
                    row.Finish = TemplateSchedule.Working(last, -1, settings);
                    if (mode == TaskDateMode.KeepOtherDate) { if (row.Start > row.Finish) throw new InvalidDataException("Окончание раньше начала."); t.Days = BatchTaskCreation.CountWorkingDays(row.Start, row.Finish, settings.Holidays); }
                    else row.Start = TemplateSchedule.Shift(row.Finish, 1 - t.Days, settings); break;
            }
        }
        /// <summary>Проверка числового значения.</summary>
        private static long ParseNumber(string text, bool positive)
        {
            if (!long.TryParse(text, out long value) || value < (positive ? 1 : 0) || value > BatchTaskCreation.MaxEditorNumber)
                throw new InvalidDataException("Введите допустимое целое число.");
            return value;
        }

        /// <summary>Создаёт из полного черновика локальный табличный редактор выбранных календарных строк.</summary>
        /// <param name="owner">Родитель с согласованным снимком настроек и справочника.</param>
        /// <param name="source">Полный независимый календарный черновик.</param>
        /// <param name="ids">Видимые редактируемые строки.</param>
        /// <param name="real">Существующие задачи только для просмотра.</param>
        /// <param name="caption">Название диалога.</param>
        internal TemplateDraftForm(TemplateDraftForm owner, List<TemplatePlanRow> source, long[] ids, List<Task> real, string caption) : this()
        {
            taskFile = owner.taskFile; project = owner.project; settings = owner.settings; existing = owner.existing; persons = owner.persons;
            previewIds = new HashSet<long>(ids); previewExisting = real;
            InitializeTable(); Text = caption; header.Visible = actions.Visible = false;
            if (!project) { datesHost.Height = 119; datesFrame.Height = 86; dateNote.Visible = true; }
            calculationMode.Enabled = begin.Enabled = end.Enabled = false;
            SelectDirection(owner.Direction, owner.AnchorDate);
            template = owner.template.Copy(); template.Tasks = source.Select(r => r.Task.Copy()).ToList();
            plan = source.Select(r => r.Copy()).ToList();
            if (!project) Recalculate(); else RefreshDraft();
            ClientSize = new Size(1250, ids.Length + real.Count <= 1 ? 390 : 550);
            MinimumSize = new Size(1010, 330);
        }

        /// <summary>Существующие задачи не получают положительных ID и не входят в редактируемый граф.</summary>
        private IEnumerable<TemplateTableRow> ExistingPreviewRows()
        {
            foreach (var t in previewExisting)
            {
                var task = new TemplateTask { Id = -t.Number, Name = t.Name, Person = t.PersonFamaly,
                    Days = t.CountWorkingDays, Priority = t.Priority, Argb = t.Color.ToArgb(),
                    Tags = t.Tags.ToArray(), Comment = t.Comment, Mode = t.DependencyMode, Previous = t.Predecessors.ToList() };
                yield return new TemplateTableRow { Task = task, Number = t.Number, ReadOnly = true,
                    Previous = t.Predecessors.Count == 0 ? "" : TaskMetadata.PredecessorText(t.Predecessors), Check = "Существующая — только просмотр",
                    Plan = new TemplatePlanRow { Task = task, Start = t.DateStart, Finish = t.DateFinish,
                        ProjectPaths = TaskProjectPaths.Format(t.GetTreeProjects()) } };
            }
        }

        /// <summary>Открывает общую таблицу с теми же редакторами полей и передаёт независимый результат календарю.</summary>
        /// <param name="owner">Окно календаря, владелец модального диалога.</param>
        /// <param name="source">Полный черновик, не только его видимая часть.</param>
        /// <param name="ids">Устойчивые ключи выбранных черновых задач.</param>
        /// <param name="real">Существующие задачи только для чтения.</param>
        /// <param name="caption">Заголовок редактора.</param>
        /// <returns>Независимый план либо null при отмене.</returns>
        internal List<TemplatePlanRow> EditPreviewRows(IWin32Window owner, List<TemplatePlanRow> source, long[] ids, List<Task> real, string caption)
        {
            using (var dialog = new TemplateDraftForm(this, source, ids, real, caption))
            {
                var result = dialog.ShowDialog(owner);
                if (dialog.PersonsChanged) { PersonsChanged = true; persons = dialog.persons; }
                return result == DialogResult.OK ? dialog.plan : null;
            }
        }

        /// <summary>Открывает одну изолированную форму просмотра для обоих потребителей.</summary>
        private void Preview()
        {
            if (plan.Count == 0 || plan.Any(r => r.HasDateError)) { ThemedMessageBox.Show(this, "Сначала подготовьте корректный граф."); return; }
            using (var dialog = new TemplateCalendarForm(plan, existing.Tasks, persons, settings, AnchorDate, Direction, this))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (project) { plan = dialog.Plan; oppositeDate = null; SyncGraph(); RefreshDraft(); }
                else
                {
                    template.Tasks = dialog.Plan.Select(r => r.Task.Copy()).ToList();
                    Recalculate();
                }
            }
        }

        /// <summary>Подтверждение определяется владельцем формы; локальная таблица возвращает только копию.</summary>
        internal virtual void AcceptDraft()
        { if (previewIds != null) { DialogResult = DialogResult.OK; Close(); } }
    }
}
