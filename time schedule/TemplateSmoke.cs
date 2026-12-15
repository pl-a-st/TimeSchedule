#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace time_schedule
{
    /// <summary>Целевая проверка графа, переносимости и оптимистической записи на новой копии данных.</summary>
    internal static class TemplateSmoke
    {
        /// <summary>Независимый граф с развилкой, слиянием и обеими привязками.</summary>
        internal static ProjectTemplate Example()
        {
            return new ProjectTemplate { Name = "Испытания", Description = "Развилка и слияние", Tasks = new List<TemplateTask> {
                Row(1, "Анализ", 2), Row(2, "Методика", 3, 1), Row(3, "Оборудование", 1, 1), Row(4, "Испытания", 2, 2, 3),
                new TemplateTask { Id = 5, Name = "Заявка", Person = "Исполнитель", Days = 1, Placement = TemplatePlacement.AfterStart, Offset = 1 },
                new TemplateTask { Id = 6, Name = "Резерв", Person = "Исполнитель", Days = 1, Placement = TemplatePlacement.BeforeFinish, Offset = 2 }
            } };
        }
        /// <summary>Создает строку примера с заданными устойчивыми связями.</summary>
        private static TemplateTask Row(long id, string name, long days, params long[] parents) => new TemplateTask {
            Id = id, Name = name, Person = "Исполнитель", Days = days, Previous = parents.ToList() };
        /// <summary>Тестовый запуск не обращается к настроенному общему хранилищу.</summary>
        internal static int Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "TimeSchedule-template-smoke-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string log = Path.Combine(root, "smoke.log");
            try
            {
                Test(root);
                File.WriteAllText(log, "TS-07 PASS", new UTF8Encoding(true));
                return 0;
            }
            catch (Exception ex) when (ProjectTemplateStore.IsRecoverable(ex))
            {
                File.WriteAllText(log, "TS-07 FAIL " + ex, new UTF8Encoding(true));
                return 1;
            }
        }
        /// <summary>Проверяет обратный расчет, порядок, все входящие связи и запись файла.</summary>
        private static void Test(string root)
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime> { new DateTime(2026, 12, 7) }, Tree = new TreeProjects() };
            var model = Example();
            DateTime end = new DateTime(2026, 12, 12);
            var plan = TemplateSchedule.Calculate(model, end, settings);
            var byId = plan.ToDictionary(r => r.Task.Id);
            Assert(byId[4].Finish == new DateTime(2026, 12, 11), "Выходной срок");
            Assert(byId[4].Start == new DateTime(2026, 12, 10), "Длительность включительно");
            Assert(byId[2].Start == new DateTime(2026, 12, 4), "Праздник и выходные");
            Assert(byId[1].Start == new DateTime(2026, 12, 2), "Обратный расчет цепочки");
            Assert(byId[3].Start == new DateTime(2026, 12, 4), "Короткая ветвь начинается без паузы");
            Assert(byId[5].Start == new DateTime(2026, 12, 3), "Второй проход");
            Assert(byId[6].Finish == new DateTime(2026, 12, 9), "От окончания");
            Assert(TemplateSchedule.Previous(byId[4], plan) == 2, "Выбор наиболее позднего предшественника");
            var transfer = byId[4].Task;
            transfer.Tags = new[] { "Основной", "Второй; составной" };
            transfer.Comment = "Первая строка\r\nВторая";
            transfer.Mode = TaskDependencyMode.Hard;
            var spec = TemplateSchedule.Specs(plan, settings).Single(r => r.Id == 4);
            Assert(spec.Parents.SequenceEqual(transfer.Previous) && spec.Tags.SequenceEqual(transfer.Tags) &&
                spec.Comment == transfer.Comment && spec.Mode == TaskDependencyMode.Hard, "Полный граф и метаданные пакета");
            var reversed = model.Copy(); reversed.Tasks.Reverse();
            Assert(TemplateSchedule.Calculate(reversed, end, settings).All(r => r.Start == byId[r.Task.Id].Start && r.Finish == byId[r.Task.Id].Finish), "Независимость от порядка");
            var cyclic = model.Copy(); cyclic.Tasks[0].Previous.Add(4);
            Reject(() => TemplateSchedule.Calculate(cyclic, end, settings), "Цикл");
            var invalid = model.Copy(); invalid.Tasks[0].Placement = TemplatePlacement.AfterStart;
            Assert(TemplateSchedule.Calculate(invalid, end, settings).Single(r => r.Task.Id == 1).Start == byId[1].Start,
                "Связанная задача от начала в обратном расчёте");
            var allFromStart = model.Copy(); allFromStart.Tasks = allFromStart.Tasks.Where(t => t.Id == 5).ToList();
            Reject(() => TemplateSchedule.Calculate(allFromStart, end, settings), "Неопределенное начало");
            var paused = plan.Select(r => r.Copy()).ToList();
            var pausedRow = paused.Single(r => r.Task.Id == 3);
            pausedRow.Start = pausedRow.Finish = new DateTime(2026, 12, 8);
            Reject(() => TemplateSchedule.Cascade(paused, 3, settings), "Запрет ручной паузы");
            Reject(() => TemplateSchedule.Specs(paused, settings).ToList(), "Запрет публикации паузы");
            byId[1].Start = new DateTime(2026, 12, 3); byId[1].Finish = new DateTime(2026, 12, 4);
            TemplateSchedule.Cascade(plan, 1, settings);
            Assert(byId[4].Start == new DateTime(2026, 12, 11) && byId[4].Finish == new DateTime(2026, 12, 14), "Каскад слияния");
            TestAnchoredChain();
            TestBothDirections();
            TestDateEdits();
            TestSoftOffsets();
            TestCalendarResize();
            TestProjectOffsets();
            TestProjectComparison();
            TestProjectBoundaryTranslation();
            var duplicateRows = plan.Select(r => r.Copy()).ToList();
            var copied = TemplateSchedule.DuplicateRow(duplicateRows, 2);
            Assert(copied.Task.Id != 2 && copied.Task.Previous.SequenceEqual(byId[2].Task.Previous) &&
                duplicateRows[duplicateRows.FindIndex(r => r.Task.Id == 2) + 1].Task.Id == copied.Task.Id,
                "Общее дублирование строки с новым ID");
            TestCalendarLinks();
            TestStore(root, model);
        }
        /// <summary>Проверяет резерв мягкой связи с двумя предшественниками, смену направления и применение к другой дате.</summary>
        private static void TestSoftOffsets()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime>(), Tree = new TreeProjects() };
            var model = new ProjectTemplate { Name = "Мягкая связь", Direction = TemplateDirection.FromStart, Tasks = new List<TemplateTask> {
                Row(1, "Первая", 2), Row(2, "Вторая", 3), Row(3, "После обеих", 2, 1, 2) } };
            var child = model.Tasks[2]; child.Mode = TaskDependencyMode.Soft;
            DateTime start = new DateTime(2027, 1, 25);
            var plan = TemplateSchedule.Calculate(model, start, settings, model.Direction);
            var moved = plan.Single(r => r.Task.Id == 3).Copy();
            moved.Start = TemplateSchedule.Shift(moved.Start, 2, settings);
            moved.Finish = TemplateSchedule.Shift(moved.Finish, 2, settings);
            var result = TemplateSchedule.ResolveDateEdits(model, new[] { moved }, start, model.Direction, settings);
            Assert(child.HasSoftOffset && child.Offset == 2 && result.Single(r => r.Task.Id == 3).Start == moved.Start,
                "Мягкая связь: перенос графиком не меняет правило");
            var translated = TemplateSchedule.Calculate(model, start.AddDays(7), settings, model.Direction).Single(r => r.Task.Id == 3);
            Assert(translated.Start == moved.Start.AddDays(7), "Мягкая связь: применение шаблона на другой неделе");
            var reverse = TemplateSchedule.Calculate(model, moved.Finish, settings, TemplateDirection.FromFinish);
            var earliest = TaskMetadata.FirstWorkingAfter(reverse.Where(r => r.Task.Id != 3).Max(r => r.Finish), settings.Holidays);
            Assert(reverse.Single(r => r.Task.Id == 3).Start == TemplateSchedule.Shift(earliest, 2, settings),
                "Мягкая связь: обратный расчёт учитывает резерв");
            child.Mode = TaskDependencyMode.Hard; child.Offset = 0;
            var hard = TemplateSchedule.Calculate(model, start, settings, model.Direction);
            Assert(hard[2].Start == TaskMetadata.FirstWorkingAfter(hard.Take(2).Max(r => r.Finish), settings.Holidays),
                "Жёсткая связь: резерв снят");
        }

        /// <summary>Проверяет фиксированное окончание связанной задачи и ограничения последователей.</summary>
        private static void TestAnchoredChain()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime>(), Tree = new TreeProjects() };
            DateTime end = new DateTime(2027, 1, 29);
            var model = new ProjectTemplate { Name = "Обратный расчет", Tasks = new List<TemplateTask> {
                Row(1, "Новая задача", 1, 3), Row(2, "Новая задача2", 5), Row(3, "Новая задача 3", 10)
            } };
            model.Tasks[0].Placement = TemplatePlacement.BeforeFinish;
            model.Tasks[1].Placement = TemplatePlacement.AfterStart;
            var plan = TemplateSchedule.Calculate(model, end, settings).ToDictionary(r => r.Task.Id);
            Assert(plan[1].Start == end && plan[1].Finish == end, "Фиксированное окончание с предшественником");
            Assert(plan[3].Start == new DateTime(2027, 1, 15) && plan[3].Finish == new DateTime(2027, 1, 28), "Десять рабочих дней предшественника");
            Assert(plan[2].Start == plan[3].Start && plan[2].Finish == new DateTime(2027, 1, 21), "Независимая задача от начала");
            model.Tasks[2].Placement = TemplatePlacement.BeforeFinish; model.Tasks[2].Offset = 2;
            plan = TemplateSchedule.CalculateDraft(model, end, settings, model.Direction, out DateTime ignored).ToDictionary(r => r.Task.Id);
            Assert(plan[1].HasDateError && plan[3].HasDateError, "Пауза между фиксированными задачами отмечается ошибкой");
            Reject(() => TemplateSchedule.Calculate(model, end, settings), "Запрет фиксированной паузы");
            model.Tasks[2].Offset = 0;
            Reject(() => TemplateSchedule.Calculate(model, end, settings), "Действительный конфликт двух окончаний");
            model.Tasks[2].Placement = TemplatePlacement.Automatic;
            model.Tasks[0].Offset = 2;
            plan = TemplateSchedule.Calculate(model, end, settings).ToDictionary(r => r.Task.Id);
            Assert(plan[1].Finish == new DateTime(2027, 1, 27) && plan[3].Finish == new DateTime(2027, 1, 26), "Смещение связанного окончания");
            model.Tasks.Add(Row(4, "Другой последователь", 4, 3));
            plan = TemplateSchedule.CalculateDraft(model, end, settings, model.Direction, out ignored).ToDictionary(r => r.Task.Id);
            Assert(plan[3].Finish == new DateTime(2027, 1, 25) && plan[1].HasDateError, "Конфликт фиксированного окончания и более длинной ветви");
            model.Tasks[0].Placement = TemplatePlacement.Automatic; model.Tasks[0].Offset = 0;
            settings.Holidays.Add(new DateTime(2027, 1, 25));
            plan = TemplateSchedule.Calculate(model, end, settings).ToDictionary(r => r.Task.Id);
            Assert(plan[3].Finish == new DateTime(2027, 1, 22) && plan[1].Start == new DateTime(2027, 1, 26), "Учет нерабочего дня и закрытие паузы");
        }

        /// <summary>Зеркальные направления, связанная противоположная привязка и адресная диагностика.</summary>
        private static void TestBothDirections()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime>(), Tree = new TreeProjects() };
            var model = new ProjectTemplate { Name = "Направления", Tasks = new List<TemplateTask> {
                Row(1, "Первая", 2), Row(2, "Вторая", 3, 1), Row(3, "Независимая", 1) } };
            DateTime start = new DateTime(2027, 1, 25);
            var plan = TemplateSchedule.CalculateDraft(model, start, settings, TemplateDirection.FromStart, out DateTime finish);
            Assert(finish == new DateTime(2027, 1, 29) && plan[1].Start == new DateTime(2027, 1, 27), "Прямой расчёт");
            model.Tasks[1].Placement = TemplatePlacement.BeforeFinish;
            plan = TemplateSchedule.Calculate(model, start, settings, TemplateDirection.FromStart);
            Assert(plan[1].Finish == finish, "Связанная противоположная привязка в прямом расчёте");
            model.Tasks[0].Placement = TemplatePlacement.AfterStart; model.Tasks[0].Offset = 1;
            plan = TemplateSchedule.Calculate(model, start, settings, TemplateDirection.FromStart);
            Assert(plan[1].Finish == new DateTime(2027, 2, 1), "Граница пересчитана после смещения первичной привязки");
            model.Tasks[1].Placement = TemplatePlacement.AfterStart; model.Tasks[1].Offset = 0;
            plan = TemplateSchedule.CalculateDraft(model, start, settings, TemplateDirection.FromStart, out finish);
            Assert(plan[0].FinishError.Length > 0 && plan[1].StartError.Length > 0 && !plan[2].HasDateError, "Адресные ошибки дат");
            model.Tasks[0].Placement = TemplatePlacement.Automatic; model.Tasks[1].Placement = TemplatePlacement.Automatic;
            plan = TemplateSchedule.Calculate(model, start, settings, TemplateDirection.FromStart);
            Assert(plan[0].Start == start && plan[1].Finish == new DateTime(2027, 1, 29), "Восстановление после конфликта");
        }

        /// <summary>Редактирование даты с сохранением явной привязки и автоматический переход только для выбранной задачи.</summary>
        private static void TestDateEdits()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime>(), Tree = new TreeProjects() };
            DateTime start = new DateTime(2027, 1, 25);
            var model = new ProjectTemplate { Name = "Дата", Direction = TemplateDirection.FromStart,
                Tasks = new List<TemplateTask> { Row(1, "A", 2), Row(2, "B", 3, 1), Row(3, "C", 1) } };
            model.Tasks[0].Placement = TemplatePlacement.AfterStart;
            var plan = TemplateSchedule.CalculateDraft(model, start, settings, model.Direction, out DateTime opposite);
            var desired = plan[0].Copy();
            desired.Start = start.AddDays(1); desired.Finish = start.AddDays(2);
            var changed = model.Copy();
            var result = TemplateSchedule.ResolveDateEdits(changed, new[] { desired }, start, model.Direction, settings);
            Assert(changed.Tasks[0].Placement == TemplatePlacement.AfterStart && changed.Tasks[0].Offset == 1 &&
                model.Tasks[0].Offset == 0 && changed.Tasks[1].Placement == TemplatePlacement.Automatic &&
                result[1].Start == start.AddDays(3), "Смещение от начала и пересчёт цепочки без смены других правил");
            desired.Start = new DateTime(2027, 1, 22); desired.Finish = start;
            Reject(() => TemplateSchedule.ResolveDateEdits(model.Copy(), new[] { desired }, start, model.Direction, settings), "До начала проекта");
            desired = plan[2].Copy(); desired.Start = desired.Finish = start.AddDays(2);
            changed = model.Copy();
            TemplateSchedule.ResolveDateEdits(changed, new[] { desired }, start, model.Direction, settings);
            Assert(changed.Tasks[2].Placement == TemplatePlacement.AfterStart && changed.Tasks[2].Offset == 2 &&
                changed.Tasks[1].Placement == TemplatePlacement.Automatic, "Автоматическая привязка изменяется только у выбранной задачи");
            desired = plan[1].Copy(); desired.Finish = new DateTime(2027, 2, 1); desired.Task.Days = 4;
            changed = model.Copy();
            TemplateSchedule.ResolveDateEdits(changed, new[] { desired }, start, model.Direction, settings);
            Assert(changed.Tasks[1].Placement == TemplatePlacement.Automatic && changed.Tasks[1].Days == 4, "Автоматическая привязка сохраняется при изменении длительности");
            desired = plan[1].Copy(); desired.Start = start; desired.Finish = start.AddDays(2);
            Reject(() => TemplateSchedule.ResolveDateEdits(model.Copy(), new[] { desired }, start, model.Direction, settings), "Нарушение зависимости");
            var reversed = new ProjectTemplate { Name = "Обратный", Direction = TemplateDirection.FromFinish,
                Tasks = new List<TemplateTask> { Row(1, "A", 2), Row(2, "B", 1, 1) } };
            reversed.Tasks[1].Placement = TemplatePlacement.BeforeFinish;
            DateTime finish = new DateTime(2027, 1, 29);
            plan = TemplateSchedule.CalculateDraft(reversed, finish, settings, reversed.Direction, out opposite);
            desired = plan[1].Copy(); desired.Start = desired.Finish = finish.AddDays(-1);
            changed = reversed.Copy();
            TemplateSchedule.ResolveDateEdits(changed, new[] { desired }, finish, reversed.Direction, settings);
            Assert(changed.Tasks[1].Placement == TemplatePlacement.BeforeFinish && changed.Tasks[1].Offset == 1,
                "Смещение от окончания");
        }

        /// <summary>Растягивание в обе стороны сохраняет фиксированную границу и пересчитывает граф без паузы.</summary>
        private static void TestCalendarResize()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime>(), Tree = new TreeProjects() };
            var model = new ProjectTemplate { Name = "Календарь", Tasks = new List<TemplateTask> {
                Row(1, "A", 2), Row(2, "B", 2, 1), Row(3, "C", 1, 2) } };
            DateTime finish = new DateTime(2027, 1, 29);
            var original = TemplateSchedule.Calculate(model, finish, settings);
            var changed = original.Select(r => r.Copy()).ToList();
            var b = changed.Single(r => r.Task.Id == 2);
            b.Start = TemplateSchedule.Shift(b.Start, -1, settings); b.Task.Days++;
            TemplateSchedule.ReflowDateEdits(changed, new[] { 2L }, original, TemplateDirection.FromFinish, finish, settings);
            Assert(changed[0].Finish == TemplateSchedule.Shift(b.Start, -1, settings) &&
                changed[2].Finish == finish && b.Finish == original[1].Finish, "Обратное растягивание предшественников");
            DateTime start = new DateTime(2027, 1, 25);
            original = TemplateSchedule.Calculate(model, start, settings, TemplateDirection.FromStart);
            changed = original.Select(r => r.Copy()).ToList();
            b = changed.Single(r => r.Task.Id == 2);
            b.Finish = TemplateSchedule.Shift(b.Finish, 1, settings); b.Task.Days++;
            TemplateSchedule.ReflowDateEdits(changed, new[] { 2L }, original, TemplateDirection.FromStart, start, settings);
            Assert(changed[0].Start == start && changed[2].Start == TemplateSchedule.Shift(b.Finish, 1, settings) &&
                b.Start == original[1].Start, "Прямое растягивание последователей");
            changed = original.Select(r => r.Copy()).ToList();
            b = changed.Single(r => r.Task.Id == 2);
            b.Start = TemplateSchedule.Shift(b.Start, 1, settings);
            b.Finish = TemplateSchedule.Shift(b.Finish, 1, settings);
            TemplateSchedule.ReflowDateEdits(changed, new[] { 2L }, original, TemplateDirection.FromStart, start, settings, allowBackward: true);
            Assert(b.Task.Days == original[1].Task.Days && changed[0].Finish == TemplateSchedule.Shift(b.Start, -1, settings) &&
                changed[2].Start == TemplateSchedule.Shift(b.Finish, 1, settings), "Табличное изменение даты с сохранением длительности");
            changed = original.Select(r => r.Copy()).ToList();
            b = changed.Single(r => r.Task.Id == 2);
            b.Start = TemplateSchedule.Shift(b.Start, -1, settings); b.Task.Days++;
            Reject(() => TemplateSchedule.ReflowDateEdits(changed, new[] { 2L }, original, TemplateDirection.FromStart, start, settings, allowBackward: true),
                "Не смещать задачи раньше заданного начала проекта");
            var reversed = model.Copy();
            reversed.Direction = TemplateDirection.FromFinish;
            original = TemplateSchedule.Calculate(reversed, finish, settings);
            b = original[1].Copy();
            b.Start = TemplateSchedule.Shift(b.Start, -1, settings); b.Task.Days++;
            var result = TemplateSchedule.ResolveDateEdits(reversed, new[] { b }, finish, reversed.Direction, settings);
            Assert(result[0].Finish == TemplateSchedule.Shift(b.Start, -1, settings) && result[2].Finish == finish &&
                result[1].Finish == b.Finish, "Обратное растягивание переносимого шаблона");
        }

        /// <summary>Редактирование смещения в обе стороны, сохранение исходных дат и запрет пауз в связанном графе.</summary>
        private static void TestProjectOffsets()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime> { new DateTime(2027, 1, 26) }, Tree = new TreeProjects() };
            var model = new ProjectTemplate { Name = "Смещение", Tasks = new List<TemplateTask> {
                Row(1, "A", 2), Row(2, "B", 2, 1), Row(3, "C", 1, 2) } };
            DateTime anchor = new DateTime(2027, 1, 25);
            var original = TemplateSchedule.Calculate(model, anchor, settings, TemplateDirection.FromStart);
            foreach (var row in original) row.Initial = row.Copy();
            var changed = original.Select(r => r.Copy()).ToList();
            TemplateSchedule.MoveToOffset(changed[0], 1, anchor, TemplateDirection.FromStart, settings);
            TemplateSchedule.ReflowDateEdits(changed, new[] { 1L }, original, TemplateDirection.FromStart, anchor, settings, allowBackward: true);
            Assert(changed[0].Start == new DateTime(2027, 1, 27) &&
                changed[1].Start == new DateTime(2027, 1, 29) && changed[2].Start == new DateTime(2027, 2, 2),
                "Смещение от начала каскадно учитывает нерабочий день");
            Assert(changed.All(r => r.Task.Days == r.Initial.Task.Days) && changed[0].Initial.Start == anchor &&
                TemplateSchedule.ProjectOffset(changed[0], anchor, TemplateDirection.FromStart, settings) == 1 &&
                TemplateSchedule.ProjectOffset(changed[0].Initial, anchor, TemplateDirection.FromStart, settings) == 0,
                "Исходное смещение и даты не изменены");
            Assert(TemplateSchedule.DuplicateRow(changed, 1).Initial == null, "У дубликата нет исходника шаблона");
            anchor = new DateTime(2027, 2, 5);
            original = TemplateSchedule.Calculate(model, anchor, settings, TemplateDirection.FromFinish);
            changed = original.Select(r => r.Copy()).ToList();
            TemplateSchedule.MoveToOffset(changed[2], 1, anchor, TemplateDirection.FromFinish, settings);
            TemplateSchedule.ReflowDateEdits(changed, new[] { 3L }, original, TemplateDirection.FromFinish, anchor, settings, allowBackward: true);
            Assert(changed[2].Finish == new DateTime(2027, 2, 4) &&
                changed[1].Finish == new DateTime(2027, 2, 3) && changed[0].Finish == new DateTime(2027, 2, 1) &&
                TemplateSchedule.ProjectOffset(changed[2], anchor, TemplateDirection.FromFinish, settings) == 1,
                "Смещение от окончания пересчитывает предшественников");
            Reject(() => TemplateSchedule.MoveToOffset(changed[0], -1, anchor, TemplateDirection.FromFinish, settings),
                "Отрицательное смещение от заданной границы");
        }

        /// <summary>Проверяет исходные данные всех столбцов, включая ссылки после изменения логического порядка.</summary>
        private static void TestProjectComparison()
        {
            var task = Row(20, "Исходное имя", 3, 10);
            task.Person = "Первый"; task.Priority = 2;
            var row = new TemplatePlanRow { Task = task, Start = new DateTime(2027, 1, 25),
                Finish = new DateTime(2027, 1, 27), ProjectPaths = "Исходный проект" };
            row.Initial = row.Copy();
            row.InitialNumbers = new Dictionary<long, int> { { 10, 1 }, { 20, 2 } };
            var changed = row.Copy();
            changed.Task.Name = "Новое имя"; changed.Task.Person = "Второй"; changed.Task.Priority = 3;
            changed.Task.Argb = System.Drawing.Color.Red.ToArgb(); changed.Task.Days = 2;
            changed.Task.Previous.Clear(); changed.ProjectPaths = "";
            changed.Start = changed.Start.AddDays(2); changed.Finish = changed.Finish.AddDays(1);
            var view = new TemplateTableRow { Task = changed.Task, Plan = changed, Number = 1,
                Previous = "", ProjectOffset = "3", InitialOffset = "2" };
            var fields = new[] { TemplateField.Number, TemplateField.Name, TemplateField.Person, TemplateField.Start,
                TemplateField.Finish, TemplateField.Days, TemplateField.Offset, TemplateField.Previous,
                TemplateField.Project, TemplateField.Color, TemplateField.Priority };
            Assert(fields.All(f => !string.IsNullOrEmpty(TemplateTable.Before(view, f)) &&
                TemplateTable.Before(view, f) != TemplateTable.Text(view, f)), "Сравнение всех данных задачи с исходными");
            Assert(TemplateTable.Before(view, TemplateField.Number) == "2" &&
                TemplateTable.Before(view, TemplateField.Previous) == "1", "Исходная нумерация не зависит от удаления предшественника");
            Assert(TemplateTable.Before(view, TemplateField.Check) == "", "Диагностика не является историей изменений");
            var fresh = new TemplatePlanRow { Task = Row(30, "Новая", 1) };
            var freshView = new TemplateTableRow { Task = fresh.Task, Plan = fresh };
            Assert(fields.All(f => TemplateTable.Before(freshView, f) == ""), "У новой задачи нет исходных значений");
            fresh.Initial = fresh.Copy(); fresh.InitialNumbers = new Dictionary<long, int> { { 30, 1 } };
            fresh.ProjectPaths = "Проект"; fresh.Task.Previous.Add(20);
            Assert(TemplateTable.Before(freshView, TemplateField.Project) == "" &&
                TemplateTable.Before(freshView, TemplateField.Previous) == "", "Пустые поля не зачёркиваются");
            var duplicate = TemplateSchedule.DuplicateRow(new List<TemplatePlanRow> { changed }, 20);
            Assert(duplicate.Initial == null && duplicate.InitialNumbers == null, "Дубликат не получает чужой исходной нумерации");
            changed.Task.Name = row.Initial.Task.Name;
            Assert(TemplateTable.Before(view, TemplateField.Name) == TemplateTable.Text(view, TemplateField.Name),
                "Возвращённое исходное значение не зачёркивается");
        }

        /// <summary>Переносит изменённый черновик в обоих режимах без сброса снимков, графа и ручных полей.</summary>
        private static void TestProjectBoundaryTranslation()
        {
            var settings = new BatchSettings { Holidays = new HashSet<DateTime> { new DateTime(2027, 1, 26) }, Tree = new TreeProjects() };
            var model = new ProjectTemplate { Name = "Перенос", Tasks = new List<TemplateTask> {
                Row(1, "A", 2), Row(2, "B", 2, 1), Row(3, "C", 1) } };
            DateTime anchor = new DateTime(2027, 1, 25);
            var original = TemplateSchedule.CalculateDraft(model, anchor, settings, TemplateDirection.FromStart, out DateTime finish);
            var numbers = original.Select((r, i) => new { r.Task.Id, Number = i + 1 }).ToDictionary(r => r.Id, r => r.Number);
            foreach (var row in original) { row.Initial = row.Copy(); row.InitialNumbers = numbers; }
            var changed = original.Select(r => r.Copy()).ToList();
            TemplateSchedule.MoveToOffset(changed[0], 1, anchor, TemplateDirection.FromStart, settings);
            TemplateSchedule.ReflowDateEdits(changed, new[] { 1L }, original, TemplateDirection.FromStart, anchor, settings, allowBackward: true);
            changed[0].Task.Name = "Изменённая"; changed[0].Task.Person = "Другой"; changed[0].ProjectPaths = "Целевой проект";
            changed[0].Task.Priority = 3; changed[0].Task.Argb = System.Drawing.Color.Red.ToArgb();
            changed[1].Task.Days = 3; changed[1].Finish = TemplateSchedule.Shift(changed[1].Start, 2, settings);
            changed.RemoveAt(2);
            var added = TemplateSchedule.NewTask(changed.Select(r => r.Task), "Исполнитель");
            changed.Add(new TemplatePlanRow { Task = added, Start = anchor, Finish = anchor });
            changed.Reverse();
            DateTime nextAnchor = new DateTime(2027, 1, 27);
            var moved = TemplateSchedule.TranslateDraft(changed, anchor, nextAnchor, TemplateDirection.FromStart, settings, null, out DateTime? opposite);
            Assert(!opposite.HasValue && moved.Select(r => r.Task.Id).SequenceEqual(changed.Select(r => r.Task.Id)) &&
                moved.All(r => !r.HasDateError), "Состав, порядок и связи сохранены");
            var a = moved.Single(r => r.Task.Id == 1); var before = changed.Single(r => r.Task.Id == 1);
            Assert(a.Task.Name == before.Task.Name && a.Task.Person == before.Task.Person && a.ProjectPaths == before.ProjectPaths &&
                a.Task.Priority == before.Task.Priority && a.Task.Argb == before.Task.Argb && a.Initial.Task.Name == "A" &&
                a.InitialNumbers[1] == 1 && a.InitialNumbers[3] == 3, "Ручные поля и исходная нумерация сохранены");
            Assert(a.Start == new DateTime(2027, 1, 28) && a.Initial.Start == nextAnchor && before.Initial.Start == anchor &&
                TemplateSchedule.ProjectOffset(a, nextAnchor, TemplateDirection.FromStart, settings) == 1 &&
                moved.Single(r => r.Task.Id == 2).Task.Days == 3 &&
                moved.Single(r => r.Task.Id == added.Id).Initial == null, "Даты, смещение и исходный снимок перенесены одинаково");
            DateTime currentFinish = moved.Max(r => r.Finish);
            DateTime nextFinish = TemplateSchedule.Shift(currentFinish, -2, settings);
            var reverse = TemplateSchedule.TranslateDraft(moved, currentFinish, nextFinish, TemplateDirection.FromFinish, settings, null, out opposite);
            Assert(reverse.Max(r => r.Finish) == nextFinish && reverse.All(r => !r.HasDateError) &&
                reverse.Zip(moved, (r, old) => r.Start == TemplateSchedule.Shift(old.Start, -2, settings) && r.Task.Days == old.Task.Days).All(v => v),
                "Обратный перенос сохраняет все длительности и даты относительно общей границы");
            var untouched = TemplateSchedule.TranslateDraft(original, anchor, nextAnchor, TemplateDirection.FromStart, settings, finish, out opposite);
            Assert(opposite == TemplateSchedule.Shift(finish, 1, settings) &&
                untouched.All(r => r.Start == r.Initial.Start && r.Finish == r.Initial.Finish), "Перенос без ручных правок не создаёт зачёркивания");
        }

        /// <summary>Горизонтальные наконечники при смежных датах и разных дорожках.</summary>
        private static void TestCalendarLinks()
        {
            var a = new System.Drawing.Rectangle(3, 3, 70, 26);
            var b = new System.Drawing.Rectangle(78, 3, 70, 26);
            var route = CalendarLinks.Route(a, b, 90);
            Assert(route != null && route.Length == 2 && route[0].Y == a.Bottom - 4 &&
                route[1].X == b.Left + b.Width / 2 && route[1].Y == b.Bottom - 4, "Горизонтальная стрелка под текстом");
            a = new System.Drawing.Rectangle(3, 34, 70, 26);
            b = new System.Drawing.Rectangle(153, 3, 70, 26);
            route = CalendarLinks.Route(a, b, 90);
            Assert(route != null && route.Length >= 2 && route.Distinct().Count() == route.Length &&
                route[route.Length - 2].Y == route.Last().Y, "Связь между дорожками с горизонтальной стрелкой");
        }

        /// <summary>Проверяет сохранение, независимую копию, конфликт и поврежденный соседний файл.</summary>
        private static void TestStore(string root, ProjectTemplate model)
        {
            var store = new ProjectTemplateStore(Path.Combine(root, Constants.TASKS_BIN));
            string saved = store.Save(model, null);
            Assert(Path.GetFileName(saved) == ProjectTemplateStore.FileNameFor(model.Name), "Имя файла соответствует названию");
            Reject(() => ProjectTemplateStore.FileNameFor("Имя: файл"), "Запрет спецсимволов");
            Reject(() => ProjectTemplateStore.FileNameFor("CON"), "Запрет системного имени");
            Reject(() => ProjectTemplateStore.FileNameFor("Имя."), "Запрет точки в конце");
            var first = store.Read().Single();
            Assert(first.Template != null && first.Template.Direction == TemplateDirection.FromFinish && first.Template.Tasks.Count == 6, "Чтение переносимого файла");
            var updated = first.Template.Copy(); updated.Name = "Измененный"; updated.Direction = TemplateDirection.FromStart;
            store.Save(updated, first);
            Assert(store.Read().Single().Template.Direction == TemplateDirection.FromStart, "Сохранённое направление и чтение");
            Reject(() => store.Save(model, first), "Конфликт ревизии");
            var duplicate = updated.Copy(true); Assert(duplicate.Direction == TemplateDirection.FromStart, "Копия сохраняет направление"); duplicate.Name = "Копия"; store.Save(duplicate, null);
            File.WriteAllText(Path.Combine(root, "ProjectTemplates", "bad.template.json"), "{");
            var entries = store.Read();
            Assert(entries.Count == 3 && entries.Count(e => e.Error != null) == 1, "Поврежденный сосед");
            string external = Path.Combine(root, "Другой каталог", ProjectTemplateStore.FileNameFor(updated.Name));
            var externalCopy = updated.Copy(true);
            store.Save(externalCopy, null, external);
            var reopened = new ProjectTemplateStore(Path.Combine(root, Constants.TASKS_BIN));
            var selected = reopened.Read().Single(e => ProjectTemplateStore.SamePath(e.Path, external));
            Assert(selected.Template.Id == externalCopy.Id && selected.Template.Id != updated.Id &&
                selected.Template.Direction == updated.Direction && selected.Template.Name == updated.Name, "Копия с тем же названием и новым ID");
            byte[] original = File.ReadAllBytes(external);
            Reject(() => store.Save(updated.Copy(true), null, external), "Не перезаписывать файл при копировании");
            Assert(original.SequenceEqual(File.ReadAllBytes(external)), "Содержимое занятого файла сохранено");
            externalCopy.Name = "Изменение внешнего файла";
            string renamed = Path.Combine(Path.GetDirectoryName(external), ProjectTemplateStore.FileNameFor(externalCopy.Name));
            File.WriteAllBytes(renamed, original);
            Reject(() => reopened.Save(externalCopy, selected, renamed), "Запрет перезаписи при переименовании");
            Assert(original.SequenceEqual(File.ReadAllBytes(external)) && original.SequenceEqual(File.ReadAllBytes(renamed)),
                "Оба файла сохранены при занятом адресе");
            File.Delete(renamed);
            reopened.Save(externalCopy, selected, renamed);
            Assert(!File.Exists(external) && File.Exists(renamed) &&
                reopened.Read().Any(e => ProjectTemplateStore.SamePath(e.Path, renamed) && e.Template.Id == externalCopy.Id),
                "Переименование внешнего файла и обновление адреса");
            Reject(() => store.Save(externalCopy, selected), "Конфликт внешней ревизии");
            string imported = Path.Combine(root, "Перенос", "Импорт.template.json");
            var other = new ProjectTemplateStore(Path.Combine(root, "Перенос", Constants.TASKS_BIN));
            var importCopy = updated.Copy(true); other.Save(importCopy, null, imported);
            store.Register(imported); store.Register(imported);
            Assert(reopened.Read().Count(e => ProjectTemplateStore.SamePath(e.Path, imported)) == 1, "Повторное подключение без дубля");
            Assert(reopened.Read().Single(e => ProjectTemplateStore.SamePath(e.Path, imported)).Template.Id == importCopy.Id,
                "Переносимый файл подключается без изменения ID");
            string duplicatePath = Path.Combine(root, "Перенос", "Повтор.template.json");
            File.Copy(imported, duplicatePath);
            Reject(() => store.Register(duplicatePath), "Подключение повторного ID");
            File.Delete(renamed);
            Assert(reopened.Read().Any(e => ProjectTemplateStore.SamePath(e.Path, renamed) && e.Error != null) &&
                reopened.Read().Any(e => e.Template != null && e.Template.Id == updated.Id),
                "Недоступный внешний файл не скрывает остальные шаблоны");
            Assert(!TaskStore.HasTaskData(Path.Combine(root, Constants.TASKS_BIN)), "Шаблон не пишет базу задач");
        }
        /// <summary>Утверждение проверочного сценария.</summary>
        private static void Assert(bool value, string name)
        { if (!value) throw new InvalidDataException("Проверка: " + name); }
        /// <summary>Ожидает контролируемый отказ.</summary>
        private static void Reject(Action action, string name)
        {
            try { action(); }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException) { return; }
            throw new InvalidDataException("Не было отказа: " + name);
        }
    }
}
#endif
