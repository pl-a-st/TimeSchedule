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
            if (staged.Count > 0 && (field == (int)TaskField.Start || field == (int)TaskField.Finish || field == (int)TaskField.Days))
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
            foreach (var other in items.Where(r => Id(r.Input[6]) == oldId))
            {
                string[] v;
                if (!staged.TryGetValue(other, out v)) staged.Add(other, v = (string[])other.Input.Clone());
                v[6] = value;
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
            var known = items.Where(r => !import || r.Checked).GroupBy(r => Id(r.Input[0]))
                .Where(g => g.Key > 0 && g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
            var outside = import ? new Dictionary<long, Task>() :
                snapshot.Tasks.Where(t => !known.ContainsKey(t.Number)).ToDictionary(t => t.Number);
            var oldTasks = import && snapshot != null && known.Values.Any(r => r.Input[6] == null)
                ? snapshot.Tasks.ToDictionary(t => t.Number) : new Dictionary<long, Task>();
            var parents = known.ToDictionary(p => p.Key, p => PreviousForCascade(p.Value, known, oldTasks, import));
            foreach (var pair in outside) parents.Add(pair.Key, pair.Value.TaskNumberAfter);
            var children = parents.Where(p => parents.ContainsKey(p.Value)).ToLookup(p => p.Value, p => p.Key);
            var queue = new Queue<long>(parents.Where(p => !parents.ContainsKey(p.Value)).Select(p => p.Key));
            var finished = new Dictionary<long, DateTime>();
            var visited = new HashSet<long>();
            while (queue.Count > 0)
            {
                long id = queue.Dequeue(); visited.Add(id);
                TaskTableRow row; known.TryGetValue(id, out row);
                DateTime parentFinish;
                if (finished.TryGetValue(parents[id], out parentFinish))
                {
                    if (row == null) row = TaskTableRow.FromTask(outside[id]);
                    ShiftChild(row, staged, parentFinish, settings, import);
                }
                string[] v;
                if (row != null && staged.TryGetValue(row, out v) &&
                    (import ? EffectiveDates(row)[3] : row.Input[3]) != v[3] &&
                    TaskColumnCriterion.TryDate(v[3], out DateTime updatedFinish))
                    finished[id] = updatedFinish;
                foreach (long child in children[id]) queue.Enqueue(child);
            }
            if (known.Any(p => !visited.Contains(p.Key) && staged.ContainsKey(p.Value)))
                throw new InvalidDataException("Пересчёт невозможен: в цепочке задач есть циклическая зависимость.");
        }

        /// <summary>Сохранённая связь без колонки Excel относится только к совпавшим задачам базы, не к временным ключам книги.</summary>
        /// <param name="row">Редактируемая строка.</param>
        /// <param name="known">Однозначные строки текущего пакета.</param>
        /// <param name="oldTasks">Согласованный снимок базы.</param>
        /// <param name="import">Режим временных ключей.</param>
        private static long PreviousForCascade(TaskTableRow row, Dictionary<long, TaskTableRow> known,
            Dictionary<long, Task> oldTasks, bool import)
        {
            if (!import || row.Input[6] != null) return Id(row.Input[6]);
            if (oldTasks.TryGetValue(Id(row.Input[0]), out Task old) &&
                string.Equals(old.Name, (row.Input[1] ?? "").Trim(), StringComparison.Ordinal) &&
                known.TryGetValue(old.TaskNumberAfter, out TaskTableRow parent) &&
                oldTasks.TryGetValue(old.TaskNumberAfter, out Task oldParent) &&
                string.Equals(oldParent.Name, (parent.Input[1] ?? "").Trim(), StringComparison.Ordinal))
                return old.TaskNumberAfter;
            return 0;
        }

        /// <summary>Переносит потомка согласно штатному календарю, сохраняя его длительность.</summary>
        /// <param name="row">Зависимая задача.</param>
        /// <param name="staged">Подготовленные изменения.</param>
        /// <param name="parentFinish">Новое окончание родителя.</param>
        /// <param name="settings">Рабочий календарь.</param>
        /// <param name="import">Неполный импорт оставляет неподготовленного потомка для ручного заполнения.</param>
        private static void ShiftChild(TaskTableRow row, Dictionary<TaskTableRow, string[]> staged,
            DateTime parentFinish, BatchSettings settings, bool import)
        {
            string[] v;
            if (!staged.TryGetValue(row, out v)) v = import ? EffectiveDates(row) : (string[])row.Input.Clone();
            string days;
            try { days = Duration(v, settings); }
            catch (InvalidDataException) when (import) { return; }
            var date = BatchTaskCreation.EarliestSuccessor(parentFinish, settings.Holidays);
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
