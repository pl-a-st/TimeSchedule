using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace time_schedule
{
    /// <summary>Режим связи задачи со всеми её предшественниками.</summary>
    internal enum TaskDependencyMode
    {
        Unspecified = 0,
        Hard = 1,
        Soft = 2
    }

    /// <summary>Новые сериализуемые свойства задачи; история хранится отдельно от самой записи.</summary>
    [Serializable]
    internal sealed class TaskMetadata
    {
        /// <summary>Формирует только представляемое имя; первый тег становится префиксом.</summary>
        /// <param name="name">Исходное наименование без префикса.</param>
        /// <param name="tags">Теги задачи в пользовательском порядке.</param>
        internal static string NameWithMainTag(string name, IEnumerable<string> tags)
        {
            string tag = tags?.FirstOrDefault();
            return string.IsNullOrEmpty(tag) ? name ?? "" : tag + " | " + (name ?? "");
        }

        /// <summary>Идентификатор экземпляра задачи, независимый от переиспользуемого номера.</summary>
        internal Guid Id;
        /// <summary>Теги в пользовательском порядке.</summary>
        internal string[] Tags = Array.Empty<string>();
        /// <summary>Комментарий исходным текстом.</summary>
        internal string Comment = string.Empty;
        /// <summary>Номера всех предшественников.</summary>
        internal long[] Predecessors = Array.Empty<long>();
        /// <summary>Общий режим всех связей.</summary>
        internal TaskDependencyMode Mode;

        /// <summary>Убирает пустые значения и повторы без учёта регистра, сохраняя первый вариант написания.</summary>
        internal static string[] NormalizeTags(IEnumerable<string> tags)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            foreach (string tag in tags ?? Enumerable.Empty<string>())
            {
                string normalized = string.Join(" ", (tag ?? string.Empty)
                    .Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
                if (normalized.Length > 0 && seen.Add(normalized)) result.Add(normalized);
            }
            return result.ToArray();
        }

        /// <summary>Меняет имя тега в упорядоченном списке; null удаляет назначение.</summary>
        /// <param name="tags">Исходные назначения или справочник.</param>
        /// <param name="oldTag">Заменяемое имя без учёта регистра.</param>
        /// <param name="newTag">Новое имя либо null для удаления.</param>
        internal static string[] ReplaceTag(IEnumerable<string> tags, string oldTag, string newTag) =>
            NormalizeTags(tags.Select(t => string.Equals(t, oldTag, StringComparison.OrdinalIgnoreCase) ? newTag : t));

        /// <summary>Пользовательское название режима; отсутствие связи отображается пустым значением.</summary>
        /// <param name="mode">Сохранённый режим.</param>
        /// <param name="hasPredecessors">Есть ли хотя бы один предшественник.</param>
        internal static string DependencyLabel(TaskDependencyMode mode, bool hasPredecessors = true) =>
            !hasPredecessors ? "" : mode == TaskDependencyMode.Hard ? "Жёсткая" :
            mode == TaskDependencyMode.Soft ? "Мягкая" : "Не определён";

        /// <summary>Разбирает пользовательский режим из явного назначения Excel или редактора.</summary>
        /// <param name="value">Явное пользовательское название; пустое означает классификацию по датам.</param>
        internal static TaskDependencyMode ParseDependency(string value)
        {
            string text = (value ?? "").Trim().Replace('ё', 'е').Replace('Ё', 'Е');
            if (text.Length == 0 || string.Equals(text, "Не определен", StringComparison.OrdinalIgnoreCase)) return TaskDependencyMode.Unspecified;
            if (string.Equals(text, "Жесткая", StringComparison.OrdinalIgnoreCase)) return TaskDependencyMode.Hard;
            if (string.Equals(text, "Мягкая", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "Нежесткая", StringComparison.OrdinalIgnoreCase)) return TaskDependencyMode.Soft;
            throw new System.IO.InvalidDataException("Режим связи: укажите «Жёсткая» или «Мягкая».");
        }

        /// <summary>Представляет все номера предшественников, 0 означает отсутствие связи.</summary>
        internal static string PredecessorText(IEnumerable<long> numbers)
        {
            var values = numbers.ToArray();
            return values.Length == 0 ? "0" : string.Join("; ", values);
        }

        /// <summary>Возвращает отдельные номера для сортировки и фильтра, включая 0 для независимой задачи.</summary>
        internal static string[] PredecessorFilterValues(string value) =>
            string.IsNullOrWhiteSpace(value) ? new[] { "0" } : value.Split(';').Select(n => n.Trim()).ToArray();

        /// <summary>Разбирает список номеров в штатной таблице без потери дополнительных связей.</summary>
        internal static long[] ParsePredecessors(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Trim() == "0") return Array.Empty<long>();
            var result = new List<long>();
            foreach (string part in text.Split(';'))
            {
                if (!long.TryParse(part.Trim(), out long number) || number <= 0 ||
                    number > BatchTaskCreation.MaxEditorNumber || result.Contains(number))
                    throw new System.IO.InvalidDataException("Укажите уникальные номера задач через точку с запятой.");
                result.Add(number);
            }
            return result.ToArray();
        }

        /// <summary>Представляет список тегов в обратимом формате черновика, не используя их пунктуацию как разделитель.</summary>
        internal static string TagText(IEnumerable<string> tags) => string.Join("\n", tags ?? Enumerable.Empty<string>());

        /// <summary>Разбирает внутреннее табличное представление, по одному тегу на строку.</summary>
        internal static string[] TagsFromText(string value) =>
            NormalizeTags((value ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>Формат Excel: точка с запятой и пробел, составные значения защищены кавычками.</summary>
        /// <param name="tags">Теги задачи в порядке назначения.</param>
        internal static string ExcelTagText(IEnumerable<string> tags) => string.Join("; ", NormalizeTags(tags).Select(t =>
            t.IndexOfAny(new[] { ';', '"' }) < 0 ? t : "\"" + t.Replace("\"", "\"\"") + "\""));

        /// <summary>Разбирает формат Excel, сохраняя прежний построчный формат старых книг.</summary>
        /// <param name="value">Исходная ячейка Excel.</param>
        /// <param name="legacyLines">Старый заголовок явно задаёт один тег на строку.</param>
        internal static string[] TagsFromExcel(string value, bool legacyLines = false)
        {
            value = value ?? "";
            if (legacyLines || value.IndexOfAny(new[] { '\r', '\n' }) >= 0) return TagsFromText(value);
            var tags = new List<string>();
            int i = 0;
            while (i < value.Length)
            {
                while (i < value.Length && char.IsWhiteSpace(value[i])) i++;
                if (i == value.Length) break;
                if (value[i] == '"') tags.Add(ReadQuotedExcelTag(value, ref i));
                else
                {
                    int end = value.IndexOf(';', i);
                    if (end < 0) end = value.Length;
                    tags.Add(value.Substring(i, end - i)); i = end;
                }
                if (i < value.Length) i++;
            }
            return NormalizeTags(tags);
        }

        /// <summary>Читает защищённый тег и проверяет закрывающую кавычку и границу поля.</summary>
        /// <param name="value">Текст ячейки Excel.</param>
        /// <param name="i">Позиция начальной кавычки; после чтения — разделитель либо конец строки.</param>
        private static string ReadQuotedExcelTag(string value, ref int i)
        {
            var tag = new System.Text.StringBuilder();
            i++;
            while (i < value.Length)
            {
                char c = value[i++];
                if (c != '"') { tag.Append(c); continue; }
                if (i < value.Length && value[i] == '"') { tag.Append('"'); i++; continue; }
                while (i < value.Length && char.IsWhiteSpace(value[i])) i++;
                if (i == value.Length || value[i] == ';') return tag.ToString();
                break;
            }
            throw new System.IO.InvalidDataException("Проверьте кавычки в списке тегов Excel.");
        }

        /// <summary>Первый рабочий день строго после даты завершения, даже если завершение пришлось на выходной.</summary>
        /// <param name="finish">Исходная дата завершения.</param>
        /// <param name="holidays">Праздничные даты проекта.</param>
        internal static DateTime FirstWorkingAfter(DateTime finish, ICollection<DateTime> holidays)
        {
            DateTime day = finish.Date;
            while (day < DateTime.MaxValue.Date)
            {
                day = day.AddDays(1);
                if (day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday &&
                    !holidays.Contains(day)) return day;
            }
            throw new InvalidOperationException("Не удалось определить рабочий день после завершения предшественника.");
        }

        /// <summary>Классифицирует прежние связи по существующим датам и календарю, не сдвигая ни одной задачи.</summary>
        /// <param name="tasks">Полный снимок проекта, а не только видимые строки.</param>
        /// <param name="holidays">Фактические праздничные дни проекта.</param>
        /// <param name="onlyUnpublished">Классифицировать только новые записи при обычном сохранении.</param>
        /// <returns>Диагностика некорректных прежних связей, которые не удаляются автоматически.</returns>
        internal static IReadOnlyList<string> ClassifyLegacy(ListTasks tasks, ICollection<DateTime> holidays,
            bool onlyUnpublished = false)
        {
            var warnings = new List<string>();
            var byNumber = new Dictionary<long, Task>();
            foreach (Task task in tasks.Tasks)
            {
                if (byNumber.ContainsKey(task.Number))
                    throw new System.IO.InvalidDataException("Повторяющийся номер задачи: " + task.Number);
                byNumber.Add(task.Number, task);
            }
            foreach (Task task in tasks.Tasks)
            {
                if (task.DependencyMode != TaskDependencyMode.Unspecified || task.Predecessors.Count == 0 ||
                    onlyUnpublished && task.PersistentId != Guid.Empty) continue;
                if (task.Predecessors.Any(n => n <= 0 || n == task.Number || !byNumber.ContainsKey(n)))
                {
                    warnings.Add("Задача № " + task.Number + ": отсутствующий или недопустимый предшественник.");
                    continue;
                }
                DateTime finish = task.Predecessors.Max(n => byNumber[n].DateFinish);
                if (finish.Date == DateTime.MaxValue.Date)
                {
                    warnings.Add("Задача № " + task.Number + ": невозможно определить следующий рабочий день.");
                    continue;
                }
                DateTime earliest;
                try { earliest = FirstWorkingAfter(finish, holidays); }
                catch (InvalidOperationException ex)
                {
                    warnings.Add("Задача № " + task.Number + ": " + ex.Message);
                    continue;
                }
                if (task.DateStart.Date < earliest)
                {
                    warnings.Add("Задача № " + task.Number + ": начало раньше допустимой даты; сохранены исходные данные.");
                    continue;
                }
                task.ClassifyLegacyDependency(task.DateStart.Date == earliest ? TaskDependencyMode.Hard : TaskDependencyMode.Soft);
            }
            try { new TaskDependencyGraph(tasks.Tasks); }
            catch (System.IO.InvalidDataException ex) { warnings.Add(ex.Message); }
            foreach (string warning in warnings) Trace.WriteLine("TimeSchedule TS11 migration: " + warning);
            return warnings;
        }
    }
}
