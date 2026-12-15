using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общие редактируемые поля таблицы, в порядке столбцов Excel A–H.</summary>
    internal enum TaskField
    {
        Number, Name, Start, Finish, Days, Person, Previous, Project, Color, Status, Priority, Tags, Comment, Dependency,
        Count = 14,
        /// <summary>Отдельный устойчивый ключ Excel полного списка; в таблице выводится через Previous.</summary>
        PreviousList = 15,
        /// <summary>Только экспорт: имя для показа, а не для идентификации при импорте.</summary>
        NameWithMainTag = 16,
        /// <summary>Только экспорт: до пяти последних фактических изменений сроков.</summary>
        RecentDateChanges = 17
    }

    /// <summary>Строка черновика, независимая от состояния видимости и выделения таблицы.</summary>
    internal sealed class TaskTableRow
    {
        /// <summary>Редактируемые исходные значения; null в дополнительных полях означает сохранить существующее.</summary>
        internal readonly string[] Input;
        /// <summary>Значения при открытии, для отмены и обнаружения изменений.</summary>
        internal readonly string[] Initial;
        /// <summary>Исходная задача списка, null при импорте.</summary>
        internal Task Original;
        /// <summary>Последняя реальная запись журнала того же снимка, не является редактируемым полем.</summary>
        internal DateJournalEntry LatestJournal;
        /// <summary>Ревизия задачи при показе списка.</summary>
        internal string Revision;
        /// <summary>Номер строки книги, 0 для списка.</summary>
        internal readonly int SourceRow;
        /// <summary>Явное назначение полного списка предшественников в профиле Excel.</summary>
        internal bool ImportAllPredecessors;
        /// <summary>Адреса назначенных ячеек источника по смысловым полям.</summary>
        internal string[] ExcelAddresses;
        /// <summary>Ошибки исходных ячеек, действуют до ручного исправления соответствующего поля.</summary>
        internal Dictionary<int, string> ExcelErrors;
        /// <summary>Поля, для которых обнаружены ошибки текущей проверки, включая участников конфликта.</summary>
        internal readonly HashSet<TaskField> ErrorFields = new HashSet<TaskField>();
        /// <summary>Значения, вычисленные в текущем предпросмотре, включая ручные пересчёты.</summary>
        internal readonly HashSet<TaskField> CalculatedFields = new HashSet<TaskField>();
        /// <summary>Поля, рассчитанные при редактировании черновика и сохранённые в Input.</summary>
        internal readonly HashSet<TaskField> CalculatedEdits = new HashSet<TaskField>();
        /// <summary>Флажок участия в импорте либо выбора для операций списка.</summary>
        internal bool Checked;
        /// <summary>Сравниваемые прежние и подготовленные значения, отдельно от ввода.</summary>
        internal string[] Before, Display;
        /// <summary>Действие и диагностические ошибки подготовленного плана.</summary>
        internal string Action = "", Error = "";
        /// <summary>Есть ли неподтверждённое изменение данных.</summary>
        internal bool Dirty => !Input.SequenceEqual(Initial);

        /// <summary>Создаёт независимые редактируемые значения и фиксирует исходную ревизию.</summary>
        /// <param name="values">Редактируемые поля, копируются в черновик.</param>
        /// <param name="original">Исходная задача базы или null для Excel.</param>
        /// <param name="source">Номер строки книги или 0 для списка.</param>
        internal TaskTableRow(string[] values, Task original = null, int source = 0)
        {
            Input = new string[(int)TaskField.Count];
            Array.Copy(values, Input, Math.Min(values.Length, Input.Length));
            Initial = (string[])Input.Clone();
            Original = original; SourceRow = source; Checked = source != 0;
            Revision = original == null ? null : TaskStore.Fingerprint(original);
            ResetDisplay();
        }

        /// <summary>Копирует черновик для независимой проверки области операции, сохраняя исходные данные Excel.</summary>
        internal TaskTableRow CopyDraft()
        {
            var copy = new TaskTableRow(Initial, Original, SourceRow) { Checked = Checked,
                ExcelAddresses = ExcelAddresses, ExcelErrors = ExcelErrors, ImportAllPredecessors = ImportAllPredecessors };
            copy.LatestJournal = LatestJournal;
            Array.Copy(Input, copy.Input, Input.Length);
            copy.CalculatedEdits.UnionWith(CalculatedEdits);
            return copy;
        }

        /// <summary>Переносит рассчитанные значения и диагностику независимого предпросмотра, не меняя ввод.</summary>
        /// <param name="checkedRow">Проверенная копия строки.</param>
        internal void CopyPreview(TaskTableRow checkedRow)
        {
            Before = checkedRow.Before; Display = checkedRow.Display; Error = checkedRow.Error; Action = checkedRow.Action;
            ErrorFields.Clear(); ErrorFields.UnionWith(checkedRow.ErrorFields);
            CalculatedFields.Clear(); CalculatedFields.UnionWith(checkedRow.CalculatedFields);
        }

        /// <summary>Сбрасывает вычисленный предпросмотр, не меняя ввод.</summary>
        internal void ResetDisplay()
        {
            Before = (string[])Initial.Clone(); Display = (string[])Input.Clone(); Error = ""; Action = "";
            ErrorFields.Clear(); CalculatedFields.Clear(); CalculatedFields.UnionWith(CalculatedEdits);
        }

        /// <summary>Добавляет короткую ошибку по одному логическому полю с адресами только участвующих ячеек.</summary>
        /// <param name="field">Основное поле, причина проверки.</param>
        /// <param name="message">Краткое объяснение причины.</param>
        /// <param name="related">Другие поля того же конфликта.</param>
        internal void Problem(TaskField field, string message, params TaskField[] related)
        {
            var fields = new[] { field }.Concat(related).Distinct().ToArray();
            ErrorFields.UnionWith(fields);
            string text = message.Trim().TrimEnd('.');
            if (SourceRow != 0)
            {
                string label = field == TaskField.Days ? "Раб. дни" :
                    (int)field < ExcelMapping.Labels.Length ? ExcelMapping.Labels[(int)field] :
                    field == TaskField.Color ? "Цвет" : field == TaskField.Status ? "Статус" : "Приоритет";
                var addresses = fields.OrderBy(f => f).Where(f => ExcelAddresses != null && (int)f < ExcelAddresses.Length)
                    .Select(f => ExcelAddresses[(int)f]).Where(a => !string.IsNullOrEmpty(a)).Distinct().ToArray();
                text = label + " — " + text + (addresses.Length == 0 ? "" : " — Яч: " + string.Join("; ", addresses));
            }
            Error += (Error.Length == 0 ? "" : " | ") + text;
        }

        /// <summary>Исходную ошибку Excel нужно устранить вводом, а не неявно замещать расчётом.</summary>
        internal bool HasSourceError(TaskField field) => ExcelErrors != null &&
            ExcelErrors.ContainsKey((int)field) && Input[(int)field] == Initial[(int)field] &&
            !CalculatedEdits.Contains(field);

        /// <summary>Открывает задачу списка без изменения объекта календаря.</summary>
        internal static TaskTableRow FromTask(Task task) => new TaskTableRow(Values(task), task);

        /// <summary>Представляет все поля штатной задачи в общем формате.</summary>
        internal static string[] Values(Task task) => new[] {
            task.Number.ToString(), task.Name, DateText(task.DateStart), DateText(task.DateFinish),
            task.CountWorkingDays.ToString(), task.PersonFamaly, TaskMetadata.PredecessorText(task.Predecessors),
            TaskProjectPaths.Format(task.GetTreeProjects()), ColorText(task.Color),
            ((TaskStatusRus)task.Status).ToString().Replace('_', ' '), task.Priority.ToString(),
            TaskMetadata.TagText(task.Tags), task.Comment, TaskMetadata.DependencyLabel(task.DependencyMode, task.Predecessors.Count != 0) };

        /// <summary>Единый формат даты таблицы.</summary>
        internal static string DateText(DateTime date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        /// <summary>Исходный RGB, без преобразования темы.</summary>
        internal static string ColorText(Color color) => "#" + (color.ToArgb() & 0xffffff).ToString("X6");

        /// <summary>Создаёт редактируемую строку из независимо разобранных ячеек Excel.</summary>
        internal static TaskTableRow FromExcel(ExcelImportRow raw)
        {
            var values = new string[(int)TaskField.Count];
            Array.Copy(raw.Values, values, Math.Min(raw.Values.Length, values.Length));
            if (raw.FieldErrors.ContainsKey(2)) values[2] = "Ошибка даты: " + values[2];
            else if (!string.IsNullOrWhiteSpace(values[2])) values[2] = DateText(raw.Spec.Start);
            if (raw.FieldErrors.ContainsKey(3)) values[3] = "Ошибка даты: " + values[3];
            else if (!string.IsNullOrWhiteSpace(values[3])) values[3] = DateText(raw.Spec.Finish);
            if (raw.FieldErrors.ContainsKey(1)) values[1] = "#ОШИБКА Excel";
            if (raw.FieldErrors.ContainsKey(5)) values[5] = "#ОШИБКА Excel";
            int all = (int)TaskField.PreviousList, previous = (int)TaskField.Previous;
            bool full = raw.Addresses.Length > all && raw.Addresses[all] != null;
            var addresses = (string[])raw.Addresses.Clone();
            var errors = new Dictionary<int, string>(raw.FieldErrors);
            int tags = (int)TaskField.Tags;
            if (values[tags] != null && !errors.ContainsKey(tags))
                try { values[tags] = TaskMetadata.TagText(TaskMetadata.TagsFromExcel(values[tags], raw.LegacyTagLines)); }
                catch (InvalidDataException ex) { errors[tags] = ex.Message; }
            if (full)
            {
                values[previous] = raw.Values[all];
                addresses[previous] = addresses[all];
                if (errors.TryGetValue(all, out string error)) { errors[previous] = error; errors.Remove(all); }
            }
            return new TaskTableRow(values, source: raw.Row) { ExcelAddresses = addresses, ExcelErrors = errors, ImportAllPredecessors = full };
        }
    }

    /// <summary>Подготовленный результат отдельной строки; хранит точный согласованный номер и версию.</summary>
    internal sealed class TaskTableChange
    {
        /// <summary>Исходная строка черновика.</summary>
        internal TaskTableRow Row;
        /// <summary>Целевой номер задачи; 0 до распределения.</summary>
        internal long Number;
        /// <summary>Существующая задача, на основе которой показаны изменения.</summary>
        internal Task Existing;
        /// <summary>Точная ревизия исходной задачи.</summary>
        internal string Revision;
        /// <summary>Подтверждаемая модель без изменения исходного объекта.</summary>
        internal Task Desired;
        /// <summary>Изменение требуется (включает создание).</summary>
        internal bool Changed;
        /// <summary>Исполнитель существовал в подтверждённом справочнике.</summary>
        internal bool ExistingPerson;
    }

    /// <summary>Снимок для предпросмотра и публикации в один HEAD.</summary>
    internal sealed class TaskTablePlan
    {
        /// <summary>Абсолютный путь конкретного хранилища.</summary>
        internal string File;
        /// <summary>Снимок календаря и дерева.</summary>
        internal BatchSettings Settings;
        /// <summary>Только участвующие строки.</summary>
        internal readonly List<TaskTableChange> Changes = new List<TaskTableChange>();
        /// <summary>Проверенный пакет без ошибок, в котором есть хотя бы одно действие.</summary>
        internal bool Valid => Changes.Count > 0 && Changes.All(c => c.Row.Error.Length == 0 && c.Desired != null);
        /// <summary>Новые исполнители, рассчитанные на момент предпросмотра.</summary>
        internal readonly HashSet<string> NewPersons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Справочник тегов, согласованный при явном подтверждении импорта; null для остальных операций.</summary>
        internal string[] ConfirmedTagCatalog;
    }

    /// <summary>Подготовка изменений импорта и списка с общими правилами валидации и конкурентной записи.</summary>
    internal static class TaskTableBatch
    {
        /// <summary>Разбирает номер; пустое поле допустимо, если разрешён ноль.</summary>
        private static long Number(string value, bool zero = false)
        {
            if (zero && string.IsNullOrWhiteSpace(value)) return 0;
            long number;
            if (!long.TryParse(value, out number) || number < (zero ? 0 : 1) || number > BatchTaskCreation.MaxEditorNumber)
                throw new InvalidDataException("Недопустимое целое число: " + value);
            return number;
        }

        /// <summary>Читает дату без скрытого времени.</summary>
        private static DateTime Date(string value)
        {
            DateTime date;
            if (!DateTime.TryParseExact(value, new[] { "d.M.yyyy", "yyyy-MM-dd", "dd.MM.yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date) ||
                date < DateTimePicker.MinimumDateTime || date > DateTimePicker.MaximumDateTime)
                throw new InvalidDataException("Некорректная дата: " + value);
            return date;
        }

        /// <summary>Изменение длительности пересчитывает конец по рабочему календарю.</summary>
        /// <param name="start">Начальная дата строкой.</param>
        /// <param name="days">Желаемое целое число рабочих дней.</param>
        /// <param name="settings">Календарь выбранного хранилища.</param>
        internal static string FinishForDays(string start, string days, BatchSettings settings)
        {
            DateTime date = Date(start);
            long count = Number(days);
            if (count > (DateTimePicker.MaximumDateTime - date).Days + 1L)
                throw new InvalidDataException("Длительность выходит за допустимый диапазон дат.");
            while (true)
            {
                if (BatchTaskCreation.IsWorkingDay(date, settings.Holidays) && --count == 0)
                    return TaskTableRow.DateText(date);
                if (date >= DateTimePicker.MaximumDateTime)
                    throw new InvalidDataException("Длительность выходит за допустимый диапазон дат.");
                date = date.AddDays(1);
            }
        }

        /// <summary>Планирует номера от максимума базы, сохраняя только подтверждённые совпадения номера и названия.</summary>
        /// <param name="file">Путь Tasks.bin определяет физическое хранилище.</param>
        /// <param name="input">Черновики всех строк, включая скрытые фильтром.</param>
        /// <param name="import">True — сопоставление Excel, false — обновление задач списка.</param>
        /// <param name="snapshot">Снимок всех задач выбранного хранилища.</param>
        /// <param name="people">Согласованный справочник исполнителей.</param>
        /// <param name="settings">Календарь и дерево на момент проверки.</param>
        /// <param name="defaultColor">Исходный RGB вновь создаваемой задачи.</param>
        /// <param name="removed">Удалённые из предпросмотра строки; их временные ключи нужны только для отвязки.</param>
        internal static TaskTablePlan Prepare(string file, IEnumerable<TaskTableRow> input, bool import,
            ListTasks snapshot, ListPersons people, BatchSettings settings, Color defaultColor,
            IEnumerable<TaskTableRow> removed = null)
        {
            var plan = new TaskTablePlan { File = file, Settings = settings };
            var existing = snapshot.Tasks.ToDictionary(t => t.Number);
            var all = input.ToList();
            foreach (var row in all)
            {
                row.ResetDisplay();
                if (import && !row.Checked) row.Action = "Исключена";
            }
            var excluded = new HashSet<long>();
            if (import)
                foreach (var row in all.Where(r => !r.Checked).Concat(removed ?? Enumerable.Empty<TaskTableRow>()))
                {
                    long id;
                    if (long.TryParse(row.Input[0], out id) && id > 0) excluded.Add(id);
                }
            foreach (var row in all.Where(r => import ? r.Checked : r.Dirty))
                plan.Changes.Add(new TaskTableChange { Row = row });
            var requested = new Dictionary<long, TaskTableChange>();
            var duplicated = new HashSet<long>();
            foreach (var change in plan.Changes)
            {
                try
                {
                    var row = change.Row;
                    if (import) ValidateImportDraft(row, settings);
                    if (row.HasSourceError(TaskField.Number)) continue;
                    long number = import ? Number(row.Input[0], true) : row.Original.Number;
                    if (number != 0)
                    {
                        if (requested.ContainsKey(number))
                        {
                            duplicated.Add(number);
                            requested[number].Row.Problem(TaskField.Number, "Повтор номера " + number);
                            throw new InvalidDataException("Повтор номера " + number);
                        }
                        requested.Add(number, change);
                    }
                    Task old;
                    if (number != 0 && existing.TryGetValue(number, out old))
                    {
                        if (!import || string.Equals(old.Name, (row.Input[1] ?? "").Trim(), StringComparison.Ordinal))
                        {
                            change.Existing = old; change.Number = number;
                            change.Revision = TaskStore.Fingerprint(old);
                            if (!import && row.Revision != change.Revision)
                                throw new TaskConflictException("Задача изменилась. Обновите список.");
                        }
                        else change.Number = 0;
                    }
                    else if (!import) throw new TaskConflictException("Задача удалена. Обновите список.");
                }
                catch (Exception ex) when (ex is InvalidDataException || ex is TaskConflictException)
                { change.Row.Problem(TaskField.Number, ex.Message); }
            }
            long next = existing.Keys.DefaultIfEmpty(0).Max();
            foreach (var change in plan.Changes.Where(c => c.Number == 0 && (import ? !c.Row.ErrorFields.Contains(TaskField.Number) : c.Row.Error.Length == 0)))
            {
                if (next < 0 || next >= BatchTaskCreation.MaxEditorNumber)
                { change.Row.Problem(TaskField.Number, "Нет свободного номера"); continue; }
                change.Number = ++next;
                change.Row.Display[0] = next.ToString();
            }
            foreach (var change in plan.Changes.Where(c => c.Row.Error.Length == 0))
                PrepareChange(change, import, requested, excluded, duplicated, existing, people, plan, defaultColor);
            ValidateGraph(plan, snapshot);
            return plan;
        }

        /// <summary>Проверяет все строки импорта, но сохраняет план и итоговые значения отмеченных строк.</summary>
        /// <param name="file">Физическое хранилище.</param>
        /// <param name="rows">Все строки Excel, независимо от флажков и фильтров.</param>
        /// <param name="snapshot">Согласованный снимок задач.</param>
        /// <param name="people">Согласованный справочник.</param>
        /// <param name="settings">Календарь и дерево проекта.</param>
        /// <param name="defaultColor">Штатный цвет задачи.</param>
        /// <param name="removed">Удалённые строки, не участвующие в проверке, только в разрешении ссылок.</param>
        internal static TaskTablePlan PrepareImportPreview(string file, IList<TaskTableRow> rows,
            ListTasks snapshot, ListPersons people, BatchSettings settings, Color defaultColor,
            IEnumerable<TaskTableRow> removed = null)
        {
            var plan = Prepare(file, rows, true, snapshot, people, settings, defaultColor, removed);
            if (rows.All(r => r.Checked)) return plan;
            var copies = rows.Select(r => r.CopyDraft()).ToArray();
            foreach (var copy in copies) copy.Checked = true;
            Prepare(file, copies, true, snapshot, people, settings, defaultColor, removed);
            for (int i = 0; i < rows.Count; i++)
                if (!rows[i].Checked)
                {
                    rows[i].CopyPreview(copies[i]);
                    rows[i].Display[0] = rows[i].Input[0];
                    rows[i].Display[6] = rows[i].Input[6];
                    rows[i].Before[0] = rows[i].Initial[0];
                    rows[i].Before[6] = rows[i].Initial[6];
                    rows[i].Action = "Исключена";
                }
            return plan;
        }

        /// <summary>Готовит независимый точный пакет видимых строк, не изменяя фильтруемые значения основного предпросмотра.</summary>
        /// <param name="file">Физическое хранилище.</param>
        /// <param name="rows">Все строки; в импорте нужны также ключи исключённых задач.</param>
        /// <param name="scope">Строки, доступные текущей операции.</param>
        /// <param name="import">Импорт или запись изменений списка.</param>
        /// <param name="snapshot">Согласованный снимок задач.</param>
        /// <param name="people">Согласованный справочник.</param>
        /// <param name="settings">Календарь и дерево проекта.</param>
        /// <param name="defaultColor">Штатный цвет задачи.</param>
        /// <param name="removed">Удалённые из предпросмотра строки, ключи для отвязки при импорте.</param>
        internal static TaskTablePlan PrepareScoped(string file, IEnumerable<TaskTableRow> rows, ISet<TaskTableRow> scope,
            bool import, ListTasks snapshot, ListPersons people, BatchSettings settings, Color defaultColor,
            IEnumerable<TaskTableRow> removed = null)
        {
            var copies = rows.Where(r => import || scope.Contains(r)).Select(r =>
            {
                var copy = r.CopyDraft();
                if (import) copy.Checked = r.Checked && scope.Contains(r);
                return copy;
            }).ToArray();
            return Prepare(file, copies, import, snapshot, people, settings, defaultColor, removed);
        }

        /// <summary>Проверяет исходный формат и полноту черновика, не препятствуя открытию и редактированию.</summary>
        /// <param name="row">Строка, уже сброшенная к исходному вводу.</param>
        /// <param name="settings">Рабочий календарь выбранного хранилища.</param>
        private static void ValidateImportDraft(TaskTableRow row, BatchSettings settings)
        {
            if (row.ExcelErrors != null)
                foreach (var error in row.ExcelErrors.OrderBy(e => e.Key))
                    if (row.HasSourceError((TaskField)error.Key)) row.Problem((TaskField)error.Key, error.Value);
            foreach (var field in new[] { TaskField.Name, TaskField.Person })
                if (!row.HasSourceError(field) && string.IsNullOrWhiteSpace(row.Input[(int)field]))
                    row.Problem(field, "Не заполнено");
            PrepareDates(row, settings);
        }

        /// <summary>Вычисляет ровно одно недостающее календарное поле из двух корректных, не исправляя противоречивый ввод.</summary>
        /// <param name="row">Исходный ввод и независимый предпросмотр.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static void PrepareDates(TaskTableRow row, BatchSettings settings)
        {
            var fields = new[] { TaskField.Start, TaskField.Finish, TaskField.Days };
            var missing = fields.Where(f => !row.HasSourceError(f) && string.IsNullOrWhiteSpace(row.Input[(int)f])).ToArray();
            bool broken = fields.Any(row.HasSourceError);
            DateTime start = default(DateTime), finish = default(DateTime);
            long days = 0;
            foreach (var field in fields.Where(f => !missing.Contains(f) && !row.HasSourceError(f)))
            {
                try
                {
                    if (field == TaskField.Start) start = Date(row.Input[(int)field]);
                    else if (field == TaskField.Finish) finish = Date(row.Input[(int)field]);
                    else days = Number(row.Input[(int)field]);
                }
                catch (InvalidDataException)
                {
                    row.Problem(field, field == TaskField.Days ? "Нужно целое число > 0" : "Неверная дата");
                    broken = true;
                }
            }
            if (missing.Length > 0 && (broken || missing.Length > 1))
            {
                row.Problem(missing[0], "Недостаточно данных", missing.Skip(1).ToArray());
                return;
            }
            if (broken) return;
            if (missing.Length == 1)
            {
                var field = missing[0];
                try
                {
                    if (field == TaskField.Start)
                        row.Display[(int)field] = TaskTableDates.StartForDays(TaskTableRow.DateText(finish), days.ToString(), settings);
                    else if (field == TaskField.Finish)
                        row.Display[(int)field] = FinishForDays(TaskTableRow.DateText(start), days.ToString(), settings);
                    else
                    {
                        if (start > finish) { row.Problem(TaskField.Finish, "Раньше начала", TaskField.Start); return; }
                        days = BatchTaskCreation.CountWorkingDays(start, finish, settings.Holidays);
                        if (days == 0) { row.Problem(TaskField.Days, "Нет рабочих дней", TaskField.Start, TaskField.Finish); return; }
                        row.Display[(int)field] = days.ToString(CultureInfo.InvariantCulture);
                    }
                    row.CalculatedFields.Add(field);
                }
                catch (InvalidDataException)
                {
                    row.Problem(field, "Расчёт вне диапазона дат", fields.Where(f => f != field).ToArray());
                }
                return;
            }
            if (start > finish) { row.Problem(TaskField.Finish, "Раньше начала", TaskField.Start); return; }
            long actual = BatchTaskCreation.CountWorkingDays(start, finish, settings.Holidays);
            if (actual == 0 || actual != days)
                row.Problem(TaskField.Days, actual == 0 ? "Нет рабочих дней" : "Ожидается " + actual, TaskField.Start, TaskField.Finish);
        }

        /// <summary>Валидирует поля, разрешает временные связи и формирует отображение прежнего и нового значения.</summary>
        /// <param name="change">Строка с уже распределённым целевым номером.</param>
        /// <param name="import">Признак временных ссылок Excel.</param>
        /// <param name="requested">Индекс исходных номеров включённых строк.</param>
        /// <param name="excluded">Номера исключённых строк.</param>
        /// <param name="duplicated">Неоднозначные исходные номера.</param>
        /// <param name="existing">Индекс задач базы.</param>
        /// <param name="people">Согласованный справочник.</param>
        /// <param name="plan">План для накопления новых исполнителей.</param>
        /// <param name="defaultColor">Цвет штатной новой задачи.</param>
        private static void PrepareChange(TaskTableChange change, bool import,
            Dictionary<long, TaskTableChange> requested, HashSet<long> excluded, HashSet<long> duplicated, Dictionary<long, Task> existing,
            ListPersons people, TaskTablePlan plan, Color defaultColor)
        {
            var row = change.Row; var v = row.Input; var old = change.Existing;
            TaskField field = TaskField.Name;
            try
            {
                string name = Text(v[1], "наименование");
                field = TaskField.Person;
                string person = Text(v[5], "исполнитель");
                var matches = people.Persons.Where(p => string.Equals(p.PersonFamaly?.Trim(), person,
                    StringComparison.OrdinalIgnoreCase)).ToList();
                if (matches.Count > 1) throw new InvalidDataException((import ? "Неоднозначный: " : "Неоднозначный исполнитель: ") + person);
                change.ExistingPerson = matches.Count == 1;
                if (change.ExistingPerson) person = matches[0].PersonFamaly;
                else
                {
                    string canonical = plan.NewPersons.FirstOrDefault(p => string.Equals(p, person, StringComparison.OrdinalIgnoreCase));
                    if (canonical != null) person = canonical;
                    else plan.NewPersons.Add(person);
                }
                field = TaskField.Start;
                DateTime start = Date(import ? row.Display[2] : v[2]);
                field = TaskField.Finish;
                DateTime finish = Date(import ? row.Display[3] : v[3]);
                if (start > finish) { row.Problem(field, "Раньше начала", TaskField.Start); return; }
                field = TaskField.Days;
                long days = import ? Number(row.Display[4]) : BatchTaskCreation.CountWorkingDays(start, finish, plan.Settings.Holidays);
                if (!import && (days == 0 || (!string.IsNullOrWhiteSpace(v[4]) && Number(v[4]) != days)))
                { row.Problem(field, "Проверьте число рабочих дней (" + days + ")", TaskField.Start, TaskField.Finish); return; }
                field = TaskField.Previous;
                long[] listPrevious;
                if (!import)
                    listPrevious = TaskMetadata.ParsePredecessors(v[6]);
                else if (v[6] == null)
                    listPrevious = old?.Predecessors.ToArray() ?? Array.Empty<long>();
                else
                {
                    bool full = row.ImportAllPredecessors || v[6].Contains(";");
                    long[] input = full ? TaskMetadata.ParsePredecessors(v[6]) :
                        (Number(v[6], true) == 0 ? Array.Empty<long>() : new[] { Number(v[6], true) });
                    var mapped = new List<long>();
                    foreach (long parent in input)
                    {
                        if (duplicated.Contains(parent)) throw new InvalidDataException("Неоднозначный № " + parent);
                        if (requested.TryGetValue(parent, out TaskTableChange target) && target.Number != 0)
                            mapped.Add(target.Number);
                        else if (!excluded.Contains(parent)) throw new InvalidDataException("Нет в пакете: № " + parent);
                    }
                    if (!full && old != null && old.Predecessors.Count > 1)
                    {
                        if (mapped.Count == 1 && mapped[0] == old.Predecessors[0])
                            mapped = old.Predecessors.ToList();
                        else throw new InvalidDataException("Для изменения нескольких связей откройте настройки импорта и назначьте поле «Начать после №» (полный список).");
                    }
                    listPrevious = mapped.ToArray();
                }
                foreach (long parent in listPrevious)
                {
                    if (parent == change.Number && (old == null || !old.Predecessors.Contains(parent)))
                        throw new InvalidDataException("Ссылка задачи на саму себя.");
                    if (!import && !existing.ContainsKey(parent) && (old == null || !old.Predecessors.Contains(parent)))
                        throw new InvalidDataException("Предшественник отсутствует в базе: № " + parent);
                }
                long previous = listPrevious.FirstOrDefault();
                field = TaskField.Project;
                string project = v[7] ?? (old == null ? "" : TaskProjectPaths.Format(old.GetTreeProjects()));
                var tree = old != null && project == TaskProjectPaths.Format(old.GetTreeProjects())
                    ? old.GetTreeProjects() : TaskProjectPaths.Build(plan.Settings.Tree, project);
                field = TaskField.Color;
                Color color = old == null ? defaultColor : old.Color;
                if (!string.IsNullOrWhiteSpace(v[8]) && (old == null || v[8] != TaskTableRow.ColorText(old.Color)))
                {
                    int rgb;
                    if (v[8].Length != 7 || v[8][0] != '#' ||
                        !int.TryParse(v[8].Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                        throw new InvalidDataException("Цвет должен быть в формате #RRGGBB.");
                    color = Color.FromArgb(unchecked((int)0xff000000) | rgb);
                }
                field = TaskField.Status;
                TaskStatus status = old == null ? TaskStatus.New : old.Status;
                if (!string.IsNullOrWhiteSpace(v[9]))
                {
                    TaskStatusRus rus;
                    if (!Enum.TryParse(v[9].Replace(' ', '_'), out rus) || !Enum.IsDefined(typeof(TaskStatusRus), rus))
                        throw new InvalidDataException("Недопустимый статус.");
                    status = (TaskStatus)rus;
                }
                field = TaskField.Priority;
                long priority = string.IsNullOrWhiteSpace(v[10]) ? (old == null ? 1 : old.Priority) : Number(v[10], true);
                var desired = new Task(status, name, person, change.Number, previous, start, finish,
                    (finish - start).Days + 1, days, color, priority);
                desired.SetTreeProject(tree);
                if (old != null) desired.CopyMetadataFrom(old, true);
                bool sameLinks = old != null && old.Predecessors.SequenceEqual(listPrevious);
                TaskDependencyMode dependency = old != null && old.Predecessors.Count > 0
                    ? old.DependencyMode : import ? TaskDependencyMode.Unspecified : TaskDependencyMode.Soft;
                if (v[(int)TaskField.Dependency] != null && (import || v[(int)TaskField.Dependency] != row.Initial[(int)TaskField.Dependency]))
                {
                    field = TaskField.Dependency;
                    dependency = TaskMetadata.ParseDependency(v[(int)TaskField.Dependency]);
                    if (listPrevious.Length == 0 && dependency != TaskDependencyMode.Unspecified)
                        throw new InvalidDataException("Режим связи требует предшественника.");
                }
                if (!sameLinks || old.DependencyMode != dependency)
                    desired.SetPredecessors(listPrevious, dependency);
                field = TaskField.Tags;
                if (v[(int)TaskField.Tags] != null) desired.SetTags(TaskMetadata.TagsFromText(v[(int)TaskField.Tags]));
                field = TaskField.Comment;
                if (v[(int)TaskField.Comment] != null) desired.SetComment(v[(int)TaskField.Comment]);
                change.Desired = desired;
                row.Display = TaskTableRow.Values(desired);
                if (old != null) row.Before = TaskTableRow.Values(old);
                change.Changed = old == null || !row.Display.SequenceEqual(row.Before);
                row.Action = old == null ? "Создание" : change.Changed ? "Изменение" : "Без изменений";
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException)
            { row.Problem(field, ex.Message); }
        }

        /// <summary>Отклоняет пустой текст и исходный маркер ошибки Excel.</summary>
        private static string Text(string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "#ОШИБКА Excel")
                throw new InvalidDataException("Проверьте поле: " + field);
            return value.Trim();
        }

        /// <summary>Проверяет затронутые связи и цепочки по итоговому графу, не меняя посторонние задачи.</summary>
        /// <param name="plan">Подготовленные значения и ошибки строк.</param>
        /// <param name="snapshot">Актуальный полный граф базы, в том числе невидимые задачи.</param>
        /// <param name="classify">Разрешить начальную классификацию в предпросмотре, но не менять подтверждённый режим при публикации.</param>
        private static void ValidateGraph(TaskTablePlan plan, ListTasks snapshot, bool classify = true)
        {
            var originals = snapshot.Tasks.ToDictionary(t => t.Number);
            var graph = new Dictionary<long, Task>(originals);
            var prepared = plan.Changes.Where(c => c.Desired != null && c.Row.Error.Length == 0).ToDictionary(c => c.Number);
            foreach (var c in prepared.Values) graph[c.Number] = c.Desired;
            foreach (var c in prepared.Values)
            {
                Task task = c.Desired;
                bool newLinks = c.Existing == null || !c.Existing.Predecessors.SequenceEqual(task.Predecessors);
                bool dateChange = c.Existing != null && (c.Existing.DateStart != task.DateStart || c.Existing.DateFinish != task.DateFinish);
                if (classify && task.DependencyMode == TaskDependencyMode.Unspecified && (newLinks || dateChange ||
                    c.Existing != null && c.Existing.DependencyMode != task.DependencyMode) &&
                    task.Predecessors.Count != 0 && task.Predecessors.All(n => (newLinks ? graph : originals).ContainsKey(n)))
                {
                    DateTime finish = task.Predecessors.Max(n => (newLinks ? graph : originals)[n].DateFinish);
                    if (finish >= DateTimePicker.MaximumDateTime.Date) continue;
                    DateTime earliest = TaskMetadata.FirstWorkingAfter(finish, plan.Settings.Holidays);
                    DateTime start = newLinks || c.Existing.DependencyMode != task.DependencyMode ? task.DateStart : c.Existing.DateStart;
                    if (start >= earliest)
                    {
                        task.SetPredecessors(task.Predecessors, start == earliest ? TaskDependencyMode.Hard : TaskDependencyMode.Soft);
                        c.Row.Display = TaskTableRow.Values(task);
                        c.Changed = c.Existing == null || !c.Row.Display.SequenceEqual(c.Row.Before);
                    }
                }
            }
            var changed = prepared.Values.Where(c => c.Existing == null || !c.Existing.Predecessors.SequenceEqual(c.Desired.Predecessors) || c.Existing.DependencyMode != c.Desired.DependencyMode ||
                c.Existing.DateStart != c.Desired.DateStart || c.Existing.DateFinish != c.Desired.DateFinish).ToDictionary(c => c.Number);
            if (changed.Count == 0) return;
            try
            {
                var dependencyGraph = TaskDependencyGraph.ForDateChanges(graph.Values, changed.Keys);
                foreach (TaskDependencyDateChange date in dependencyGraph.Calculate(changed.Keys, plan.Settings.Holidays))
                {
                    foreach (var c in changed.Values)
                        c.Row.Problem(TaskField.Previous, "Требуется пересчёт зависимой задачи № " + date.Number, TaskField.Start);
                    break;
                }
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException || ex is InvalidOperationException)
            {
                foreach (var c in changed.Values) c.Row.Problem(TaskField.Previous, ex.Message, TaskField.Start);
            }
        }

        /// <summary>Подтверждает ровно показанный план под штатными блокировками, сохраняя чужие изменения.</summary>
        /// <param name="plan">Подтверждённые пользователем значения и версии.</param>
        /// <param name="intent">Согласованная причина и состав записи истории.</param>
        internal static BatchTaskResult Commit(TaskTablePlan plan, DateJournalIntent intent = null)
        {
            var result = new BatchTaskResult();
            try
            {
                if (!plan.Valid) throw new InvalidDataException("Проверьте ошибки в таблице.");
                var expected = plan.Changes.Where(c => c.Existing != null).ToDictionary(c => c.Number, c => c.Revision);
                if (!plan.Changes.Any(c => c.Changed))
                { result.Status = BatchPublicationStatus.Published; return result; }
                TaskStore.UpdatePersonsAndTasks(plan.File, (people, tasks) =>
                {
                    plan.Settings.Verify();
                    if (plan.ConfirmedTagCatalog != null && !plan.ConfirmedTagCatalog.SequenceEqual(tasks.TagCatalog))
                        throw new TaskConflictException("Справочник тегов изменился. Обновите проверку импорта.");
                    var existing = tasks.Tasks.ToDictionary(t => t.Number);
                    foreach (var c in plan.Changes.Where(c => c.Existing == null))
                        if (existing.ContainsKey(c.Number)) throw new TaskConflictException("Номер " + c.Number + " занят. Повторите предпросмотр.");
                    ValidateGraph(plan, tasks, false);
                    if (!plan.Valid) throw new TaskConflictException("Зависимости изменились. Повторите предпросмотр.");
                    foreach (var c in plan.Changes.Where(c => c.Changed))
                        Apply(c, people, tasks, existing, result);
                }, expected, null, publishPersonsOnlyIfAdded: true, intent: intent);
                result.Status = BatchPublicationStatus.Published;
            }
            catch (BatchPublicationException ex) { result.Status = ex.Status; result.Error = ex; }
            catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is AccessViolationException) &&
                !(ex is StackOverflowException) && !(ex is System.Threading.ThreadAbortException))
            { result.Error = ex; }
            return result;
        }

        /// <summary>Применяет только поля задачи, оставляя прежние внутренние данные и незатронутые ссылки.</summary>
        /// <param name="c">Подготовленная строка с точным номером.</param>
        /// <param name="people">Справочник под блокировкой.</param>
        /// <param name="tasks">Список задач под блокировкой.</param>
        /// <param name="existing">Индекс существующих задач.</param>
        /// <param name="result">Накопитель подтверждаемых номеров и новых лиц.</param>
        private static void Apply(TaskTableChange c, ListPersons people, ListTasks tasks,
            Dictionary<long, Task> existing, BatchTaskResult result)
        {
            Task desired = c.Desired;
            var matches = people.Persons.Where(p => string.Equals(p.PersonFamaly?.Trim(), desired.PersonFamaly,
                StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count > 1 || (c.ExistingPerson && matches.Count == 0) ||
                (matches.Count == 1 && matches[0].PersonFamaly != desired.PersonFamaly))
                throw new TaskConflictException("Исполнитель изменился. Повторите предпросмотр.");
            if (matches.Count == 0)
            {
                people.AddPerson(new Person(desired.PersonFamaly)); result.NewPersons.Add(desired.PersonFamaly);
            }
            Task task;
            if (!existing.TryGetValue(c.Number, out task))
            { tasks.AddTask(desired); task = desired; }
            else
            {
                task.SetTaskName(desired.Name); task.SetPersonFamaly(desired.PersonFamaly);
                if (task.DateStart != desired.DateStart || task.DateFinish != desired.DateFinish ||
                    task.CountWorkingDays != desired.CountWorkingDays)
                    task.ApplyVerifiedDateRange(desired.DateStart, desired.DateFinish, desired.CountWorkingDays);
                task.CopyMetadataFrom(desired, true); task.SetTaskColor(desired.Color);
                task.SetTaskStatus(desired.Status); task.SetPriority((int)desired.Priority);
                if (TaskProjectPaths.Format(task.GetTreeProjects()) != TaskProjectPaths.Format(desired.GetTreeProjects()))
                    task.SetTreeProject(desired.GetTreeProjects());
            }
            result.Numbers.Add(c.Row.SourceRow == 0 ? c.Number : c.Row.SourceRow, c.Number);
            result.Tasks.Add(task);
        }
    }
}
