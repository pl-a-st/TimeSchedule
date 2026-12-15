using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Способ согласования двух границ и длительности при изменении даты.</summary>
    internal enum TaskDateMode { KeepDays, KeepOtherDate, CalculateDays }

    /// <summary>Пакетное редактирование дат и каскад связей на независимых черновиках.</summary>
    internal static class TaskTableDates
    {
        /// <summary>Применяет ввод одновременно ко всей группе, затем пересчитывает связанные задачи в порядке графа.</summary>
        /// <param name="items">Все строки таблицы, включая скрытые фильтром.</param>
        /// <param name="targets">Строки, отмеченные пользователем или одна активная.</param>
        /// <param name="field">Индекс редактируемого поля.</param>
        /// <param name="value">Новое значение редактора.</param>
        /// <param name="mode">Способ расчёта даты.</param>
        /// <param name="import">Использовать временные ключи Excel и исключать выключенные строки.</param>
        /// <param name="snapshot">Согласованный снимок базы для связей списка за пределами текущего исполнителя.</param>
        /// <param name="settings">Рабочий календарь проекта.</param>
        /// <param name="visible">Допустимые строки текущей таблицы; null означает отсутствие ограничения фильтрами.</param>
        /// <returns>Дополнительные строки списка, перенесённые расчётом зависимостей.</returns>
        internal static TaskTableRow[] Edit(IList<TaskTableRow> items, TaskTableRow[] targets, int field, string value,
            TaskDateMode mode, bool import, ListTasks snapshot, BatchSettings settings, ISet<TaskTableRow> visible = null)
        {
            var staged = new Dictionary<TaskTableRow, string[]>();
            foreach (var row in targets)
            {
                bool dateField = field == (int)TaskField.Start || field == (int)TaskField.Finish || field == (int)TaskField.Days;
                if ((!dateField || !import && mode != TaskDateMode.CalculateDays) &&
                    (row.Input[field] ?? row.Display[field] ?? "") == value) continue;
                var v = (string[])row.Input.Clone();
                v[field] = value;
                if (dateField)
                {
                    if (import) AdjustImport(row, v, (TaskField)field, mode, settings);
                    else Adjust(v, row.Input, (TaskField)field, mode, settings);
                }
                if (!v.SequenceEqual(row.Input) || (dateField && mode == TaskDateMode.CalculateDays))
                    staged.Add(row, v);
            }
            if (field == (int)TaskField.Number && import && targets.Length == 1 && staged.Count == 1)
                RemapNumber(items, targets[0], staged, value);
            if (staged.Count > 0 && (field == (int)TaskField.Start || field == (int)TaskField.Finish || field == (int)TaskField.Days ||
                field == (int)TaskField.Previous || field == (int)TaskField.Dependency))
                Cascade(items, staged, import, snapshot, settings);
            var existing = new HashSet<TaskTableRow>(items);
            if (visible != null && staged.Keys.Any(r => existing.Contains(r) && !visible.Contains(r)))
                throw new InvalidDataException("Изменение затрагивает скрытые связанные задачи. Снимите соответствующие фильтры и повторите операцию.");
            var added = staged.Keys.Where(r => !existing.Contains(r)).ToArray();
            foreach (var pair in staged)
            {
                if (import)
                {
                    foreach (var dateField in new[] { TaskField.Start, TaskField.Finish, TaskField.Days })
                    {
                        bool explicitEdit = targets.Contains(pair.Key) && field == (int)dateField &&
                            !(dateField == TaskField.Days && mode == TaskDateMode.CalculateDays);
                        if (explicitEdit) pair.Key.CalculatedEdits.Remove(dateField);
                        else if (pair.Key.Input[(int)dateField] != pair.Value[(int)dateField] ||
                            targets.Contains(pair.Key) && dateField == TaskField.Days && mode == TaskDateMode.CalculateDays)
                            pair.Key.CalculatedEdits.Add(dateField);
                    }
                }
                Array.Copy(pair.Value, pair.Key.Input, pair.Value.Length);
            }
            return added;
        }

        /// <summary>Переносит временные ссылки Excel при индивидуальном изменении уникального исходного номера.</summary>
        /// <param name="items">Полный список черновиков.</param>
        /// <param name="row">Строка с изменённым временным ключом.</param>
        /// <param name="staged">Изменения до подтверждения целостности.</param>
        /// <param name="value">Новый ключ.</param>
        private static void RemapNumber(IList<TaskTableRow> items, TaskTableRow row,
            Dictionary<TaskTableRow, string[]> staged, string value)
        {
            long oldId = Id(row.Input[0]), newId = Id(value);
            if (oldId <= 0 || newId <= 0 || items.Any(r => r != row && Id(r.Input[0]) == oldId)) return;
            foreach (var other in items.Where(r => DraftParents(r.Input[6]).Contains(oldId)))
            {
                string[] v;
                if (!staged.TryGetValue(other, out v)) staged.Add(other, v = (string[])other.Input.Clone());
                v[6] = TaskMetadata.PredecessorText(DraftParents(v[6]).Select(id => id == oldId ? newId : id));
            }
        }

        /// <summary>Согласует дату и длительность до применения в строке.</summary>
        /// <param name="v">Новые значения черновика.</param>
        /// <param name="before">Значения до изменения.</param>
        /// <param name="field">Редактируемая граница или длительность.</param>
        /// <param name="mode">Способ пересчёта.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static void Adjust(string[] v, string[] before, TaskField field, TaskDateMode mode, BatchSettings settings)
        {
            if (field == TaskField.Days && mode != TaskDateMode.CalculateDays)
            {
                v[3] = TaskTableBatch.FinishForDays(v[2], v[4], settings);
                return;
            }
            if (mode == TaskDateMode.KeepOtherDate || mode == TaskDateMode.CalculateDays)
            {
                DateTime start = Date(v[2]), finish = Date(v[3]);
                if (start > finish) throw new InvalidDataException("Начало позже окончания. Выберите другой способ пересчёта.");
                long days = BatchTaskCreation.CountWorkingDays(start, finish, settings.Holidays);
                if (days == 0) throw new InvalidDataException("В выбранном диапазоне нет рабочих дней.");
                v[4] = days.ToString(CultureInfo.InvariantCulture);
                return;
            }
            string duration = Duration(before, settings);
            if (field == TaskField.Start) v[3] = TaskTableBatch.FinishForDays(v[2], duration, settings);
            else v[2] = StartForDays(v[3], duration, settings);
            v[4] = duration;
        }

        /// <summary>Подставляет рассчитанные ранее границы только там, где исходник действительно пуст.</summary>
        /// <param name="row">Черновик и последний предпросмотр.</param>
        private static string[] EffectiveDates(TaskTableRow row)
        {
            var values = (string[])row.Input.Clone();
            foreach (var field in new[] { TaskField.Start, TaskField.Finish, TaskField.Days })
                if (string.IsNullOrWhiteSpace(values[(int)field]) && row.CalculatedFields.Contains(field))
                    values[(int)field] = row.Display[(int)field];
            return values;
        }

        /// <summary>Позволяет поэтапно заполнять неполный импорт, пересчитывая поля только при достаточности данных.</summary>
        /// <param name="row">Черновик до редактирования.</param>
        /// <param name="v">Новый ввод в выбранном поле.</param>
        /// <param name="field">Редактируемое поле.</param>
        /// <param name="mode">Выбранный способ пересчёта.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static void AdjustImport(TaskTableRow row, string[] v, TaskField field, TaskDateMode mode, BatchSettings settings)
        {
            var before = EffectiveDates(row);
            string start = field == TaskField.Start ? v[2] : before[2];
            string finish = field == TaskField.Finish ? v[3] : before[3];
            bool hasStart = TaskColumnCriterion.TryDate(start, out DateTime first);
            bool hasFinish = TaskColumnCriterion.TryDate(finish, out DateTime last);
            if (field == TaskField.Days && mode != TaskDateMode.CalculateDays)
            {
                if (Id(v[4]) <= 0 || Id(v[4]) > BatchTaskCreation.MaxEditorNumber) return;
                if (hasStart) { v[2] = start; v[3] = TaskTableBatch.FinishForDays(start, v[4], settings); }
                else if (hasFinish) { v[3] = finish; v[2] = StartForDays(finish, v[4], settings); }
                return;
            }
            if (mode == TaskDateMode.CalculateDays || mode == TaskDateMode.KeepOtherDate)
            {
                if (hasStart && hasFinish && first <= last)
                {
                    long count = BatchTaskCreation.CountWorkingDays(first, last, settings.Holidays);
                    if (count > 0) { v[2] = start; v[3] = finish; v[4] = count.ToString(CultureInfo.InvariantCulture); return; }
                }
                if (mode == TaskDateMode.CalculateDays) v[4] = "";
                return;
            }
            string duration = before[4];
            if (string.IsNullOrWhiteSpace(duration) && TaskColumnCriterion.TryDate(before[2], out DateTime oldStart) &&
                TaskColumnCriterion.TryDate(before[3], out DateTime oldFinish) && oldStart <= oldFinish)
                duration = BatchTaskCreation.CountWorkingDays(oldStart, oldFinish, settings.Holidays).ToString(CultureInfo.InvariantCulture);
            if (Id(duration) <= 0 || Id(duration) > BatchTaskCreation.MaxEditorNumber) return;
            if (field == TaskField.Start && hasStart) v[3] = TaskTableBatch.FinishForDays(start, duration, settings);
            else if (field == TaskField.Finish && hasFinish) v[2] = StartForDays(finish, duration, settings);
            v[4] = duration;
        }

        /// <summary>Считает начало назад по календарю при сохранении длительности.</summary>
        /// <param name="finish">Дата окончания.</param>
        /// <param name="days">Сохраняемая длительность.</param>
        /// <param name="settings">Рабочий календарь.</param>
        internal static string StartForDays(string finish, string days, BatchSettings settings)
        {
            DateTime date = Date(finish);
            long count = Id(days);
            if (count <= 0 || count > BatchTaskCreation.MaxEditorNumber)
                throw new InvalidDataException("Укажите положительное число рабочих дней.");
            if (count > (date - DateTimePicker.MinimumDateTime).Days + 1L)
                throw new InvalidDataException("Длительность выходит за допустимый диапазон дат.");
            while (true)
            {
                if (BatchTaskCreation.IsWorkingDay(date, settings.Holidays) && --count == 0)
                    return TaskTableRow.DateText(date);
                if (date <= DateTimePicker.MinimumDateTime)
                    throw new InvalidDataException("Длительность выходит за допустимый диапазон дат.");
                date = date.AddDays(-1);
            }
        }

        /// <summary>Восстанавливает длительность черновика из ввода или его дат, если число не задано.</summary>
        /// <param name="v">Значения черновика.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static string Duration(string[] v, BatchSettings settings)
        {
            long days = string.IsNullOrWhiteSpace(v[4]) ?
                BatchTaskCreation.CountWorkingDays(Date(v[2]), Date(v[3]), settings.Holidays) : Id(v[4]);
            if (days <= 0 || days > BatchTaskCreation.MaxEditorNumber)
                throw new InvalidDataException("Не удалось определить число рабочих дней. Проверьте длительность задачи.");
            return days.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Строит зависимости по исходным уникальным ключам, а не по визуальному порядку строк.</summary>
        /// <param name="items">Все загруженные строки.</param>
        /// <param name="staged">Подготовленные изменения.</param>
        /// <param name="import">Использовать ключи книги.</param>
        /// <param name="snapshot">Полный снимок базы для списка.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static void Cascade(IList<TaskTableRow> items, Dictionary<TaskTableRow, string[]> staged,
            bool import, ListTasks snapshot, BatchSettings settings)
        {
            if (!import)
            {
                CascadeList(items, staged, snapshot, settings);
                return;
            }
            var known = items.Where(r => r.Checked).GroupBy(r => Id(r.Input[0]))
                .Where(g => g.Key > 0 && g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
            var oldTasks = snapshot == null ? new Dictionary<long, Task>() : snapshot.Tasks.ToDictionary(t => t.Number);
            var parents = known.ToDictionary(p => p.Key, p => ImportParents(p.Value, known, oldTasks));
            // Используем staged при изменении ссылок в редакторе, а не их предыдущий текст.
            foreach (var p in known.Where(p => staged.ContainsKey(p.Value)))
                if (staged[p.Value][6] != p.Value.Input[6]) parents[p.Key] = DraftParents(staged[p.Value][6]);
            var incoming = parents.ToDictionary(p => p.Key, p => p.Value.Count(known.ContainsKey));
            var children = parents.SelectMany(p => p.Value.Where(known.ContainsKey).Select(id => new { Parent = id, Child = p.Key }))
                .ToLookup(x => x.Parent, x => x.Child);
            var queue = new Queue<long>(incoming.Where(p => p.Value == 0).Select(p => p.Key));
            var changed = new HashSet<long>();
            while (queue.Count > 0)
            {
                long id = queue.Dequeue();
                TaskTableRow row = known[id];
                bool editedLink = staged.TryGetValue(row, out string[] draft) &&
                    (draft[6] != row.Input[6] || draft[(int)TaskField.Dependency] != row.Input[(int)TaskField.Dependency]);
                if (editedLink || parents[id].Any(changed.Contains))
                {
                    var finishes = new List<DateTime>();
                    foreach (long parent in parents[id].Where(known.ContainsKey))
                    {
                        var parentRow = known[parent];
                        var values = staged.TryGetValue(parentRow, out string[] candidate) ? candidate : EffectiveDates(parentRow);
                        if (TaskColumnCriterion.TryDate(values[3], out DateTime finish)) finishes.Add(finish);
                    }
                    if (finishes.Count != 0)
                    {
                        string mode = (draft ?? row.Input)[(int)TaskField.Dependency];
                        TaskDependencyMode dependency = string.IsNullOrWhiteSpace(mode)
                            ? (oldTasks.TryGetValue(id, out Task old) && old.Name == (row.Input[1] ?? "").Trim()
                                ? old.DependencyMode : row.ImportAllPredecessors ? TaskDependencyMode.Soft : TaskDependencyMode.Hard)
                            : TaskMetadata.ParseDependency(mode);
                        ShiftChild(row, staged, finishes.Max(), settings, true, dependency);
                    }
                }
                if (staged.TryGetValue(row, out string[] v) && EffectiveDates(row)[3] != v[3]) changed.Add(id);
                foreach (long child in children[id]) if (--incoming[child] == 0) queue.Enqueue(child);
            }
            if (known.Any(p => incoming[p.Key] > 0 && staged.ContainsKey(p.Value)))
                throw new InvalidDataException("Пересчёт невозможен: в цепочке задач есть циклическая зависимость.");
        }

        /// <summary>Применяет общий граф к черновикам списка, сохраняя резерв нежёстких связей и полные списки предшественников.</summary>
        /// <param name="items">Все строки окна, включая скрытые.</param>
        /// <param name="staged">Подтверждённое изменение в независимом черновике.</param>
        /// <param name="snapshot">Полный исходный снимок проекта.</param>
        /// <param name="settings">Календарь проекта.</param>
        private static void CascadeList(IList<TaskTableRow> items, Dictionary<TaskTableRow, string[]> staged,
            ListTasks snapshot, BatchSettings settings)
        {
            var rows = items.ToDictionary(r => r.Original.Number);
            var models = new Dictionary<long, Task>();
            var originals = snapshot.Tasks.ToDictionary(t => t.Number);
            foreach (Task original in snapshot.Tasks)
            {
                rows.TryGetValue(original.Number, out TaskTableRow row);
                string[] v = row == null ? null : staged.TryGetValue(row, out string[] draft) ? draft : row.Input;
                bool datesUnchanged = v == null || v[2] == TaskTableRow.DateText(original.DateStart) &&
                    v[3] == TaskTableRow.DateText(original.DateFinish) && Id(v[4]) == original.CountWorkingDays;
                DateTime start = datesUnchanged ? original.DateStart : Date(v[2]);
                DateTime finish = datesUnchanged ? original.DateFinish : Date(v[3]);
                if (!datesUnchanged && start > finish) throw new InvalidDataException("Начало задачи позже окончания: № " + original.Number);
                long[] previous = v == null ? original.Predecessors.ToArray() : TaskMetadata.ParsePredecessors(v[6]);
                var task = new Task(original.Status, original.Name, original.PersonFamaly, original.Number,
                    previous.FirstOrDefault(), start, finish, datesUnchanged ? original.CountDays : (finish - start).Days + 1,
                    datesUnchanged ? original.CountWorkingDays : Id(v[4]), original.Color, original.Priority);
                task.CopyMetadataFrom(original, true);
                TaskDependencyMode dependency = original.Predecessors.SequenceEqual(previous) ? original.DependencyMode :
                    original.Predecessors.Count > 0 && original.DependencyMode != TaskDependencyMode.Unspecified
                        ? original.DependencyMode : TaskDependencyMode.Soft;
                if (v != null && v[(int)TaskField.Dependency] != TaskMetadata.DependencyLabel(original.DependencyMode, original.Predecessors.Count > 0))
                    dependency = TaskMetadata.ParseDependency(v[(int)TaskField.Dependency]);
                if (!task.Predecessors.SequenceEqual(previous) || previous.Length > 0 && task.DependencyMode != dependency)
                    task.SetPredecessors(previous, dependency);
                models.Add(task.Number, task);
            }
            foreach (Task t in models.Values.Where(t => t.DependencyMode == TaskDependencyMode.Unspecified && t.Predecessors.Count > 0))
            {
                if (t.Predecessors.Any(n => !models.ContainsKey(n))) continue;
                Task old = originals[t.Number];
                bool sameLinks = old.Predecessors.SequenceEqual(t.Predecessors);
                DateTime finish = sameLinks ? t.Predecessors.Max(n => originals[n].DateFinish) :
                    t.Predecessors.Max(n => models[n].DateFinish);
                if (finish >= DateTimePicker.MaximumDateTime.Date) continue;
                DateTime earliest = TaskMetadata.FirstWorkingAfter(finish, settings.Holidays);
                DateTime start = sameLinks ? old.DateStart : t.DateStart;
                if (start >= earliest) t.SetPredecessors(t.Predecessors, start == earliest ? TaskDependencyMode.Hard : TaskDependencyMode.Soft);
            }
            var roots = staged.Keys.Select(r => r.Original.Number).ToArray();
            var graph = TaskDependencyGraph.ForDateChanges(models.Values, roots);
            foreach (long number in roots)
            {
                Task root = models[number];
                if (root.Predecessors.Count == 0 || originals[number].Predecessors.SequenceEqual(root.Predecessors) &&
                    originals[number].DependencyMode == root.DependencyMode) continue;
                DateTime earliest = graph.EarliestStart(root, settings.Holidays);
                if (root.DependencyMode == TaskDependencyMode.Hard || root.DateStart < earliest)
                {
                    DateTime finish = TaskDependencyGraph.FinishForDuration(earliest, root.CountWorkingDays, settings.Holidays);
                    root.ApplyVerifiedDateRange(earliest, finish, root.CountWorkingDays);
                    var v = staged[rows[number]];
                    v[2] = TaskTableRow.DateText(earliest); v[3] = TaskTableRow.DateText(finish);
                }
            }
            foreach (TaskDependencyDateChange change in graph.Calculate(roots, settings.Holidays))
            {
                if (!rows.TryGetValue(change.Number, out TaskTableRow row))
                    row = TaskTableRow.FromTask(originals[change.Number]);
                string[] v = staged.TryGetValue(row, out string[] existing) ? existing : (string[])row.Input.Clone();
                v[2] = TaskTableRow.DateText(change.Start); v[3] = TaskTableRow.DateText(change.Finish);
                v[4] = change.WorkingDays.ToString(CultureInfo.InvariantCulture);
                staged[row] = v;
            }
        }

        /// <summary>Разбирает корректные ссылки черновика, оставляя диагностику ошибочных ячеек предпросмотру.</summary>
        private static long[] DraftParents(string text)
        {
            try { return TaskMetadata.ParsePredecessors(text); }
            catch (InvalidDataException) { return Array.Empty<long>(); }
        }

        /// <summary>Связи без назначения Excel относятся к совпавшим задачам базы, а не к временным ключам книги.</summary>
        /// <param name="row">Строка текущего импорта.</param>
        /// <param name="known">Однозначные включенные временные номера.</param>
        /// <param name="oldTasks">Актуальные задачи базы для сохраненных связей.</param>
        private static long[] ImportParents(TaskTableRow row, Dictionary<long, TaskTableRow> known, Dictionary<long, Task> oldTasks)
        {
            if (row.Input[6] != null) return DraftParents(row.Input[6]);
            if (oldTasks.TryGetValue(Id(row.Input[0]), out Task old) &&
                string.Equals(old.Name, (row.Input[1] ?? "").Trim(), StringComparison.Ordinal))
                return old.Predecessors.Where(id => known.TryGetValue(id, out TaskTableRow parent) &&
                    oldTasks.TryGetValue(id, out Task oldParent) &&
                    string.Equals(oldParent.Name, (parent.Input[1] ?? "").Trim(), StringComparison.Ordinal)).ToArray();
            return Array.Empty<long>();
        }

        /// <summary>Переносит потомка согласно штатному календарю, сохраняя его длительность.</summary>
        /// <param name="row">Зависимая задача.</param>
        /// <param name="staged">Подготовленные изменения.</param>
        /// <param name="parentFinish">Новое окончание родителя.</param>
        /// <param name="settings">Рабочий календарь.</param>
        /// <param name="import">Неполный импорт оставляет неподготовленного потомка для ручного заполнения.</param>
        /// <param name="mode">Мягкая связь сохраняет допустимое начало.</param>
        private static void ShiftChild(TaskTableRow row, Dictionary<TaskTableRow, string[]> staged,
            DateTime parentFinish, BatchSettings settings, bool import, TaskDependencyMode mode)
        {
            string[] v;
            if (!staged.TryGetValue(row, out v)) v = import ? EffectiveDates(row) : (string[])row.Input.Clone();
            string days;
            try { days = Duration(v, settings); }
            catch (InvalidDataException) when (import) { return; }
            var date = TaskMetadata.FirstWorkingAfter(parentFinish, settings.Holidays);
            if (mode == TaskDependencyMode.Soft && TaskColumnCriterion.TryDate(v[2], out DateTime currentStart) && currentStart > date)
                date = currentStart;
            if (date > DateTimePicker.MaximumDateTime) throw new InvalidDataException("Дата связанной задачи выходит за допустимый диапазон.");
            string start = TaskTableRow.DateText(date);
            v[3] = TaskTableBatch.FinishForDays(start, days, settings);
            v[2] = start; v[4] = days;
            if (!v.SequenceEqual(row.Input) || staged.ContainsKey(row)) staged[row] = v;
        }

        /// <summary>Проверяет календарную дату в формате черновика.</summary>
        /// <param name="value">Текст календарной даты.</param>
        private static DateTime Date(string value)
        {
            DateTime date;
            if (!TaskColumnCriterion.TryDate(value, out date))
                throw new InvalidDataException("Некорректная дата: " + value);
            return date;
        }

        /// <summary>Возвращает целый идентификатор; ноль обозначает отсутствие или ошибку.</summary>
        /// <param name="value">Текст номера.</param>
        private static long Id(string value) => long.TryParse(value, out long number) ? number : 0;
    }
}
