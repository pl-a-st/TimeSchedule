using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Семантические поля независимых строк TS-07.</summary>
    internal enum TemplateField { Number, Name, Person, Days, Priority, Color, Placement, Offset, Previous, Start, Finish, Project, Check, Tags, Comment, Dependency }

    /// <summary>Состояние проверки строки в черновике TS-07.</summary>
    internal enum TemplateCheckKind { Normal, Information, Error }

    /// <summary>Адаптер отображения, а не сериализуемая модель.</summary>
    internal sealed class TemplateTableRow
    {
        /// <summary>Устойчивая строка черновика.</summary>
        internal TemplateTask Task;
        /// <summary>Календарные значения черновика и диагностика дат.</summary>
        internal TemplatePlanRow Plan;
        /// <summary>Номер в логическом порядке и отметка выбора.</summary>
        internal long Number;
        /// <summary>Существующая задача из снимка, которую нельзя изменить в предпросмотре.</summary>
        internal bool ReadOnly;
        /// <summary>Выбор для групповых действий, не для публикации.</summary>
        internal bool Checked;
        /// <summary>Представление связей по номерам и проверка пакета.</summary>
        internal string Previous, Check;
        /// <summary>Фактическое смещение от заданной границы в создаваемом проекте.</summary>
        internal string ProjectOffset;
        /// <summary>Смещение при первоначальном расчёте проекта для сравнения с итоговым.</summary>
        internal string InitialOffset;
        /// <summary>Тип результата проверки, независимый от её текста.</summary>
        internal TemplateCheckKind CheckKind;
    }

    /// <summary>Новый потребитель общего контрола с семантически независимыми столбцами.</summary>
    internal sealed class TemplateTable : SharedTaskTable<TemplateTableRow>
    {
        /// <summary>Подтверждение редактора или копирование значения передаются владельцу черновика.</summary>
        internal event Action<TemplateTableRow[], TemplateField, TemplateTableRow> EditValue;
        /// <summary>Сопоставление позиции столбца полю.</summary>
        private readonly TemplateField[] fields;
        /// <summary>Варианты размещения для редактора и таблицы.</summary>
        internal static readonly string[] Placements = { "Автоматически", "До окончания проекта", "После начала проекта" };
        /// <summary>Описание правил в подсказках.</summary>
        internal static readonly string PlacementHint = "Автоматически — размещение по выбранному направлению и связям.\r\n\r\nДо окончания проекта — фиксирует окончание относительно границы завершения.\r\n\r\nПосле начала проекта — фиксирует начало относительно границы начала.\r\n\r\nПротивоположная привязка требует расчётной границы.";
        /// <summary>Единицы смещения и направление отсчёта.</summary>
        internal static readonly string OffsetHint = "Количество рабочих дней от выбранной границы.\r\n\r\nДо окончания: 0 — последний рабочий день проекта.\r\nПосле начала: 0 — первый рабочий день проекта.\r\n\r\nПри автоматической мягкой связи — резерв рабочих дней после последнего предшественника. 0 — первый допустимый рабочий день. Для остальных автоматических задач смещения нет.";
        /// <summary>Редактируемое смещение реального черновика, не пауза между задачами.</summary>
        internal const string ProjectOffsetHint = "Рабочие дни от заданной границы проекта.\r\n\r\nОт начала — до начала задачи; от завершения — до окончания задачи.\r\n\r\n0 — заданный рабочий день. Длительность сохраняется, жёсткие связи пересчитываются без пауз, мягкие сохраняют допустимые даты.";
        /// <summary>Смысл множественной зависимости.</summary>
        internal static readonly string PreviousHint = "Жёсткая связь — следующий рабочий день после завершения последнего предшественника. Мягкая — этот день или позже.\r\n\r\nВыберите задачи по номеру или наименованию. Циклические связи запрещены."; 
        /// <summary>Пояснение расчётных дат, которые не входят в шаблон.</summary>
        internal const string ExampleDateHint = "Дата рассчитана по выбранному направлению.\r\n\r\nРедактирование меняет длительность или смещение в рамках привязки. Дата не сохраняется в шаблоне.";

        /// <summary>Конфигурирует редактор шаблона либо черновик реального проекта.</summary>
        internal TemplateTable(bool project) : this(project, Fields(project),
            project ? "TaskTable.templateProject.ui2.layout.txt" : "TaskTable.template.ui3.layout.txt", true) { }

        /// <summary>Общая таблица выбора предшественников без редакторов полей.</summary>
        /// <param name="project">Схема реального проекта либо редактора шаблона.</param>
        /// <param name="layoutKey">Независимый ключ пользовательской раскладки.</param>
        internal TemplateTable(bool project, string layoutKey) : this(project, Fields(project), layoutKey, false) { }

        /// <summary>Использует полную схему шаблона в независимом табличном выборе.</summary>
        protected override SharedTaskTable<TemplateTableRow> CreatePredecessorFilterTable() => new TemplateTable(false, Fields(false), "TaskTable.templatePredecessorFilter.layout.txt", false);
        /// <summary>Копирует данные отображения без переноса изменений отметки в основной черновик.</summary>
        protected override TemplateTableRow CopyPredecessorFilterRow(TemplateTableRow row) => CopySelectionRow(row);

        /// <summary>Создаёт независимую строку выбора без переноса отметок.</summary>
        /// <param name="row">Строка исходной таблицы с доступными реквизитами.</param>
        internal static TemplateTableRow CopySelectionRow(TemplateTableRow row) => new TemplateTableRow {
            Task = row.Task, Plan = row.Plan, Number = row.Number, Previous = row.Previous, ReadOnly = row.ReadOnly,
            ProjectOffset = row.ProjectOffset, InitialOffset = row.InitialOffset, Check = row.Check, CheckKind = row.CheckKind };

        /// <summary>Представляет отсутствие связи отдельной строкой для общих команд выбора.</summary>
        protected override TemplateTableRow CreateEmptyPredecessorFilterRow() =>
            new TemplateTableRow { Number = 0, Task = new TemplateTask { Name = "Без предшественников" } };

        /// <summary>Передает единую схему столбцов общему контролу.</summary>
        private TemplateTable(bool project, TemplateField[] fields, string layoutKey, bool editable) : base(fields.Select(f => Column(f, project)).ToArray(),
            r => r.Checked, (r, v) => r.Checked = v, layoutKey)
        {
            this.fields = fields; Configure(false, editable);
            System.Diagnostics.Trace.WriteLine("TS-07 table " + layoutKey + ": " + string.Join(", ", fields.Select(field => field.ToString())));
        }

        /// <summary>Даты видны и редактируются в обоих режимах, разница определяется владельцем модели.</summary>
        private static TemplateField[] Fields(bool project) => project
            ? new[] { TemplateField.Number, TemplateField.Name, TemplateField.Person, TemplateField.Start, TemplateField.Finish,
                TemplateField.Days, TemplateField.Offset, TemplateField.Previous, TemplateField.Project, TemplateField.Color, TemplateField.Priority, TemplateField.Tags, TemplateField.Comment, TemplateField.Dependency, TemplateField.Check }
            : new[] { TemplateField.Number, TemplateField.Name, TemplateField.Person, TemplateField.Days, TemplateField.Start, TemplateField.Finish,
                TemplateField.Priority, TemplateField.Color, TemplateField.Placement, TemplateField.Offset, TemplateField.Previous, TemplateField.Tags, TemplateField.Comment, TemplateField.Dependency, TemplateField.Check };

        /// <summary>Описывает переиспользуемый UI столбца.</summary>
        private static TableColumn<TemplateTableRow> Column(TemplateField field, bool project)
        {
            var c = new TableColumn<TemplateTableRow> { Key = field.ToString(), Value = r => Text(r, field),
                Editable = field != TemplateField.Number && field != TemplateField.Check, Before = r => project ? Before(r, field) : "" };
            switch (field)
            {
                case TemplateField.Number: c.Title = "№"; c.Kind = TaskFilterKind.Number; c.Width = 62; break;
                case TemplateField.Name:
                    c.Title = "Наименование"; c.NameWidth = true; c.Width = 200;
                    c.TaggedName = r => TaskMetadata.NameWithMainTag(Text(r, field), r.Task.Tags);
                    c.TaggedBeforeName = r => TaskMetadata.NameWithMainTag(Before(r, field), r.Plan?.Initial?.Task.Tags);
                    break;
                case TemplateField.Person: c.Title = "Исполнитель"; c.Width = 130; break;
                case TemplateField.Days: c.Title = "Раб. дни"; c.Kind = TaskFilterKind.Number; c.Width = 76; break;
                case TemplateField.Priority: c.Title = "Приоритет"; c.Kind = TaskFilterKind.Number; c.Width = 95; c.Wrap = true; break;
                case TemplateField.Color: c.Title = "Цвет"; c.Kind = TaskFilterKind.Color; c.Width = 88; break;
                case TemplateField.Placement: c.Title = "Правило размещения"; c.Hint = PlacementHint; c.Width = 155; c.Wrap = true; break;
                case TemplateField.Offset: c.Title = "Смещение, раб. дн."; c.Hint = project ? ProjectOffsetHint : OffsetHint; c.Kind = TaskFilterKind.Number; c.Wrap = true; break;
                case TemplateField.Previous: c.Title = "Начать после №"; c.Kind = TaskFilterKind.Predecessors; c.Hint = PreviousHint; c.Width = 110; c.Wrap = true; break;
                case TemplateField.Start: c.Title = project ? "Начало" : "Расч. начало"; c.Kind = TaskFilterKind.Date; c.Minimum = 76; c.Width = 115; c.Wrap = !project; c.Editable = true; c.Error = r => !string.IsNullOrEmpty(r.Plan?.StartError); c.Diagnostic = r => r.Plan?.StartError; if (!project) c.Hint = ExampleDateHint; break;
                case TemplateField.Finish: c.Title = project ? "Окончание" : "Расч. окончание"; c.Kind = TaskFilterKind.Date; c.Minimum = 76; c.Width = 120; c.Wrap = !project; c.Editable = true; c.Error = r => !string.IsNullOrEmpty(r.Plan?.FinishError); c.Diagnostic = r => r.Plan?.FinishError; if (!project) c.Hint = ExampleDateHint; break;
                case TemplateField.Project: c.Title = "Проект"; c.Project = true; c.Width = 220; break;
                case TemplateField.Tags: c.Title = "Теги"; c.Kind = TaskFilterKind.Tags; c.Width = 125; break;
                case TemplateField.Comment: c.Title = "Комментарий"; c.Width = 145; break;
                case TemplateField.Dependency: c.Title = "Режим связи"; c.Width = 100; c.Wrap = true; break;
                case TemplateField.Check: c.Title = "Проверка"; c.Width = 120; c.Error = r => r.CheckKind == TemplateCheckKind.Error; c.Information = r => r.CheckKind == TemplateCheckKind.Information; c.Diagnostic = r => r.Check; break;
            }
            c.HelpMarker = !string.IsNullOrEmpty(c.Hint);
            return c;
        }

        /// <summary>Форматирует ссылки по нумерации соответствующего плана, независимо от сортировки и видимости.</summary>
        /// <param name="task">Задача со списком устойчивых ID предшественников.</param>
        /// <param name="numbers">Нумерация полного текущего или исходного плана.</param>
        internal static string PreviousText(TemplateTask task, IReadOnlyDictionary<long, int> numbers) =>
            numbers == null ? "" : string.Join("; ", task.Previous.Where(numbers.ContainsKey).Select(id => numbers[id]));

        /// <summary>Передаёт исходные поля задачи в штатную отрисовку старого и нового значения; проверка и выбор не являются данными задачи.</summary>
        /// <param name="row">Строка текущего представления.</param>
        /// <param name="field">Логическое поле таблицы.</param>
        internal static string Before(TemplateTableRow row, TemplateField field)
        {
            var initial = row.Plan?.Initial;
            if (initial == null) return "";
            switch (field)
            {
                case TemplateField.Number:
                    return row.Plan.InitialNumbers != null && row.Plan.InitialNumbers.TryGetValue(initial.Task.Id, out int number) ? number.ToString() : "";
                case TemplateField.Name: return initial.Task.Name;
                case TemplateField.Person: return initial.Task.Person;
                case TemplateField.Priority: return initial.Task.Priority.ToString();
                case TemplateField.Color: return TaskTableRow.ColorText(Color.FromArgb(initial.Task.Argb));
                case TemplateField.Tags: return TaskMetadata.TagText(initial.Task.Tags);
                case TemplateField.Comment: return initial.Task.Comment ?? "";
                case TemplateField.Dependency: return TaskMetadata.DependencyLabel(initial.Task.Mode, initial.Task.Previous.Count > 0);
                case TemplateField.Previous: return PreviousText(initial.Task, row.Plan.InitialNumbers);
                case TemplateField.Project: return initial.ProjectPaths;
                case TemplateField.Start: return TaskTableRow.DateText(initial.Start);
                case TemplateField.Finish: return TaskTableRow.DateText(initial.Finish);
                case TemplateField.Days: return initial.Task.Days.ToString();
                case TemplateField.Offset: return row.InitialOffset;
                default: return "";
            }
        }

        /// <summary>Отображает модель с общими форматами дат и цвета.</summary>
        internal static string Text(TemplateTableRow row, TemplateField field)
        {
            var t = row.Task;
            if (row.Number == 0 && t.Name == "Без предшественников")
                return field == TemplateField.Number ? "0" : field == TemplateField.Name ? t.Name : "";
            switch (field)
            {
                case TemplateField.Number: return row.Number.ToString();
                case TemplateField.Name: return t.Name;
                case TemplateField.Person: return t.Person;
                case TemplateField.Days: return t.Days.ToString();
                case TemplateField.Priority: return t.Priority.ToString();
                case TemplateField.Color: return TaskTableRow.ColorText(Color.FromArgb(t.Argb));
                case TemplateField.Placement: if (row.ReadOnly) return "—"; return Placements[(int)t.Placement];
                case TemplateField.Offset: if (row.ProjectOffset != null) return row.ProjectOffset; return t.Placement == TemplatePlacement.Automatic && !t.HasSoftOffset ? "—" : t.Offset.ToString();
                case TemplateField.Tags: return TaskMetadata.TagText(t.Tags);
                case TemplateField.Comment: return t.Comment ?? "";
                case TemplateField.Dependency: return TaskMetadata.DependencyLabel(t.Mode, t.Previous.Count > 0);
                case TemplateField.Previous: return row.Previous;
                case TemplateField.Start: return row.Plan == null ? "" : TaskTableRow.DateText(row.Plan.Start);
                case TemplateField.Finish: return row.Plan == null ? "" : TaskTableRow.DateText(row.Plan.Finish);
                case TemplateField.Project: return row.Plan?.ProjectPaths ?? "";
                case TemplateField.Check: return row.Check;
                default: return "";
            }
        }

        /// <summary>Направляет запрос к владельцу; общая таблица не изменяет граф.</summary>
        protected override void EditRows(TemplateTableRow[] rows, int field) => EditValue?.Invoke(rows, fields[field], null);
        /// <summary>Копирование в отмеченные видимые строки по общим правилам.</summary>
        protected override void CopyValue(TemplateTableRow source, TemplateTableRow[] targets, int field) =>
            EditValue?.Invoke(targets, fields[field], source);
    }
}
