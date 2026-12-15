using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace time_schedule
{
    /// <summary>Один проверенный ориентированный граф полного снимка проекта.</summary>
    internal sealed class TaskDependencyGraph
    {
        /// <summary>Задачи по номерам, независимо от видимости в интерфейсе.</summary>
        private readonly Dictionary<long, Task> tasks;
        /// <summary>Список непосредственных потомков каждой задачи.</summary>
        private readonly ILookup<long, long> children;
        /// <summary>Порядок, в котором все предшественники обработаны раньше потомков.</summary>
        private readonly List<long> order;

        /// <summary>Проверяет все связи, включая скрытые строки и независимые части графа.</summary>
        internal TaskDependencyGraph(IEnumerable<Task> source)
        {
            tasks = new Dictionary<long, Task>();
            foreach (Task task in source)
            {
                if (task.Number <= 0 || tasks.ContainsKey(task.Number))
                    throw new InvalidDataException("Недопустимый или повторяющийся номер задачи: " + task.Number);
                tasks.Add(task.Number, task);
            }
            foreach (Task task in tasks.Values)
            {
                if (task.Predecessors.Distinct().Count() != task.Predecessors.Count ||
                    task.Predecessors.Any(n => n == task.Number || !tasks.ContainsKey(n)))
                    throw new InvalidDataException("Некорректная связь задачи № " + task.Number);
            }
            children = tasks.Values.SelectMany(t => t.Predecessors.Select(n => new KeyValuePair<long, long>(n, t.Number)))
                .ToLookup(pair => pair.Key, pair => pair.Value);
            order = TopologicalOrder();
        }

        /// <summary>Выбирает область изменения дат из полного списка, включая всех потомков и их предков.
        /// Независимая некорректная старая связь не препятствует изменению дат в другой части проекта.</summary>
        /// <param name="source">Полный актуальный список задач, в том числе скрытых.</param>
        /// <param name="root">Номер изменяемой задачи.</param>
        internal static TaskDependencyGraph ForDateChange(IEnumerable<Task> source, long root) =>
            ForDateChanges(source, new[] { root });

        /// <summary>Строит общую область потомков и предков нескольких одновременно изменённых корней.</summary>
        /// <param name="source">Полный актуальный список задач.</param>
        /// <param name="roots">Изменённые корневые задачи.</param>
        internal static TaskDependencyGraph ForDateChanges(IEnumerable<Task> source, IEnumerable<long> roots)
        {
            var byNumber = source.ToDictionary(t => t.Number);
            var affected = new HashSet<long>(roots);
            if (affected.Any(n => !byNumber.ContainsKey(n)))
                throw new InvalidDataException("Изменяемая задача отсутствует в графе.");
            var outgoing = byNumber.Values.SelectMany(t => t.Predecessors
                .Select(n => new KeyValuePair<long, long>(n, t.Number))).ToLookup(p => p.Key, p => p.Value);
            var queue = new Queue<long>(affected);
            while (queue.Count > 0)
                foreach (long child in outgoing[queue.Dequeue()])
                    if (affected.Add(child)) queue.Enqueue(child);
            foreach (long n in affected) queue.Enqueue(n);
            while (queue.Count > 0)
            {
                long n = queue.Dequeue();
                if (!byNumber.TryGetValue(n, out Task current))
                    throw new InvalidDataException("Отсутствует предшественник № " + n);
                foreach (long parent in current.Predecessors)
                    if (affected.Add(parent)) queue.Enqueue(parent);
            }
            return new TaskDependencyGraph(affected.Select(n => byNumber[n]));
        }

        /// <summary>Итеративно находит порядок расчёта без рекурсии и обнаруживает циклы.</summary>
        private List<long> TopologicalOrder()
        {
            var remaining = tasks.Values.ToDictionary(t => t.Number, t => t.Predecessors.Count);
            var ready = new Queue<long>(remaining.Where(p => p.Value == 0).Select(p => p.Key));
            var sorted = new List<long>(tasks.Count);
            while (ready.Count > 0)
            {
                long n = ready.Dequeue();
                sorted.Add(n);
                foreach (long child in children[n])
                    if (--remaining[child] == 0) ready.Enqueue(child);
            }
            if (sorted.Count != tasks.Count)
                throw new InvalidDataException("Обнаружена циклическая зависимость в графе задач.");
            return sorted;
        }

        /// <summary>Возвращает корни изменений и всех потомков в порядке расчёта, без повторов.</summary>
        internal IReadOnlyList<Task> Affected(IEnumerable<long> roots)
        {
            var visited = new HashSet<long>(roots);
            if (visited.Any(id => !tasks.ContainsKey(id)))
                throw new InvalidDataException("Изменяемая задача отсутствует в графе.");
            var pending = new Queue<long>(visited);
            while (pending.Count > 0)
                foreach (long child in children[pending.Dequeue()])
                    if (visited.Add(child)) pending.Enqueue(child);
            return order.Where(visited.Contains).Select(n => tasks[n]).ToArray();
        }

        /// <summary>Вычисляет допустимое начало по наиболее позднему завершению всех предшественников.</summary>
        internal DateTime EarliestStart(Task task, ICollection<DateTime> holidays)
        {
            if (task.Predecessors.Count == 0)
                throw new ArgumentException("У задачи нет предшественников.", nameof(task));
            return TaskMetadata.FirstWorkingAfter(task.Predecessors.Max(n => tasks[n].DateFinish), holidays);
        }

        /// <summary>Строит окончательный план зависимых задач после изменения корней; сам снимок не изменяет.</summary>
        /// <param name="changedRoots">Задачи, даты или связи которых уже подготовлены вызывающим редактором.</param>
        /// <param name="holidays">Календарь проекта, использованный для подтверждения операции.</param>
        /// <returns>Только фактические изменения зависимых задач.</returns>
        internal IReadOnlyList<TaskDependencyDateChange> Calculate(IEnumerable<long> changedRoots, ICollection<DateTime> holidays)
        {
            var roots = new HashSet<long>(changedRoots);
            var dates = new Dictionary<long, TaskDependencyDateChange>();
            foreach (Task task in Affected(roots))
            {
                if (task.Predecessors.Count == 0) continue;
                if (task.DependencyMode == TaskDependencyMode.Unspecified)
                    throw new InvalidDataException("Уточните некорректную или не классифицированную связь задачи № " + task.Number);
                DateTime finish = task.Predecessors.Max(n => dates.TryGetValue(n, out TaskDependencyDateChange previous)
                    ? previous.Finish : tasks[n].DateFinish);
                DateTime earliest = TaskMetadata.FirstWorkingAfter(finish, holidays);
                DateTime start = task.DependencyMode == TaskDependencyMode.Hard || task.DateStart < earliest
                    ? earliest : task.DateStart;
                if (start == task.DateStart) continue;
                if (roots.Contains(task.Number))
                    throw new InvalidDataException("Начало задачи № " + task.Number + " не соответствует выбранной привязке.");
                DateTime end = FinishForDuration(start, task.CountWorkingDays, holidays);
                dates.Add(task.Number, new TaskDependencyDateChange(task.Number, start, end, task.CountWorkingDays));
            }
            return order.Where(dates.ContainsKey).Select(n => dates[n]).ToArray();
        }

        /// <summary>Вычисляет конец по рабочей длительности без глобальных данных интерфейса.</summary>
        /// <param name="start">Допустимое начало задачи.</param>
        /// <param name="days">Сохраняемая длительность в рабочих днях.</param>
        /// <param name="holidays">Дополнительные нерабочие дни проекта.</param>
        internal static DateTime FinishForDuration(DateTime start, long days, ICollection<DateTime> holidays)
        {
            if (days <= 0) throw new InvalidDataException("Длительность зависимой задачи должна быть положительной.");
            if (start < System.Windows.Forms.DateTimePicker.MinimumDateTime.Date ||
                start > System.Windows.Forms.DateTimePicker.MaximumDateTime.Date)
                throw new InvalidDataException("Новые даты зависимости выходят за допустимый диапазон календаря.");
            DateTime day = start;
            while (days > 0)
            {
                if (day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday && !holidays.Contains(day))
                    if (--days == 0) return day;
                if (day >= System.Windows.Forms.DateTimePicker.MaximumDateTime.Date)
                    throw new InvalidDataException("Новые даты зависимости выходят за допустимый диапазон календаря.");
                day = day.AddDays(1);
            }
            return day;
        }
    }

    /// <summary>Подтверждаемая окончательная дата одной зависимой задачи.</summary>
    internal sealed class TaskDependencyDateChange
    {
        /// <summary>Номер изменяемой задачи.</summary>
        internal long Number { get; }
        /// <summary>Новое начало.</summary>
        internal DateTime Start { get; }
        /// <summary>Новое окончание.</summary>
        internal DateTime Finish { get; }
        /// <summary>Сохраняемая рабочая длительность.</summary>
        internal long WorkingDays { get; }
        /// <summary>Формирует независимый результат расчёта.</summary>
        internal TaskDependencyDateChange(long number, DateTime start, DateTime finish, long workingDays)
        {
            Number = number; Start = start; Finish = finish; WorkingDays = workingDays;
        }
    }
}
