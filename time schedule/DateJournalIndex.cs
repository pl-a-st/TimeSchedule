using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace time_schedule
{
    /// <summary>Одна фактическая запись вместе с неизменяемыми реквизитами операции.</summary>
    internal sealed class DateJournalEntry
    {
        /// <summary>Опубликованный пакет и запись задачи.</summary>
        internal DateJournalBatch Batch;
        /// <summary>Фактическое изменение из пакета.</summary>
        internal DateJournalChange Change;

        /// <summary>Местное время операции для отображения и выгрузки.</summary>
        internal string Time => new DateTime(Batch.UtcTicks, DateTimeKind.Utc).ToLocalTime()
            .ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);

        /// <summary>Формирует краткую строку срока в ячейке Excel, не смешивая отдельные события.</summary>
        internal string ExportLine => string.Join("; ", new[] { Batch.Account ?? "" }
            .Concat(DateDetails()).Concat(new[] { "Причина: " + Batch.Reason }));

        /// <summary>Формирует полную подсказку последнего события с прежними и окончательными значениями.</summary>
        internal string Detail()
        {
            var fields = new List<string> { Time, "Изменено: " + Change.Changes };
            if (Change.IsDuplication)
            {
                fields.Add("Исходная задача №" + Change.Before.Number + " → копия №" + Change.After.Number);
                fields.Add("Исходные сроки: " + Date(Change.Before.Start) + " – " + Date(Change.Before.Finish));
                fields.Add("Длительность: " + Change.Before.Days + " раб. дн.");
            }
            else fields.AddRange(DateDetails());
            if (!Change.IsDuplication && Change.Before.LinksDiffer(Change.After))
            {
                fields.Add("Предшественники: " + Links(Change.Before) + " → " + Links(Change.After));
                fields.Add("Режим: " + Mode(Change.Before) + " → " + Mode(Change.After));
            }
            fields.Add("Причина: " + Batch.Reason);
            fields.Add("Пользователь: " + Batch.Account);
            fields.Add("Операция: " + DateJournalIntent.Label(Batch.Source) + (Change.Cascade ? " (каскад)" : ""));
            return string.Join("\r\n", fields);
        }

        /// <summary>Только фактические изменения календарных границ и рабочей длительности.</summary>
        private IEnumerable<string> DateDetails()
        {
            var old = Change.Before; var next = Change.After;
            if (old.Start != next.Start) yield return "Начало: " + Date(old.Start) + " → " + Date(next.Start);
            if (old.Finish != next.Finish) yield return "Окончание: " + Date(old.Finish) + " → " + Date(next.Finish);
            if (old.Days != next.Days) yield return "Длительность: " + old.Days + " → " + next.Days;
        }

        /// <summary>Общий формат календарного дня записи.</summary>
        internal static string Date(long ticks) => new DateTime(ticks).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        /// <summary>Список ссылок в историческом состоянии.</summary>
        internal static string Links(DateJournalState state) =>
            (state.Predecessors?.Length ?? 0) == 0 ? "—" : string.Join("; ", state.Predecessors);
        /// <summary>Режим исторической связи.</summary>
        internal static string Mode(DateJournalState state) => (state.Predecessors?.Length ?? 0) == 0 ? "—" : TaskMetadata.DependencyLabel(state.Mode);
    }

    /// <summary>Индекс неизменяемого графа истории одной ревизии для списка, журнала и экспорта.</summary>
    internal sealed class DateJournalIndex
    {
        /// <summary>Все узлы графа, включая объединения ветвей после восстановления.</summary>
        private readonly Dictionary<string, DateJournalBatch> batches;
        /// <summary>Фактические записи по ID изменившегося или созданного экземпляра.</summary>
        private readonly Dictionary<Guid, DateJournalEntry[]> byId;
        /// <summary>Все реальные события, без повторного включения предыстории копий.</summary>
        internal DateJournalEntry[] All { get; }

        /// <summary>Создаёт индекс единственным проходом по опубликованным блокам.</summary>
        private DateJournalIndex(IEnumerable<DateJournalBatch> source)
        {
            var published = source.ToArray();
            batches = published.ToDictionary(b => b.Hash, StringComparer.OrdinalIgnoreCase);
            All = published.SelectMany(b => b.Changes.Select(c => new DateJournalEntry { Batch = b, Change = c }))
                .OrderByDescending(r => r.Batch.UtcTicks).ToArray();
            byId = All.GroupBy(r => r.Change.After.Id).ToDictionary(g => g.Key, g => g.ToArray());
        }

        /// <summary>Читает вне блокировки неизменяемый корень, согласованный со снимком задач.</summary>
        internal static DateJournalIndex Read(string file, string hash) => new DateJournalIndex(TaskDateJournalStore.Read(file, hash, true));

        /// <summary>Последнее непосредственное событие для столбца списка; не просматривает чужие цепочки.</summary>
        internal DateJournalEntry Latest(Guid id) => byId.TryGetValue(id, out DateJournalEntry[] rows) ? rows[0] : null;

        /// <summary>Показывает непосредственные события и предысторию строго на момент создания копии.</summary>
        /// <param name="id">Устойчивый идентификатор просматриваемого экземпляра задачи.</param>
        internal DateJournalEntry[] ForTask(Guid id)
        {
            var result = new List<DateJournalEntry>();
            var seen = new HashSet<Guid>();
            HashSet<string> allowed = null;
            while (seen.Add(id) && byId.TryGetValue(id, out DateJournalEntry[] rows))
            {
                var current = rows.Where(r => allowed == null || allowed.Contains(r.Batch.Hash)).ToArray();
                result.AddRange(current);
                var fork = current.FirstOrDefault(r => r.Change.IsDuplication);
                if (fork == null) break;
                allowed = Reachable(fork.Batch.Parents);
                id = fork.Change.Before.Id;
            }
            return result.OrderByDescending(r => r.Batch.UtcTicks).ToArray();
        }

        /// <summary>Точные предки публикации копии; новые события оригинала не являются её предысторией.</summary>
        /// <param name="roots">Корни истории непосредственно перед публикацией дублирования.</param>
        private HashSet<string> Reachable(IEnumerable<string> roots)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pending = new Stack<string>(roots);
            while (pending.Count != 0)
            {
                string hash = pending.Pop();
                if (!result.Add(hash)) continue;
                foreach (string parent in batches[hash].Parents) pending.Push(parent);
            }
            return result;
        }

        /// <summary>До пяти последних фактических изменений сроков, каждое отдельной строкой одной ячейки.</summary>
        internal string RecentDates(Guid id) => string.Join("\n", ForTask(id)
            .Where(r => !r.Change.IsDuplication && r.Change.Before.DatesDiffer(r.Change.After)).Take(5)
            .Select(r => r.ExportLine.Replace("\r", " ").Replace("\n", " ")));
    }
}
