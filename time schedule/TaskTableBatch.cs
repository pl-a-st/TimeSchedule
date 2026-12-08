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
    internal enum TaskField { Number, Name, Start, Finish, Days, Person, Previous, Project, Color, Status, Priority, Count }

    /// <summary>Строка черновика, независимая от состояния видимости и выделения таблицы.</summary>
    internal sealed class TaskTableRow
    {
        /// <summary>Редактируемые исходные значения; null в дополнительных полях означает сохранить существующее.</summary>
        internal readonly string[] Input;
        /// <summary>Значения при открытии, для отмены и обнаружения изменений.</summary>
        internal readonly string[] Initial;
        /// <summary>Исходная задача списка, null при импорте.</summary>
        internal readonly Task Original;
        /// <summary>Ревизия задачи при показе списка.</summary>
        internal readonly string Revision;
        /// <summary>Номер строки книги, 0 для списка.</summary>
        internal readonly int SourceRow;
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
            Input = (string[])values.Clone(); Initial = (string[])values.Clone();
            Original = original; SourceRow = source; Checked = source != 0;
            Revision = original == null ? null : TaskStore.Fingerprint(original);
            ResetDisplay();
        }

        /// <summary>Сбрасывает вычисленный предпросмотр, не меняя ввод.</summary>
        internal void ResetDisplay()
        {
            Before = (string[])Initial.Clone(); Display = (string[])Input.Clone(); Error = ""; Action = "";
        }

        /// <summary>Открывает задачу списка без изменения объекта календаря.</summary>
        internal static TaskTableRow FromTask(Task task) => new TaskTableRow(Values(task), task);

        /// <summary>Представляет все поля штатной задачи в общем формате.</summary>
        internal static string[] Values(Task task) => new[] {
            task.Number.ToString(), task.Name, DateText(task.DateStart), DateText(task.DateFinish),
            task.CountWorkingDays.ToString(), task.PersonFamaly, task.TaskNumberAfter.ToString(),
            TaskProjectPaths.Format(task.GetTreeProjects()), ColorText(task.Color),
            ((TaskStatusRus)task.Status).ToString().Replace('_', ' '), task.Priority.ToString() };

        /// <summary>Единый формат даты таблицы.</summary>
        internal static string DateText(DateTime date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        /// <summary>Исходный RGB, без преобразования темы.</summary>
        internal static string ColorText(Color color) => "#" + (color.ToArgb() & 0xffffff).ToString("X6");

        /// <summary>Создаёт редактируемую строку из независимо разобранных ячеек Excel.</summary>
        internal static TaskTableRow FromExcel(ExcelImportRow raw)
        {
            var values = new string[(int)TaskField.Count];
            Array.Copy(raw.Values, values, Math.Min(raw.Values.Length, 8));
            if (!raw.Errors.Any(e => e.StartsWith("C:"))) values[2] = DateText(raw.Spec.Start);
            else values[2] = "Ошибка даты: " + values[2];
            if (!raw.Errors.Any(e => e.StartsWith("D:"))) values[3] = DateText(raw.Spec.Finish);
            else values[3] = "Ошибка даты: " + values[3];
            if (raw.Errors.Any(e => e.StartsWith("B:"))) values[1] = "#ОШИБКА Excel";
            if (raw.Errors.Any(e => e.StartsWith("F:"))) values[5] = "#ОШИБКА Excel";
            return new TaskTableRow(values, source: raw.Row);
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
        internal static TaskTablePlan Prepare(string file, IEnumerable<TaskTableRow> input, bool import,
            ListTasks snapshot, ListPersons people, BatchSettings settings, Color defaultColor)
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
                foreach (var row in all.Where(r => !r.Checked))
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
                    long number = import ? Number(row.Input[0], true) : row.Original.Number;
                    if (number != 0)
                    {
                        if (requested.ContainsKey(number))
                        {
                            duplicated.Add(number);
                            requested[number].Row.Error = "Номер повторяется в пакете: " + number;
                            throw new InvalidDataException("Номер повторяется в пакете: " + number);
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
                { change.Row.Error = ex.Message; }
            }
            long next = existing.Keys.DefaultIfEmpty(0).Max();
            foreach (var change in plan.Changes.Where(c => c.Number == 0 && c.Row.Error.Length == 0))
            {
                if (next < 0 || next >= BatchTaskCreation.MaxEditorNumber)
                { change.Row.Error = "Нет свободного номера."; continue; }
                change.Number = ++next;
                change.Row.Display[0] = next.ToString();
            }
            foreach (var change in plan.Changes.Where(c => c.Row.Error.Length == 0))
                PrepareChange(change, import, requested, excluded, duplicated, existing, people, plan, defaultColor);
            ValidateGraph(plan, snapshot);
            return plan;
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
            try
            {
                string name = Text(v[1], "наименование"), person = Text(v[5], "исполнитель");
                var matches = people.Persons.Where(p => string.Equals(p.PersonFamaly?.Trim(), person,
                    StringComparison.OrdinalIgnoreCase)).ToList();
                if (matches.Count > 1) throw new InvalidDataException("Неоднозначный исполнитель: " + person);
                change.ExistingPerson = matches.Count == 1;
                if (change.ExistingPerson) person = matches[0].PersonFamaly;
                else
                {
                    string canonical = plan.NewPersons.FirstOrDefault(p => string.Equals(p, person, StringComparison.OrdinalIgnoreCase));
                    if (canonical != null) person = canonical;
                    else plan.NewPersons.Add(person);
                }
                DateTime start = Date(v[2]), finish = Date(v[3]);
                if (start > finish) throw new InvalidDataException("Начало позже окончания.");
                long days = BatchTaskCreation.CountWorkingDays(start, finish, plan.Settings.Holidays);
                if (days == 0 || (!string.IsNullOrWhiteSpace(v[4]) && Number(v[4]) != days))
                    throw new InvalidDataException("Проверьте число рабочих дней (" + days + ").");
                long previous = Number(v[6], true);
                if (previous != 0)
                {
                    if (import)
                    {
                        TaskTableChange target;
                        if (duplicated.Contains(previous)) throw new InvalidDataException("Неоднозначный номер в поле «Начать после №»: " + previous);
                        if (requested.TryGetValue(previous, out target) && target.Number != 0)
                            previous = target.Number;
                        else if (excluded.Contains(previous)) previous = 0;
                        else throw new InvalidDataException("Задача для поля «Начать после №» отсутствует в пакете: " + previous);
                    }
                    else if (!existing.ContainsKey(previous))
                        throw new InvalidDataException("Задача для поля «Начать после №» отсутствует в базе: " + previous);
                }
                if (previous == change.Number) throw new InvalidDataException("Ссылка задачи на саму себя.");
                string project = v[7] ?? (old == null ? "" : TaskProjectPaths.Format(old.GetTreeProjects()));
                var tree = old != null && project == TaskProjectPaths.Format(old.GetTreeProjects())
                    ? old.GetTreeProjects() : TaskProjectPaths.Build(plan.Settings.Tree, project);
                Color color = old == null ? defaultColor : old.Color;
                if (!string.IsNullOrWhiteSpace(v[8]) && (old == null || v[8] != TaskTableRow.ColorText(old.Color)))
                {
                    int rgb;
                    if (v[8].Length != 7 || v[8][0] != '#' ||
                        !int.TryParse(v[8].Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                        throw new InvalidDataException("Цвет должен быть в формате #RRGGBB.");
                    color = Color.FromArgb(unchecked((int)0xff000000) | rgb);
                }
                TaskStatus status = old == null ? TaskStatus.New : old.Status;
                if (!string.IsNullOrWhiteSpace(v[9]))
                {
                    TaskStatusRus rus;
                    if (!Enum.TryParse(v[9].Replace(' ', '_'), out rus) || !Enum.IsDefined(typeof(TaskStatusRus), rus))
                        throw new InvalidDataException("Недопустимый статус.");
                    status = (TaskStatus)rus;
                }
                long priority = string.IsNullOrWhiteSpace(v[10]) ? (old == null ? 1 : old.Priority) : Number(v[10], true);
                var desired = new Task(status, name, person, change.Number, previous, start, finish,
                    (finish - start).Days + 1, days, color, priority);
                desired.SetTreeProject(tree);
                change.Desired = desired;
                row.Display = TaskTableRow.Values(desired);
                if (old != null) row.Before = TaskTableRow.Values(old);
                change.Changed = old == null || !row.Display.SequenceEqual(row.Before);
                row.Action = old == null ? "Создание" : change.Changed ? "Изменение" : "Без изменений";
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException)
            { row.Error = ex.Message; }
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
        private static void ValidateGraph(TaskTablePlan plan, ListTasks snapshot)
        {
            var graph = snapshot.Tasks.ToDictionary(t => t.Number);
            var prepared = plan.Changes.Where(c => c.Desired != null && c.Row.Error.Length == 0).ToDictionary(c => c.Number);
            foreach (var c in prepared.Values) graph[c.Number] = c.Desired;
            var changed = prepared.Values.Where(c => c.Existing == null || c.Existing.TaskNumberAfter != c.Desired.TaskNumberAfter ||
                c.Existing.DateStart != c.Desired.DateStart || c.Existing.DateFinish != c.Desired.DateFinish).ToDictionary(c => c.Number);
            foreach (var task in graph.Values)
            {
                TaskTableChange own, predecessor;
                changed.TryGetValue(task.Number, out own);
                changed.TryGetValue(task.TaskNumberAfter, out predecessor);
                if (task.TaskNumberAfter == 0 || (own == null && predecessor == null)) continue;
                Task other;
                if (!graph.TryGetValue(task.TaskNumberAfter, out other) ||
                    task.DateStart < BatchTaskCreation.EarliestSuccessor(other.DateFinish, plan.Settings.Holidays))
                    (own ?? predecessor).Row.Error = "Нарушена дата зависимости задачи № " + task.Number + ".";
            }
            var done = new HashSet<long>();
            foreach (var c in changed.Values)
            {
                var visited = new HashSet<long>();
                long id = c.Number;
                Task node;
                while (id != 0 && !done.Contains(id) && graph.TryGetValue(id, out node))
                {
                    if (!visited.Add(id)) { c.Row.Error = "Циклическая зависимость."; break; }
                    id = node.TaskNumberAfter;
                }
                if (c.Row.Error.Length == 0) done.UnionWith(visited);
            }
        }

        /// <summary>Подтверждает ровно показанный план под штатными блокировками, сохраняя чужие изменения.</summary>
        /// <param name="plan">Подтверждённые пользователем значения и версии.</param>
        internal static BatchTaskResult Commit(TaskTablePlan plan)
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
                    var existing = tasks.Tasks.ToDictionary(t => t.Number);
                    foreach (var c in plan.Changes.Where(c => c.Existing == null))
                        if (existing.ContainsKey(c.Number)) throw new TaskConflictException("Номер " + c.Number + " занят. Повторите предпросмотр.");
                    ValidateGraph(plan, tasks);
                    if (!plan.Valid) throw new TaskConflictException("Зависимости изменились. Повторите предпросмотр.");
                    foreach (var c in plan.Changes.Where(c => c.Changed))
                        Apply(c, people, tasks, existing, result);
                }, expected, null, publishPersonsOnlyIfAdded: true);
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
                task.SetTaskNumberAfter((int)desired.TaskNumberAfter); task.SetTaskColor(desired.Color);
                task.SetTaskStatus(desired.Status); task.SetPriority((int)desired.Priority);
                if (TaskProjectPaths.Format(task.GetTreeProjects()) != TaskProjectPaths.Format(desired.GetTreeProjects()))
                    task.SetTreeProject(desired.GetTreeProjects());
            }
            result.Numbers.Add(c.Row.SourceRow == 0 ? c.Number : c.Row.SourceRow, c.Number);
            result.Tasks.Add(task);
        }
    }
}
