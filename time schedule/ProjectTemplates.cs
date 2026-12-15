using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Правило размещения задачи относительно границ проекта.</summary>
    internal enum TemplatePlacement { Automatic, BeforeFinish, AfterStart }

    /// <summary>Единственная задаваемая пользователем календарная граница.</summary>
    internal enum TemplateDirection { FromFinish, FromStart }

    /// <summary>Переносимая задача, не содержащая номеров и дат реального календаря.</summary>
    [DataContract]
    internal sealed class TemplateTask
    {
        /// <summary>Устойчивый ключ внутри шаблона.</summary>
        [DataMember(IsRequired = true)] internal long Id;
        /// <summary>Название и переносимое имя исполнителя.</summary>
        [DataMember(IsRequired = true)] internal string Name = "", Person = "";
        /// <summary>Рабочая длительность и приоритет.</summary>
        [DataMember(IsRequired = true)] internal long Days = 1, Priority = 1;
        /// <summary>Исходный непрозрачный цвет задачи.</summary>
        [DataMember(IsRequired = true)] internal int Argb = unchecked((int)0xff8497b0);
        /// <summary>Все непосредственные предшественники.</summary>
        [DataMember(IsRequired = true)] internal List<long> Previous = new List<long>();
        /// <summary>Переносимые теги в порядке назначения; в старом файле отсутствуют.</summary>
        [DataMember(EmitDefaultValue = false)] internal string[] Tags;
        /// <summary>Явно включённый в шаблон комментарий.</summary>
        [DataMember(EmitDefaultValue = false)] internal string Comment;
        /// <summary>Режим всех связей; отсутствие сохраняет прежний расчёт шаблона.</summary>
        [DataMember(EmitDefaultValue = false)] internal TaskDependencyMode Mode;
        /// <summary>Правило и величина смещения в рабочих днях.</summary>
        [DataMember(IsRequired = true)] internal TemplatePlacement Placement;
        /// <summary>Расстояние от границы или резерв рабочих дней после предшественников для автоматической мягкой связи.</summary>
        [DataMember(IsRequired = true)] internal long Offset;
        /// <summary>Автоматическая мягкая связь допускает переносимый резерв после последнего предшественника.</summary>
        internal bool HasSoftOffset => Placement == TemplatePlacement.Automatic && Mode == TaskDependencyMode.Soft && Previous.Count > 0;
        /// <summary>Рабочий резерв, применяемый к входящим дугам графа.</summary>
        internal long SoftOffset => HasSoftOffset ? Offset : 0;
        /// <summary>Независимая копия, включая список связей.</summary>
        internal TemplateTask Copy()
        {
            var copy = (TemplateTask)MemberwiseClone();
            copy.Previous = new List<long>(Previous);
            copy.Tags = Tags?.ToArray();
            return copy;
        }
    }

    /// <summary>Самостоятельный файл шаблона версии 1.</summary>
    [DataContract]
    internal sealed class ProjectTemplate
    {
        /// <summary>Версия формата файла.</summary>
        [DataMember(IsRequired = true)] internal int Version = 1;
        /// <summary>Устойчивый идентификатор переносимого файла.</summary>
        [DataMember(IsRequired = true)] internal Guid Id = Guid.NewGuid();
        /// <summary>Название и описание каталога.</summary>
        [DataMember(IsRequired = true)] internal string Name = "", Description = "";
        /// <summary>Логический порядок задач независимо от сортировки.</summary>
        [DataMember(IsRequired = true)] internal List<TemplateTask> Tasks = new List<TemplateTask>();
        /// <summary>Предпочтительное направление расчёта; отсутствует в старых файлах и означает расчёт от завершения.</summary>
        [DataMember(EmitDefaultValue = false)] internal TemplateDirection Direction;
        /// <summary>Старые файлы без поля Direction: однозначно восстанавливает единственно возможное направление.</summary>
        [OnDeserialized]
        private void RestoreLegacyDirection(StreamingContext context)
        {
            if (Direction == TemplateDirection.FromFinish && Tasks != null && Tasks.Count > 0 &&
                Tasks.All(t => t != null && t.Placement == TemplatePlacement.AfterStart)) Direction = TemplateDirection.FromStart;
        }
        /// <summary>Копия для редактора; новый ID при копировании файла.</summary>
        internal ProjectTemplate Copy(bool independent = false) => new ProjectTemplate {
            Version = Version, Direction = Direction, Id = independent ? Guid.NewGuid() : Id, Name = Name, Description = Description,
            Tasks = Tasks.Select(t => t.Copy()).ToList() };
    }

    /// <summary>Изолированное календарное представление одной задачи шаблона.</summary>
    internal sealed class TemplatePlanRow
    {
        /// <summary>Копия редактируемых свойств задачи.</summary>
        internal TemplateTask Task;
        /// <summary>Фактические даты черновика.</summary>
        internal DateTime Start, Finish;
        /// <summary>Проектная принадлежность применяется только к создаваемому проекту.</summary>
        internal string ProjectPaths = "";
        /// <summary>Диагностика конкретной даты, не входящая в переносимый шаблон.</summary>
        internal string StartError = "", FinishError = "";
        /// <summary>Неизменяемый снимок строки при первоначальном расчёте проекта; отсутствует у новых задач.</summary>
        internal TemplatePlanRow Initial;
        /// <summary>Общая неизменяемая нумерация исходного плана, включая впоследствии удалённые задачи.</summary>
        internal IReadOnlyDictionary<long, int> InitialNumbers;
        /// <summary>Конфликт любой календарной границы.</summary>
        internal bool HasDateError => StartError.Length != 0 || FinishError.Length != 0;
        /// <summary>Копирует черновик без общего состояния.</summary>
        internal TemplatePlanRow Copy() => new TemplatePlanRow {
            Task = Task.Copy(), Start = Start, Finish = Finish, ProjectPaths = ProjectPaths, StartError = StartError, FinishError = FinishError, Initial = Initial, InitialNumbers = InitialNumbers };
    }

    /// <summary>Обратный расчет графа и прямой пересчет измененного черновика.</summary>
    internal static class TemplateSchedule
    {
        /// <summary>Проверяет структуру и возвращает топологический порядок, включая независимые задачи.</summary>
        internal static List<TemplateTask> Order(IList<TemplateTask> rows)
        {
            if (rows == null || rows.Count == 0) throw new InvalidDataException("Добавьте хотя бы одну задачу.");
            var ids = new Dictionary<long, TemplateTask>();
            foreach (var t in rows)
            {
                if (t == null || t.Id <= 0 || ids.ContainsKey(t.Id)) throw new InvalidDataException("Повторяющийся или отсутствующий ID задачи.");
                ids.Add(t.Id, t);
                if (string.IsNullOrWhiteSpace(t.Name) || string.IsNullOrWhiteSpace(t.Person) ||
                    t.Days <= 0 || t.Days > BatchTaskCreation.MaxEditorNumber ||
                    t.Priority < 0 || t.Priority > BatchTaskCreation.MaxEditorNumber || Color.FromArgb(t.Argb).A != 255 ||
                    t.Offset < 0 || !Enum.IsDefined(typeof(TemplatePlacement), t.Placement) || !Enum.IsDefined(typeof(TaskDependencyMode), t.Mode) || t.Previous == null)
                    throw new InvalidDataException("Проверьте поля задачи № " + (ids.Count) + " («" + t.Name + "»).");
                if (t.Previous.Distinct().Count() != t.Previous.Count || t.Previous.Contains(t.Id))
                    throw new InvalidDataException("Повторяющаяся связь или ссылка на себя: " + t.Name);
            }
            if (rows.Any(t => t.Previous.Any(id => !ids.ContainsKey(id))))
                throw new InvalidDataException("В графе есть ссылка на отсутствующую задачу.");
            var children = rows.SelectMany(t => t.Previous.Select(id => new { id, t })).ToLookup(x => x.id, x => x.t);
            var remaining = rows.ToDictionary(t => t.Id, t => t.Previous.Count);
            var queue = new Queue<TemplateTask>(rows.Where(t => remaining[t.Id] == 0));
            var ordered = new List<TemplateTask>();
            while (queue.Count > 0)
            {
                var t = queue.Dequeue(); ordered.Add(t);
                foreach (var child in children[t.Id]) if (--remaining[child.Id] == 0) queue.Enqueue(child);
            }
            if (ordered.Count != rows.Count) throw new InvalidDataException("Обнаружена циклическая зависимость задач.");
            return ordered;
        }

        /// <summary>Строгий расчёт для операций, требующих непротиворечивого графа.</summary>
        internal static List<TemplatePlanRow> Calculate(ProjectTemplate template, DateTime date, BatchSettings settings,
            TemplateDirection direction = TemplateDirection.FromFinish)
        {
            var plan = CalculateDraft(template, date, settings, direction, out DateTime ignored);
            if (plan.Any(r => r.HasDateError))
                throw new InvalidDataException(plan.SelectMany(r => new[] { r.StartError, r.FinishError }).First(e => e.Length != 0));
            return plan;
        }

        /// <summary>Рассчитывает обе границы в рабочих днях; конфликтные даты сохраняются в черновике для исправления.</summary>
        /// <param name="template">Полный граф, независимо от фильтра.</param>
        /// <param name="date">Заданная граница.</param>
        /// <param name="settings">Рабочий календарь.</param>
        /// <param name="direction">Направление отсчёта.</param>
        /// <param name="oppositeDate">Граница, определённая расчётом, без подмены фактическим выходом за неё.</param>
        internal static List<TemplatePlanRow> CalculateDraft(ProjectTemplate template, DateTime date, BatchSettings settings,
            TemplateDirection direction, out DateTime oppositeDate)
        {
            bool forward = direction == TemplateDirection.FromStart;
            int sign = forward ? 1 : -1;
            var primary = forward ? TemplatePlacement.AfterStart : TemplatePlacement.BeforeFinish;
            var opposite = forward ? TemplatePlacement.BeforeFinish : TemplatePlacement.AfterStart;
            var ordered = Order(template.Tasks);
            if (ordered.All(t => t.Placement == opposite))
                throw new InvalidDataException("Для расчёта противоположной границы нужна хотя бы одна задача без такой привязки.");
            var children = ordered.SelectMany(t => t.Previous.Select(id => new { id, t.Id })).ToLookup(x => x.id, x => x.Id);
            var incoming = ordered.ToDictionary(t => t.Id, t => forward ? t.Previous.ToArray() : children[t.Id].ToArray());
            if (!forward) ordered.Reverse();
            DateTime origin = Working(date.Date, sign, settings);
            var tasksById = ordered.ToDictionary(t => t.Id);
            long horizon = CalculateHorizon(ordered, incoming, children, primary, opposite, tasksById, forward);
            oppositeDate = Shift(origin, sign * horizon, settings);
            var plan = template.Tasks.Select(t => new TemplatePlanRow { Task = t.Copy() }).ToList();
            var byId = plan.ToDictionary(r => r.Task.Id);
            var ends = new Dictionary<long, long>();
            foreach (var task in ordered)
            {
                long first = task.Placement == primary ? task.Offset :
                    task.Placement == opposite ? horizon - task.Offset - task.Days + 1 :
                    incoming[task.Id].Select(id => LinkedStart(ends[id], forward ? task : tasksById[id])).DefaultIfEmpty(0).Max();
                long last = checked(first + task.Days - 1);
                ends[task.Id] = last;
                var row = byId[task.Id];
                row.Start = Shift(origin, sign * (forward ? first : last), settings);
                row.Finish = Shift(origin, sign * (forward ? last : first), settings);
                if (task.Previous.Count != 0 || children[task.Id].Any())
                {
                    if (first < 0 || last > horizon)
                    {
                        string error = "Задача «" + task.Name + "» выходит за расчётную границу проекта.";
                        if ((first < 0) == forward) row.StartError = error; else row.FinishError = error;
                    }
                }
            }
            CloseAutomaticGaps(template.Tasks, byId, forward ? origin : oppositeDate, forward ? oppositeDate : origin, settings, forward);
            ValidateDates(plan, byId, settings);
            return plan;
        }

        /// <summary>Уточняет автоматические ветви в прямом порядке после вычисления обеих границ с учётом допустимого резерва.</summary>
        /// <param name="tasks">Полный граф.</param>
        /// <param name="byId">Результаты основного прохода.</param>
        /// <param name="start">Расчётное начало проекта.</param>
        /// <param name="finish">Расчётное окончание проекта.</param>
        /// <param name="settings">Рабочий календарь.</param>
        /// <param name="forward">При прямом расчёте резерв задаёт точную дату, при обратном допускается дополнительный зазор.</param>
        private static void CloseAutomaticGaps(List<TemplateTask> tasks, Dictionary<long, TemplatePlanRow> byId, DateTime start, DateTime finish, BatchSettings settings, bool forward)
        {
            foreach (var task in Order(tasks))
            {
                var row = byId[task.Id];
                if (task.Placement != TemplatePlacement.Automatic || task.Previous.Count == 0) continue;
                DateTime earliest = TaskMetadata.FirstWorkingAfter(task.Previous.Max(id => byId[id].Finish), settings.Holidays);
                if (task.HasSoftOffset) earliest = Shift(earliest, task.SoftOffset, settings);
                if (earliest == row.Start || !forward && task.Mode == TaskDependencyMode.Soft && row.Start > earliest) continue;
                row.Start = earliest; row.Finish = Shift(earliest, task.Days - 1, settings);
                row.StartError = row.Start < start ? "Задача выходит за расчётное начало проекта." : "";
                row.FinishError = row.Finish > finish ? "Задача выходит за расчётное окончание проекта." : "";
            }
        }

        /// <summary>Определяет минимальную противоположную границу по независимым от неё ограничениям графа.</summary>
        /// <param name="order">Топологический порядок в направлении расчёта.</param>
        /// <param name="incoming">Входящие дуги с учётом направления.</param>
        /// <param name="children">Прямые исходящие дуги.</param>
        /// <param name="primary">Правило привязки к заданной границе.</param>
        /// <param name="opposite">Правило привязки к расчётной границе.</param>
        /// <param name="tasksById">Полный граф по устойчивому ID.</param>
        /// <param name="forward">Прямой или обратный проход для выбора владельца резерва дуги.</param>
        private static long CalculateHorizon(List<TemplateTask> order, Dictionary<long, long[]> incoming,
            ILookup<long, long> children, TemplatePlacement primary, TemplatePlacement opposite,
            Dictionary<long, TemplateTask> tasksById, bool forward)
        {
            var ends = new Dictionary<long, long>();
            long horizon = 0;
            foreach (var task in order)
            {
                long earliest = incoming[task.Id].Where(ends.ContainsKey).Select(id => LinkedStart(ends[id], forward ? task : tasksById[id])).DefaultIfEmpty(0).Max();
                if (task.Placement == opposite)
                {
                    if (task.Previous.Count > 0 || children[task.Id].Any())
                        horizon = Math.Max(horizon, checked(earliest + task.Days - 1 + task.Offset));
                    continue;
                }
                long first = task.Placement == primary ? task.Offset : earliest;
                ends[task.Id] = checked(first + task.Days - 1);
                horizon = Math.Max(horizon, ends[task.Id]);
            }
            return horizon;
        }

        /// <summary>Дуга мягкой автоматической связи содержит резерв рабочих дней после окончания предшественника.</summary>
        private static long LinkedStart(long end, TemplateTask dependent) => checked(end + 1 + dependent.SoftOffset);

        /// <summary>Преобразует выбранные даты в переносимые правила, не изменяя привязки остальных задач.</summary>
        /// <param name="candidate">Копия полного шаблона, включая неизменяемые в операции задачи.</param>
        /// <param name="desired">Только явно редактируемые календарные строки.</param>
        /// <param name="anchor">Заданная граница проекта.</param>
        /// <param name="direction">Направление расчёта.</param>
        /// <param name="settings">Рабочий календарь.</param>
        internal static List<TemplatePlanRow> ResolveDateEdits(ProjectTemplate candidate, IEnumerable<TemplatePlanRow> desired,
            DateTime anchor, TemplateDirection direction, BatchSettings settings)
        {
            bool forward = direction == TemplateDirection.FromStart;
            DateTime primary = Working(anchor, forward ? 1 : -1, settings);
            var baseline = CalculateDraft(candidate, anchor, settings, direction, out DateTime opposite);
            var wanted = desired.ToDictionary(r => r.Task.Id);
            var edited = candidate.Tasks.Where(t => wanted.ContainsKey(t.Id)).ToArray();
            foreach (var t in edited)
            {
                var row = wanted[t.Id];
                if (row.Finish < row.Start || row.Task.Days <= 0)
                    throw new InvalidDataException("Окончание задачи не может быть раньше начала.");
                bool oppositePlacement = t.Placement == (forward ? TemplatePlacement.BeforeFinish : TemplatePlacement.AfterStart);
                bool independent = t.Previous.Count == 0 && !candidate.Tasks.Any(x => x.Previous.Contains(t.Id));
                if (!(oppositePlacement && independent) && (forward ? row.Start < primary : row.Finish > primary))
                    throw new InvalidDataException("Дата выходит за заданную границу проекта.");
                t.Days = row.Task.Days;
                if (t.Placement != TemplatePlacement.Automatic)
                    SetOffset(t, row, forward ? primary : opposite, forward ? opposite : primary, settings);
                else if (t.HasSoftOffset)
                {
                    DateTime earliest = TaskMetadata.FirstWorkingAfter(t.Previous.Max(id =>
                        wanted.TryGetValue(id, out TemplatePlanRow predecessor) ? predecessor.Finish :
                        baseline.Single(r => r.Task.Id == id).Finish), settings.Holidays);
                    if (row.Start < earliest) throw new InvalidDataException("Начало мягкой связи не может быть раньше первого рабочего дня после предшественников.");
                    t.Offset = BatchTaskCreation.CountWorkingDays(earliest, row.Start, settings.Holidays) - 1;
                }
            }
            var result = CalculateDraft(candidate, anchor, settings, direction, out DateTime ignored);
            bool placementChanged = false;
            foreach (var t in edited.Where(t => t.Placement == TemplatePlacement.Automatic && !t.HasSoftOffset))
            {
                var actual = result.Single(r => r.Task.Id == t.Id);
                var row = wanted[t.Id];
                if (actual.Start == row.Start && actual.Finish == row.Finish) continue;
                t.Placement = forward ? TemplatePlacement.AfterStart : TemplatePlacement.BeforeFinish;
                placementChanged = true;
                SetOffset(t, row, forward ? primary : opposite, forward ? opposite : primary, settings);
            }
            if (placementChanged) result = CalculateDraft(candidate, anchor, settings, direction, out ignored);
            var oldErrors = baseline.ToDictionary(r => r.Task.Id);
            var conflicts = result.Where(r => r.HasDateError && (wanted.ContainsKey(r.Task.Id) ||
                r.StartError != oldErrors[r.Task.Id].StartError || r.FinishError != oldErrors[r.Task.Id].FinishError)).ToList();
            if (conflicts.Count > 0)
                throw new InvalidDataException(conflicts.SelectMany(r => new[] { r.StartError, r.FinishError }).First(e => e.Length != 0));
            if (result.Any(r => wanted.TryGetValue(r.Task.Id, out TemplatePlanRow row) && (r.Start != row.Start || r.Finish != row.Finish)))
                throw new InvalidDataException("Выбранные даты нельзя получить с текущими привязками. Измените смещение, правило размещения или длительность.");
            return result;
        }

        /// <summary>Выводит неотрицательное рабочее смещение от существующей границы.</summary>
        private static void SetOffset(TemplateTask task, TemplatePlanRow row, DateTime start, DateTime finish, BatchSettings settings)
        {
            bool after = task.Placement == TemplatePlacement.AfterStart;
            if (after ? row.Start < start : row.Finish > finish)
                throw new InvalidDataException("Дата нарушает правило размещения задачи «" + task.Name + "».");
            task.Offset = (after ? BatchTaskCreation.CountWorkingDays(start, row.Start, settings.Holidays) :
                BatchTaskCreation.CountWorkingDays(row.Finish, finish, settings.Holidays)) - 1;
        }

        /// <summary>Перепроверяет свободный черновик после ручного редактирования без прежних ошибок привязки.</summary>
        /// <param name="plan">Полный черновик.</param>
        /// <param name="settings">Рабочий календарь.</param>
        internal static void CheckEditedDates(List<TemplatePlanRow> plan, BatchSettings settings)
        {
            foreach (var row in plan) row.StartError = row.FinishError = "";
            ValidateDates(plan, plan.ToDictionary(r => r.Task.Id), settings);
        }

        /// <summary>Отмечает окончание предшественника и начало нарушенного последователя, не окрашивая несвязанные строки.</summary>
        /// <param name="plan">Проверяемые строки.</param>
        /// <param name="byId">Все строки по устойчивым ID.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static void ValidateDates(IEnumerable<TemplatePlanRow> plan, Dictionary<long, TemplatePlanRow> byId, BatchSettings settings)
        {
            foreach (var row in plan)
            {
                foreach (long id in row.Task.Previous)
                {
                    var previous = byId[id];
                    if (previous.Finish < row.Start) continue;
                    string error = "«" + previous.Task.Name + "» должна закончиться до начала «" + row.Task.Name + "».";
                    previous.FinishError = AppendError(previous.FinishError, error);
                    row.StartError = AppendError(row.StartError, error);
                }
                if (row.Task.Previous.Count == 0) continue;
                var latest = byId[Previous(row, row.Task.Previous.Select(id => byId[id]))];
                DateTime earliest = TaskMetadata.FirstWorkingAfter(latest.Finish, settings.Holidays);
                if (row.Start < earliest || row.Start > earliest && row.Task.Mode != TaskDependencyMode.Soft)
                {
                    string error = "«" + row.Task.Name + "»: начало должно быть " + TaskTableRow.DateText(earliest) +
                        " — первый допустимый рабочий день после «" + latest.Task.Name + "»." +
                        (row.Task.Mode == TaskDependencyMode.Soft ? "" : " Пауза не допускается.");
                    row.StartError = AppendError(row.StartError, error);
                    latest.FinishError = AppendError(latest.FinishError, error);
                }
            }
        }

        /// <summary>Сохраняет все нарушения даты, включая несколько связей.</summary>
        private static string AppendError(string current, string error) => current.Length == 0 ? error : current + "\r\n" + error;

        /// <summary>Нормализует дату по рабочему календарю в указанном направлении.</summary>
        internal static DateTime Working(DateTime date, int direction, BatchSettings settings)
        {
            while (true)
            {
                if (date < DateTimePicker.MinimumDateTime || date > DateTimePicker.MaximumDateTime)
                    throw new InvalidDataException("Дата выходит за допустимые границы календаря.");
                if (BatchTaskCreation.IsWorkingDay(date, settings.Holidays)) return date;
                date = date.AddDays(direction);
            }
        }

        /// <summary>Сдвиг между рабочими датами, нулевой сдвиг сохраняет границу.</summary>
        internal static DateTime Shift(DateTime date, long days, BatchSettings settings)
        {
            if (days > (DateTimePicker.MaximumDateTime - date).Days || days < -(date - DateTimePicker.MinimumDateTime).Days)
                throw new InvalidDataException("Смещение выходит за границы календаря.");
            int direction = days < 0 ? -1 : 1;
            while (days != 0)
            {
                date = Working(date.AddDays(direction), direction, settings);
                days -= direction;
            }
            return date;
        }

        /// <summary>Переносит уже подготовленный черновик и его первоначальные даты, не пересоздавая граф или историю сравнения.</summary>
        /// <param name="source">Текущий полный независимый черновик.</param>
        /// <param name="oldAnchor">Предыдущая заданная дата проекта.</param>
        /// <param name="newAnchor">Новая заданная дата проекта.</param>
        /// <param name="direction">Направление нормализации рабочей границы.</param>
        /// <param name="settings">Рабочий календарь.</param>
        /// <param name="opposite">Ранее рассчитанная противоположная граница, если она сохраняется.</param>
        /// <param name="shiftedOpposite">Перенесённая противоположная граница.</param>
        internal static List<TemplatePlanRow> TranslateDraft(IList<TemplatePlanRow> source, DateTime oldAnchor, DateTime newAnchor,
            TemplateDirection direction, BatchSettings settings, DateTime? opposite, out DateTime? shiftedOpposite)
        {
            int sign = direction == TemplateDirection.FromStart ? 1 : -1;
            DateTime oldBoundary = Working(oldAnchor, sign, settings), newBoundary = Working(newAnchor, sign, settings);
            long delta = BatchTaskCreation.CountWorkingDays(oldBoundary < newBoundary ? oldBoundary : newBoundary,
                oldBoundary < newBoundary ? newBoundary : oldBoundary, settings.Holidays) - 1;
            if (newBoundary < oldBoundary) delta = -delta;
            shiftedOpposite = opposite.HasValue ? Shift(opposite.Value, delta, settings) : (DateTime?)null;
            var candidate = source.Select(r => ShiftDraftRow(r, delta, settings)).ToList();
            CheckEditedDates(candidate, settings);
            for (int i = 0; i < candidate.Count; i++)
            {
                if (candidate[i].StartError.Length == 0) candidate[i].StartError = source[i].StartError;
                if (candidate[i].FinishError.Length == 0) candidate[i].FinishError = source[i].FinishError;
            }
            return candidate;
        }

        /// <summary>Переносит даты строки и отдельную копию её исходного снимка, сохраняя поля задачи и нумерацию.</summary>
        /// <param name="source">Строка до переноса.</param>
        /// <param name="delta">Знаковое рабочее смещение.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static TemplatePlanRow ShiftDraftRow(TemplatePlanRow source, long delta, BatchSettings settings)
        {
            var row = source.Copy();
            row.Start = Shift(row.Start, delta, settings); row.Finish = Shift(row.Finish, delta, settings);
            if (source.Initial != null)
            {
                row.Initial = source.Initial.Copy();
                row.Initial.Start = Shift(row.Initial.Start, delta, settings);
                row.Initial.Finish = Shift(row.Initial.Finish, delta, settings);
            }
            return row;
        }

        /// <summary>Фактическое смещение от заданной рабочей границы до одноимённой даты задачи.</summary>
        /// <param name="row">Календарная строка.</param>
        /// <param name="boundary">Нормализованная заданная рабочая граница.</param>
        /// <param name="direction">Направление отсчёта проекта.</param>
        /// <param name="settings">Рабочий календарь.</param>
        internal static long ProjectOffset(TemplatePlanRow row, DateTime boundary, TemplateDirection direction, BatchSettings settings)
        {
            bool forward = direction == TemplateDirection.FromStart;
            DateTime date = forward ? row.Start : row.Finish;
            long distance = BatchTaskCreation.CountWorkingDays(date < boundary ? date : boundary, date < boundary ? boundary : date, settings.Holidays) - 1;
            return (forward ? date < boundary : date > boundary) ? -distance : distance;
        }

        /// <summary>Переносит задачу на заданное смещение, сохраняя длительность; связи пересчитывает вызывающая операция.</summary>
        /// <param name="row">Независимая редактируемая строка.</param>
        /// <param name="offset">Неотрицательное количество рабочих дней от заданной границы.</param>
        /// <param name="anchor">Введённая граница проекта.</param>
        /// <param name="direction">Направление отсчёта проекта.</param>
        /// <param name="settings">Рабочий календарь.</param>
        internal static void MoveToOffset(TemplatePlanRow row, long offset, DateTime anchor, TemplateDirection direction, BatchSettings settings)
        {
            if (offset < 0 || offset > BatchTaskCreation.MaxEditorNumber)
                throw new InvalidDataException("Смещение должно быть неотрицательным числом рабочих дней.");
            bool forward = direction == TemplateDirection.FromStart;
            int sign = forward ? 1 : -1;
            DateTime date = Shift(Working(anchor, sign, settings), sign * offset, settings);
            if (forward) { row.Start = date; row.Finish = Shift(date, row.Task.Days - 1, settings); }
            else { row.Finish = date; row.Start = Shift(date, 1 - row.Task.Days, settings); }
        }

        /// <summary>Создаёт независимую задачу с новым устойчивым ID.</summary>
        /// <param name="tasks">Текущий полный граф.</param>
        /// <param name="person">Предпочтительный исполнитель.</param>
        internal static TemplateTask NewTask(IEnumerable<TemplateTask> tasks, string person) =>
            new TemplateTask { Id = NextId(tasks), Name = "Новая задача", Person = person ?? "" };

        /// <summary>Копирует свойства и входящие связи, не меняя исходную задачу и её последователей.</summary>
        /// <param name="source">Исходная задача.</param>
        /// <param name="tasks">Текущий полный граф.</param>
        internal static TemplateTask DuplicateTask(TemplateTask source, IEnumerable<TemplateTask> tasks)
        {
            var copy = source.Copy(); copy.Id = NextId(tasks); return copy;
        }

        /// <summary>Копирует календарную строку сразу после исходной в логическом порядке.</summary>
        /// <param name="rows">Полный независимый план.</param>
        /// <param name="id">ID исходной строки.</param>
        internal static TemplatePlanRow DuplicateRow(List<TemplatePlanRow> rows, long id)
        {
            int index = rows.FindIndex(r => r.Task.Id == id);
            if (index < 0) throw new InvalidDataException("Исходная задача не найдена.");
            var copy = rows[index].Copy(); copy.Task.Id = NextId(rows.Select(r => r.Task)); copy.Initial = null; copy.InitialNumbers = null;
            rows.Insert(index + 1, copy); return copy;
        }

        /// <summary>Следующий внутренний номер независимо от отображаемой сортировки.</summary>
        private static long NextId(IEnumerable<TemplateTask> tasks) => checked(tasks.Select(t => t.Id).DefaultIfEmpty(0).Max() + 1);

        /// <summary>Выбирает единственную публикуемую связь по итоговым датам и устойчивому ID.</summary>
        internal static long Previous(TemplatePlanRow row, IEnumerable<TemplatePlanRow> plan) =>
            plan.Where(r => row.Task.Previous.Contains(r.Task.Id)).OrderByDescending(r => r.Finish)
                .ThenByDescending(r => r.Start).ThenBy(r => r.Task.Id).Select(r => r.Task.Id).FirstOrDefault();

        /// <summary>Перестраивает оставшиеся связи после удаления задач, не создавая пауз.</summary>
        /// <param name="plan">Независимый черновик.</param>
        /// <param name="ids">Удаляемые внутренние ID.</param>
        /// <param name="settings">Рабочий календарь.</param>
        internal static void RemoveRows(List<TemplatePlanRow> plan, long[] ids, BatchSettings settings)
        {
            var removed = new HashSet<long>(ids);
            plan.RemoveAll(r => removed.Contains(r.Task.Id));
            if (plan.Count == 0) return;
            var changed = new HashSet<long>();
            foreach (var row in plan)
                if (row.Task.Previous.RemoveAll(removed.Contains) > 0)
                {
                    if (row.Task.Previous.Count == 0) row.Task.Mode = TaskDependencyMode.Unspecified;
                    changed.Add(row.Task.Id);
                }
            var byId = plan.ToDictionary(r => r.Task.Id);
            foreach (var task in Order(plan.Select(r => r.Task).ToList()))
            {
                if (task.Previous.Count == 0 || !changed.Contains(task.Id) && !task.Previous.Any(changed.Contains)) continue;
                var row = byId[task.Id];
                DateTime earliest = TaskMetadata.FirstWorkingAfter(task.Previous.Max(id => byId[id].Finish), settings.Holidays);
                if (task.Mode != TaskDependencyMode.Soft || row.Start < earliest) row.Start = earliest;
                row.Finish = Shift(row.Start, task.Days - 1, settings);
                changed.Add(task.Id);
            }
        }

        /// <summary>Пересчитывает затронутых потомков один раз с учетом всех входящих связей.</summary>
        internal static void Cascade(List<TemplatePlanRow> plan, long root, BatchSettings settings) => Cascade(plan, new[] { root }, settings);

        /// <summary>Пересчет нескольких явно измененных корней одним топологическим проходом.</summary>
        internal static void Cascade(List<TemplatePlanRow> plan, IEnumerable<long> roots, BatchSettings settings)
        {
            var byId = plan.ToDictionary(r => r.Task.Id);
            var explicitIds = new HashSet<long>(roots);
            var changed = new HashSet<long>(explicitIds);
            foreach (var task in Order(plan.Select(r => r.Task).ToList()))
            {
                var row = byId[task.Id];
                if (task.Previous.Count == 0) continue;
                DateTime earliest = TaskMetadata.FirstWorkingAfter(task.Previous.Max(id => byId[id].Finish), settings.Holidays);
                if (explicitIds.Contains(task.Id) && (row.Start < earliest || row.Start != earliest && task.Mode != TaskDependencyMode.Soft))
                    throw new InvalidDataException("«" + task.Name + "»: начало связанной задачи должно быть " +
                        TaskTableRow.DateText(earliest) + " (следующий рабочий день после последнего предшественника).");
                if (!explicitIds.Contains(task.Id) && task.Previous.Any(changed.Contains))
                {
                    if (task.Mode != TaskDependencyMode.Soft || row.Start < earliest)
                    {
                        row.Start = earliest; row.Finish = Shift(earliest, task.Days - 1, settings);
                        changed.Add(task.Id);
                    }
                }
            }
        }

        /// <summary>Пересчитывает изменённые даты в выбранном направлении, оставляя заданную границу проекта неизменной.</summary>
        /// <param name="plan">Независимый черновик с изменённой датой/длительностью выбранной задачи.</param>
        /// <param name="roots">Устойчивые ID явно изменённых задач.</param>
        /// <param name="original">Исходный полный черновик до изменения.</param>
        /// <param name="direction">Направление отсчёта проекта.</param>
        /// <param name="anchor">Дата заданной границы.</param>
        /// <param name="settings">Рабочий календарь.</param>
        /// <param name="allowBackward">Явный табличный выбор даты разрешает пересчитать предшественников в обоих направлениях.</param>
        internal static void ReflowDateEdits(List<TemplatePlanRow> plan, IEnumerable<long> roots, IList<TemplatePlanRow> original,
            TemplateDirection direction, DateTime anchor, BatchSettings settings, bool allowBackward = false)
        {
            var byId = plan.ToDictionary(r => r.Task.Id);
            var before = original.ToDictionary(r => r.Task.Id);
            var explicitIds = new HashSet<long>(roots);
            var changed = new HashSet<long>(explicitIds);
            if (direction == TemplateDirection.FromFinish || allowBackward)
            {
                var ordered = Order(plan.Select(r => r.Task).ToList());
                ordered.Reverse();
                foreach (var task in ordered.Where(t => explicitIds.Contains(t.Id) && byId[t.Id].Start != before[t.Id].Start && t.Previous.Count > 0 && t.Mode != TaskDependencyMode.Soft))
                    ShiftAncestors(byId, byId[task.Id], changed, settings);
            }
            Cascade(plan, changed, settings);
            bool forward = direction == TemplateDirection.FromStart;
            DateTime boundary = Working(anchor, forward ? 1 : -1, settings);
            foreach (var item in plan)
            {
                var old = before[item.Task.Id];
                if (item.Start == old.Start && item.Finish == old.Finish) continue;
                if (forward ? item.Start < boundary : item.Finish > boundary)
                    throw new InvalidDataException("Изменение задач нарушает заданную границу проекта: " + item.Task.Name);
            }
        }

        /// <summary>Переносит всех предшественников на одинаковое рабочее смещение, сохраняя их длительности и взаимные связи.</summary>
        /// <param name="byId">Полный граф по устойчивым ID.</param>
        /// <param name="row">Задача с изменённым началом.</param>
        /// <param name="changed">Явно изменённые строки для последующего прямого каскада.</param>
        /// <param name="settings">Рабочий календарь.</param>
        private static void ShiftAncestors(Dictionary<long, TemplatePlanRow> byId, TemplatePlanRow row,
            HashSet<long> changed, BatchSettings settings)
        {
            DateTime old = row.Task.Previous.Max(id => byId[id].Finish);
            DateTime desired = Shift(row.Start, -1, settings);
            if (old == desired) return;
            long delta = BatchTaskCreation.CountWorkingDays(old < desired ? old : desired, old < desired ? desired : old, settings.Holidays) - 1;
            if (desired < old) delta = -delta;
            var queue = new Queue<long>(row.Task.Previous);
            while (queue.Count > 0)
            {
                long id = queue.Dequeue();
                if (!changed.Add(id)) continue;
                var parent = byId[id];
                parent.Start = Shift(parent.Start, delta, settings);
                parent.Finish = Shift(parent.Finish, delta, settings);
                foreach (long ancestor in parent.Task.Previous) queue.Enqueue(ancestor);
            }
        }

        /// <summary>Проверяет полный набор и строит пакет единого сервиса без назначения реальных номеров.</summary>
        internal static IEnumerable<BatchTaskSpec> Specs(List<TemplatePlanRow> plan, BatchSettings settings)
        {
            Order(plan.Select(r => r.Task).ToList());
            var byId = plan.ToDictionary(r => r.Task.Id);
            foreach (var row in plan)
            {
                if (row.Task.Previous.Any(id => byId[id].Finish >= row.Start))
                    throw new InvalidDataException("Нарушена зависимость: " + row.Task.Name);
                long previous = Previous(row, plan);
                if (previous != 0 && (row.Start < TaskMetadata.FirstWorkingAfter(byId[previous].Finish, settings.Holidays) ||
                    row.Task.Mode != TaskDependencyMode.Soft && row.Start != TaskMetadata.FirstWorkingAfter(byId[previous].Finish, settings.Holidays)))
                    throw new InvalidDataException("Пауза после последнего предшественника запрещена: " + row.Task.Name);
                yield return new BatchTaskSpec { Id = row.Task.Id, PredecessorId = previous,
                    PredecessorIds = row.Task.Previous.ToArray(), Mode = row.Task.Mode, Tags = row.Task.Tags?.ToArray(), Comment = row.Task.Comment,
                    Source = row.Task.Name, Name = row.Task.Name, Person = row.Task.Person,
                    Start = row.Start, Finish = row.Finish, WorkingDays = row.Task.Days,
                    Color = Color.FromArgb(row.Task.Argb), Priority = row.Task.Priority, ProjectPaths = row.ProjectPaths };
            }
        }
    }

    /// <summary>Версия прочитанного файла каталога для оптимистической проверки.</summary>
    internal sealed class TemplateEntry
    {
        /// <summary>Путь файла и ревизия прочитанных байтов.</summary>
        internal string Path, Revision, Error;
        /// <summary>Шаблон при успешном чтении.</summary>
        internal ProjectTemplate Template;
        /// <summary>Дата изменения файла.</summary>
        internal DateTime Modified;
        /// <summary>Readable catalog label.</summary>
        public string DisplayName => Template == null ? System.IO.Path.GetFileName(Path) : Template.Name + " (" + Template.Tasks.Count + ")";
    }

    /// <summary>Независимое переносимое хранилище с блокировкой публикации.</summary>
    internal sealed class ProjectTemplateStore
    {
        /// <summary>Каталог рядом с компактным хранилищем.</summary>
        private readonly string directory;
        /// <summary>Стандартное место размещения новых файлов и локального списка внешних путей.</summary>
        internal string DirectoryPath => directory;
        /// <summary>Необязательный список путей; переносимый JSON не зависит от него.</summary>
        private string ExternalIndex => Path.Combine(directory, "ExternalTemplates.paths.txt");
        /// <summary>Сравнивает нормализованные пути с учётом правил Windows.</summary>
        /// <param name="first">Первый абсолютный путь.</param>
        /// <param name="second">Второй абсолютный путь.</param>
        internal static bool SamePath(string first, string second) =>
            string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        /// <summary>Сериализатор версии 1 без новых зависимостей.</summary>
        private static DataContractJsonSerializer Serializer() => new DataContractJsonSerializer(typeof(ProjectTemplate));
        /// <summary>Разрешает физический путь общего хранилища.</summary>
        internal ProjectTemplateStore(string taskFile) =>
            directory = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(CompactTaskStore.StoreDirectory(taskFile)), "ProjectTemplates"));

        /// <summary>Изолирует поврежденные файлы от доступных шаблонов.</summary>
        internal List<TemplateEntry> Read()
        {
            if (!Directory.Exists(directory)) return new List<TemplateEntry>();
            var result = new List<TemplateEntry>();
            string[] external;
            try { external = ReadExternalPaths(); }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                external = new string[0];
                result.Add(new TemplateEntry { Path = ExternalIndex, Error = "Не удалось прочитать список внешних шаблонов: " + ex.Message });
                System.Diagnostics.Trace.TraceWarning(ExternalIndex + ": " + ex);
            }
            var paths = Directory.EnumerateFiles(directory, "*.template.json")
                .Where(p => p.EndsWith(".template.json", StringComparison.OrdinalIgnoreCase)).Concat(external).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths) result.Add(ReadEntry(path));
            foreach (var group in result.Where(e => e.Template != null).GroupBy(e => e.Template.Id).Where(g => g.Count() > 1))
                foreach (var entry in group) entry.Error = "Несколько файлов имеют один ID шаблона.";
            return result;
        }

        /// <summary>Читает и проверяет отдельный переносимый файл.</summary>
        private static TemplateEntry ReadEntry(string path)
        {
            var entry = new TemplateEntry { Path = path };
            try
            {
                if (!Path.IsPathRooted(path)) throw new InvalidDataException("Путь шаблона должен быть абсолютным.");
                path = NormalizePath(path);
                entry.Path = path;
                byte[] bytes = File.ReadAllBytes(path);
                using (var stream = new MemoryStream(bytes)) entry.Template = (ProjectTemplate)Serializer().ReadObject(stream);
                Validate(entry.Template); entry.Revision = Hash(bytes); entry.Modified = File.GetLastWriteTime(path);
            }
            catch (Exception ex) when (IsRecoverable(ex))
            { entry.Template = null; entry.Error = ex.Message; System.Diagnostics.Trace.TraceWarning(path + ": " + ex); }
            return entry;
        }

        /// <summary>Подключает существующий переносимый файл без его перезаписи.</summary>
        /// <param name="path">Путь выбранного файла.</param>
        internal void Register(string path)
        {
            path = NormalizePath(path);
            Directory.CreateDirectory(directory);
            using (var gate = LockDirectory(directory))
            {
                var entry = ReadEntry(path);
                if (entry.Error != null) throw new InvalidDataException(entry.Error);
                if (Read().Any(e => e.Template != null && e.Template.Id == entry.Template.Id && !SamePath(e.Path, path)))
                    throw new IOException("Другой файл уже содержит этот ID шаблона.");
                if (SamePath(Path.GetDirectoryName(path), directory)) return;
                string[] paths = ReadExternalPaths();
                if (!paths.Any(p => SamePath(p, path))) WriteExternalPaths(paths.Concat(new[] { path }));
            }
        }

        /// <summary>Читает дополнительный список внешних файлов, не требуемый для переноса шаблона.</summary>
        private string[] ReadExternalPaths() => File.Exists(ExternalIndex)
            ? File.ReadAllLines(ExternalIndex, System.Text.Encoding.UTF8).Where(p => !string.IsNullOrWhiteSpace(p)).ToArray()
            : new string[0];

        /// <summary>Недопустимые в имени файла символы Windows, включая управляющие.</summary>
        internal static bool InvalidNameChar(char value) => value < 32 || "<>:\"/\\|?*".IndexOf(value) >= 0;

        /// <summary>Создаёт имя файла из названия, не заменяя введённые символы молча.</summary>
        /// <param name="name">Точное название шаблона.</param>
        internal static string FileNameFor(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.EndsWith(".") ||
                name.Length > 120 || name.Any(InvalidNameChar))
                throw new InvalidDataException("Название шаблона должно содержать от 1 до 120 символов, без запрещённых символов, пробелов по краям и точки в конце.");
            string stem = name.Split('.')[0].ToUpperInvariant();
            if (new[] { "CON", "PRN", "AUX", "NUL" }.Contains(stem) ||
                stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
                "123456789¹²³".Contains(stem[3]))
                throw new InvalidDataException("Название зарезервировано Windows. Введите другое название.");
            return name + ".template.json";
        }

        /// <summary>Проверяет расширение и получает канонический абсолютный путь файла.</summary>
        internal static string NormalizePath(string path)
        {
            path = Path.GetFullPath(path);
            if (!path.EndsWith(".template.json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Укажите файл с расширением .template.json.");
            return path;
        }

        /// <summary>Сохраняет список путей атомарно под блокировкой каталога.</summary>
        /// <param name="paths">Полный новый список внешних файлов.</param>
        private void WriteExternalPaths(IEnumerable<string> paths)
        {
            string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = new System.Text.UTF8Encoding(true).GetPreamble()
                        .Concat(System.Text.Encoding.UTF8.GetBytes(string.Join("\r\n", paths) + "\r\n")).ToArray();
                    stream.Write(bytes, 0, bytes.Length); stream.Flush(true);
                }
                if (File.Exists(ExternalIndex)) File.Replace(temp, ExternalIndex, null);
                else File.Move(temp, ExternalIndex);
            }
            finally { RemoveTemp(temp); }
        }

        /// <summary>Удаляет временный файл или собственный результат неоконченной публикации при откате.</summary>
        private static void RemoveTemp(string temp)
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch (IOException ex) { System.Diagnostics.Trace.TraceWarning(ex.ToString()); }
            catch (UnauthorizedAccessException ex) { System.Diagnostics.Trace.TraceWarning(ex.ToString()); }
        }

        /// <summary>Блокирует запись в физическом каталоге шаблонов.</summary>
        private static FileStream LockDirectory(string folder) =>
            new FileStream(Path.Combine(folder, ".publish.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        /// <summary>Публикует новый файл по выбранному пути либо обновляет точно прочитанную ревизию.</summary>
        /// <param name="template">Переносимая модель.</param>
        /// <param name="expected">Исходная запись при редактировании; null при создании.</param>
        /// <param name="destination">Выбранный путь; null формирует имя по названию в исходной или стандартной папке.</param>
        /// <returns>Фактический путь опубликованного шаблона.</returns>
        internal string Save(ProjectTemplate template, TemplateEntry expected, string destination = null)
        {
            Validate(template);
            string filename = FileNameFor(template.Name);
            string path = NormalizePath(destination ?? Path.Combine(expected == null ? directory : Path.GetDirectoryName(expected.Path), filename));
            string oldPath = expected?.Path;
            bool rename = expected != null && !SamePath(path, oldPath);
            if (rename && !SamePath(Path.GetDirectoryName(oldPath), Path.GetDirectoryName(path)))
                throw new IOException("Редактируемый шаблон можно переименовать только в его папке.");
            string folder = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            Directory.CreateDirectory(folder);
            using (var gate = LockDirectory(directory))
            using (var destinationGate = SamePath(folder, directory) ? null : LockDirectory(folder))
            {
                if (Read().Any(e => e.Template != null && e.Template.Id == template.Id && !SamePath(e.Path, path) && !SamePath(e.Path, oldPath)))
                    throw new IOException("Другой файл уже содержит этот ID шаблона. Сохраните отдельную копию.");
                if ((expected == null || rename) && File.Exists(path))
                    throw new IOException("Файл уже существует. Выберите другое имя или адрес; исходный файл не изменён.");
                if (expected != null && (!File.Exists(oldPath) || Hash(File.ReadAllBytes(oldPath)) != expected.Revision))
                    throw new IOException("Шаблон изменен другим пользователем. Перечитайте или сохраните отдельную копию.");
                string temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
                bool external = !SamePath(folder, directory);
                string[] previous = external ? ReadExternalPaths() : new string[0];
                bool register = external && (rename || !previous.Any(p => SamePath(p, path)));
                bool registered = false, published = false;
                try
                {
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    { Serializer().WriteObject(stream, template); stream.Flush(true); }
                    if (register)
                    {
                        WriteExternalPaths(previous.Where(p => !rename || !SamePath(p, oldPath)).Concat(new[] { path }).Distinct(StringComparer.OrdinalIgnoreCase));
                        registered = true;
                    }
                    if (expected == null || rename)
                    {
                        File.Move(temp, path); published = true;
                        if (rename) File.Delete(oldPath);
                    }
                    else File.Replace(temp, oldPath, null);
                }
                catch (Exception ex) when (IsRecoverable(ex))
                {
                    if (rename && published && File.Exists(oldPath)) RemoveTemp(path);
                    if (registered)
                        try { WriteExternalPaths(previous); }
                        catch (Exception rollback) when (IsRecoverable(rollback))
                        { System.Diagnostics.Trace.TraceWarning("Восстановление списка шаблонов: " + rollback); }
                    throw;
                }
                finally { RemoveTemp(temp); }
            }
            return rename || expected == null ? path : oldPath;
        }

        /// <summary>Проверяет версию, заголовок и переносимый граф.</summary>
        private static void Validate(ProjectTemplate template)
        {
            if (template == null || !Enum.IsDefined(typeof(TemplateDirection), template.Direction) || template.Version != 1 || template.Id == Guid.Empty || string.IsNullOrWhiteSpace(template.Name))
                throw new InvalidDataException("Неверное имя, ID или неподдерживаемая версия шаблона.");
            TemplateSchedule.Order(template.Tasks);
        }

        /// <summary>Ревизия точного содержимого файла.</summary>
        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(bytes));
        }

        /// <summary>Ошибки данных и доступа, допустимые для сообщения пользователю.</summary>
        internal static bool IsRecoverable(Exception ex) => ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException ||
            ex is SerializationException || ex is System.Xml.XmlException || ex is ArgumentException ||
            ex is InvalidOperationException || ex is OverflowException || ex is System.Security.SecurityException;
    }
}
