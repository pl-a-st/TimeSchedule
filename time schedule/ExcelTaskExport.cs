using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Diagnostics;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace time_schedule
{
    /// <summary>Проверенный план экспорта с ревизиями файлов и согласованной областью изменения.</summary>
    internal sealed class ExcelExportPlan
    {
        /// <summary>Независимая раскладка записи.</summary>
        internal ExcelMapping Mapping;
        /// <summary>Фактическое имя целевого листа.</summary>
        internal string SheetName;
        /// <summary>Нужно создать отсутствующий лист.</summary>
        internal bool CreateSheet;
        /// <summary>Рабочие листы, которые надо добавить в указанном порядке.</summary>
        internal string[] NewSheetNames = Array.Empty<string>();
        /// <summary>Последняя строка явной очистки.</summary>
        internal int ClearThrough;
        /// <summary>Число заполненных ячеек в изменяемой области и ниже неё.</summary>
        internal int Occupied, Tail;
        /// <summary>Ревизии исходной книги и существующего результата.</summary>
        internal string TemplateHash, OutputHash;
        /// <summary>Согласованное уникальное имя дополнительного листа; null — не выгружать.</summary>
        internal string JournalSheetName;
        /// <summary>Неизменяемый индекс истории того же снимка, что выбранные задачи; не хранится в профиле.</summary>
        internal DateJournalIndex Journal;
    }

    /// <summary>Формирует книгу без автоматизации Excel, сохраняя шаблон и не публикуя частично записанный файл.</summary>
    internal static class ExcelTaskExport
    {
        /// <summary>Формирует временную книгу без шаблона или из его копии; публикует только после закрытия пакета.</summary>
        /// <param name="path">Целевой путь XLSM.</param>
        /// <param name="template">Штатный путь XLSM, защищённый от записи даже в режиме пустой книги.</param>
        /// <param name="tasks">Снимок выбранных задач.</param>
        /// <param name="overwrite">Разрешение заменить существующий результат.</param>
        /// <param name="plan">Проверенный план или null для стандартного программного вызова.</param>
        internal static void Write(string path, string template, ListTasks tasks, bool overwrite, ExcelExportPlan plan = null)
        {
            path = Path.GetFullPath(path); template = Path.GetFullPath(template);
            EnsureSeparateOutput(template, path);
            bool useTemplate = plan == null ? File.Exists(template) : !plan.Mapping.CreateWithoutTemplate;
            if (plan != null && !plan.Mapping.IsStandard)
                plan.Mapping.Validate(tasks.Tasks.Count);
            else if (tasks.Tasks.Count > 1048575) throw new InvalidDataException("Слишком много строк для листа Excel.");
            if (plan != null && !plan.Mapping.IsStandard && plan.Mapping.Columns.Any(c => c.Field == TaskField.Previous))
                throw new InvalidDataException("Повторно проверьте раскладку: поле «Начать после №» теперь сохраняет полный список предшественников.");
            string temp = Path.Combine(Path.GetDirectoryName(path), ".TimeSchedule-" + Guid.NewGuid().ToString("N") + ".xlsm");
            var watch = Stopwatch.StartNew();
            try
            {
                if (useTemplate)
                {
                    if (plan != null && (plan.TemplateHash == null || plan.TemplateHash != Fingerprint(template)))
                        throw new IOException("Шаблон книги изменился после предпросмотра. Повторите экспорт.");
                    File.Copy(template, temp);
                    if (plan != null && (plan.TemplateHash != Fingerprint(temp) || plan.TemplateHash != Fingerprint(template)))
                        throw new IOException("Шаблон книги изменился после предпросмотра. Повторите экспорт.");
                }
                else CreateWorkbook(temp, plan?.NewSheetNames.FirstOrDefault() ?? "Задачи");
                using (var book = SpreadsheetDocument.Open(temp, true))
                {
                    var workbook = book.WorkbookPart;
                    if (plan == null)
                    {
                        var first = workbook?.Workbook.Sheets?.Elements<Sheet>().FirstOrDefault();
                        if (first == null || !(workbook.GetPartById(first.Id.Value) is WorksheetPart sheet))
                            throw new InvalidDataException("Первый лист шаблона не является рабочим листом.");
                        FillSheet(workbook, sheet, tasks, null);
                    }
                    else
                    {
                        foreach (string name in plan.NewSheetNames)
                            if (FindSheet(workbook, name, true) == null) AddSheet(workbook, name);
                        var target = FindSheet(workbook, plan.SheetName, false);
                        if (plan.Mapping.IsStandard) FillSheet(workbook, target, tasks, plan.Journal);
                        else
                        {
                            CheckConflicts(target, plan, tasks.Tasks.Count);
                            FillMappedSheet(workbook, target, tasks, plan);
                        }
                        if (plan.JournalSheetName != null) FillJournalSheet(workbook, tasks, plan);
                    }
                    if (workbook.CalculationChainPart != null) workbook.DeletePart(workbook.CalculationChainPart);
                    if (workbook.Workbook.CalculationProperties == null)
                        workbook.Workbook.CalculationProperties = new CalculationProperties();
                    workbook.Workbook.CalculationProperties.FullCalculationOnLoad = true;
                    workbook.Workbook.Save();
                }
                Publish(temp, path, overwrite, plan);
                Trace.WriteLine("TimeSchedule OpenXml export: rows=" + tasks.Tasks.Count + "; ms=" + watch.ElapsedMilliseconds);
            }
            finally
            {
                if (File.Exists(temp))
                    try { File.Delete(temp); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    { Trace.WriteLine("Не удалось удалить временную книгу: " + ex); }
            }
        }

        /// <summary>Публикует результат под межпроцессной блокировкой, проверяя согласованную ревизию назначения.</summary>
        /// <param name="temp">Полностью закрытая временная книга.</param>
        /// <param name="path">Физический путь результата.</param>
        /// <param name="overwrite">Явное разрешение заменить файл результата.</param>
        /// <param name="plan">Проверенный план или null для прежнего программного вызова.</param>
        private static void Publish(string temp, string path, bool overwrite, ExcelExportPlan plan)
        {
            if (plan == null)
            {
                if (overwrite && File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return;
            }
            using (var gate = new FileStream(path + ".ts-export.lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
                if (plan.OutputHash != Fingerprint(path))
                    throw new IOException("Файл результата изменился после подтверждения. Повторите экспорт.");
                if (overwrite && File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
        }

        /// <summary>Строит проверяемый план записи без изменения исходной и выходной книг.</summary>
        /// <param name="template">Штатная книга-шаблон.</param>
        /// <param name="output">Файл результата.</param>
        /// <param name="mapping">Снимок пользовательского сопоставления.</param>
        /// <param name="count">Количество отмеченных задач.</param>
        /// <param name="clearThrough">Последняя строка явной очистки, ноль — не очищать хвост.</param>
        /// <param name="includeJournal">Создать отдельный лист истории выбранных задач.</param>
        internal static ExcelExportPlan Preview(string template, string output, ExcelMapping mapping, int count, int clearThrough, bool includeJournal = false)
        {
            mapping = mapping.WithUnifiedPrevious();
            mapping.Validate(count);
            if (!mapping.Export) throw new InvalidDataException("Выбран шаблон импорта.");
            EnsureSeparateOutput(template, output);
            if (clearThrough != 0 && (clearThrough < mapping.FirstRow + count - 1 || clearThrough > ExcelMapping.MaxRow))
                throw new InvalidDataException("Последняя строка очистки должна быть не раньше конца данных.");
            var plan = new ExcelExportPlan { Mapping = mapping.Copy(), ClearThrough = clearThrough,
                TemplateHash = mapping.CreateWithoutTemplate ? null : Fingerprint(template), OutputHash = Fingerprint(output) };
            if (mapping.CreateWithoutTemplate)
            {
                ResolveExportSheet(plan, Array.Empty<string>(), Array.Empty<string>());
                if (includeJournal) ResolveJournalSheet(plan, Array.Empty<string>());
                return plan;
            }
            if (plan.TemplateHash == null)
                throw new FileNotFoundException("Книга-шаблон не найдена. Выберите создание книги без шаблона или восстановите файл: " + template, template);
            using (var stream = File.Open(template, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var book = SpreadsheetDocument.Open(stream, false))
            {
                var workbook = book.WorkbookPart;
                var entries = workbook.Workbook.Sheets.Elements<Sheet>().ToArray();
                var names = entries.Where(s => s.Id != null && workbook.GetPartById(s.Id.Value) is WorksheetPart)
                    .Select(s => s.Name.Value).ToArray();
                ResolveExportSheet(plan, names, entries.Select(s => s.Name.Value).ToArray());
                if (includeJournal) ResolveJournalSheet(plan, entries.Select(s => s.Name.Value));
                if (!plan.CreateSheet)
                {
                    var sheet = FindSheet(workbook, plan.SheetName, false);
                    if (mapping.IsStandard) { PreviewStandardHeaders(workbook, sheet, plan.Mapping); ResolveStandardMetadata(workbook, sheet, plan.Mapping, count); }
                    if (!mapping.IsStandard) CheckConflicts(sheet, plan, count);
                }
            }
            if (plan.TemplateHash != Fingerprint(template)) throw new IOException("Шаблон книги изменился во время проверки.");
            return plan;
        }

        /// <summary>Выбирает новое имя листа журнала, не заменяя никакие листы шаблона.</summary>
        /// <param name="plan">Согласуемая раскладка книги.</param>
        /// <param name="names">Все уже существующие имена листов.</param>
        private static void ResolveJournalSheet(ExcelExportPlan plan, IEnumerable<string> names)
        {
            var occupied = new HashSet<string>(names.Concat(plan.NewSheetNames).Concat(new[] { plan.SheetName }), StringComparer.OrdinalIgnoreCase);
            const string title = "Журнал изменений";
            string name = title;
            for (int i = 2; occupied.Contains(name); i++) name = title + " (" + i + ")";
            ExcelMapping.ValidateSheet(name);
            plan.JournalSheetName = name;
        }

        /// <summary>Запрещает использовать штатную книгу-шаблон в качестве результата в любом режиме.</summary>
        /// <param name="template">Защищённый путь исходного шаблона.</param>
        /// <param name="output">Выбранный путь новой книги.</param>
        private static void EnsureSeparateOutput(string template, string output)
        {
            if (string.Equals(Path.GetFullPath(template), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Нельзя записывать результат в книгу-шаблон. Укажите другой файл.");
        }

        /// <summary>Разрешает имя или порядковый номер рабочего листа; недостающие вкладки добавляются последовательно.</summary>
        /// <param name="plan">Проверяемый план записи.</param>
        /// <param name="names">Имена рабочих листов в порядке книги.</param>
        /// <param name="allNames">Все названия вкладок, включая диаграммы, для проверки уникальности.</param>
        private static void ResolveExportSheet(ExcelExportPlan plan, string[] names, string[] allNames)
        {
            var mapping = plan.Mapping;
            int index = mapping.ResolveSheetIndex(names);
            if (index >= 0 && index < names.Length) { plan.SheetName = names[index]; return; }
            var used = new HashSet<string>(allNames, StringComparer.OrdinalIgnoreCase);
            var missing = new List<string>();
            if (mapping.SheetNumber > 0)
            {
                int count = mapping.SheetNumber - names.Length;
                if (count > 1000) throw new InvalidDataException("За одну операцию можно создать не более 1000 рабочих листов.");
                for (int i = names.Length + 1; i <= mapping.SheetNumber; i++)
                {
                    string name = mapping.IsStandard && i == 1 ? "Задачи" : "Лист " + i.ToString(CultureInfo.InvariantCulture);
                    string candidate = name;
                    for (int suffix = 2; !used.Add(candidate); suffix++) candidate = name + " (" + suffix + ")";
                    missing.Add(candidate);
                }
            }
            else
            {
                string name = string.IsNullOrEmpty(mapping.Sheet) ? "Задачи" : mapping.Sheet;
                if (!used.Add(name)) throw new InvalidDataException("Имя уже занято вкладкой, не являющейся рабочим листом: " + name);
                missing.Add(name);
            }
            plan.NewSheetNames = missing.ToArray();
            plan.CreateSheet = true; plan.SheetName = missing.Last();
        }

        /// <summary>Показывает фактические сохраняемые заголовки стандартного шаблона без записи.</summary>
        /// <param name="workbook">Часть книги с общими строками.</param>
        /// <param name="sheet">Первый рабочий лист штатного шаблона.</param>
        /// <param name="mapping">Копия стандартной раскладки для предпросмотра.</param>
        private static void PreviewStandardHeaders(WorkbookPart workbook, WorksheetPart sheet, ExcelMapping mapping)
        {
            var header = sheet.Worksheet.GetFirstChild<SheetData>()?.Elements<Row>().FirstOrDefault(r => r.RowIndex?.Value == 1);
            if (header == null || !HasStandardHeaders(header)) return;
            var strings = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
                .Select(ExcelTaskImport.RichText).ToArray() ?? Array.Empty<string>();
            foreach (var column in mapping.Columns.Where(c => c.Column < 7))
            {
                var cell = header.Elements<Cell>().FirstOrDefault(c => Index(c) == column.Column);
                column.Header = cell == null ? "" : ExcelTaskImport.Display(ExcelTaskImport.CellValue(cell, strings));
            }
        }

        /// <summary>Определяет, сохраняет ли стандартный экспорт существующие заголовки A–G.</summary>
        private static bool HasStandardHeaders(Row header) => header.Elements<Cell>().Any(c => Index(c) >= 0 && Index(c) <= 6 &&
            (c.CellValue != null || c.InlineString != null || c.CellFormula != null));

        /// <summary>Контрольная сумма файла, null означает отсутствие файла.</summary>
        private static string Fingerprint(string path)
        {
            if (!File.Exists(path)) return null;
            using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(stream));
        }

        /// <summary>Находит лист по имени и не подменяет его другой вкладкой.</summary>
        /// <param name="workbook">Открытая книга.</param>
        /// <param name="name">Согласованное имя листа.</param>
        /// <param name="allowMissing">Допуск явно подтверждённого создания.</param>
        private static WorksheetPart FindSheet(WorkbookPart workbook, string name, bool allowMissing)
        {
            var sheet = workbook.Workbook.Sheets.Elements<Sheet>().FirstOrDefault(s =>
                string.Equals(s.Name.Value, name, StringComparison.OrdinalIgnoreCase));
            if (sheet == null && allowMissing) return null;
            if (sheet == null || !(workbook.GetPartById(sheet.Id.Value) is WorksheetPart result))
                throw new InvalidDataException("Выбранный лист не является рабочим листом: " + name);
            return result;
        }

        /// <summary>Добавляет только согласованный новый рабочий лист.</summary>
        /// <param name="workbook">Временная копия книги.</param>
        /// <param name="name">Проверенное уникальное имя.</param>
        private static WorksheetPart AddSheet(WorkbookPart workbook, string name)
        {
            var sheet = workbook.AddNewPart<WorksheetPart>();
            sheet.Worksheet = new Worksheet(new SheetData());
            var sheets = workbook.Workbook.Sheets;
            uint id = checked(sheets.Elements<Sheet>().Select(s => s.SheetId.Value).DefaultIfEmpty(0u).Max() + 1);
            sheets.Append(new Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = id, Name = name });
            sheet.Worksheet.Save();
            return sheet;
        }

        /// <summary>Проверяет область записи и очистки, включая диапазоны формул и объединённых ячеек.</summary>
        /// <param name="sheet">Рабочий лист временной копии или источника.</param>
        /// <param name="plan">Согласованная область записи и очистки.</param>
        /// <param name="count">Количество задач.</param>
        private static void CheckConflicts(WorksheetPart sheet, ExcelExportPlan plan, int count)
        {
            var mapping = plan.Mapping; int last = mapping.FirstRow + count - 1;
            var columns = new HashSet<int>(mapping.Columns.Select(c => c.Column));
            int end = Math.Max(last, plan.ClearThrough);
            bool TargetRow(int row) => (row >= mapping.FirstRow && row <= end) ||
                (mapping.WriteHeaders && row == mapping.HeaderRow);
            var data = sheet.Worksheet.GetFirstChild<SheetData>();
            if (data == null) throw new InvalidDataException("На листе отсутствует область данных.");
            plan.Occupied = 0; plan.Tail = 0;
            foreach (var merge in sheet.Worksheet.Descendants<MergeCell>())
                if (Intersects(merge.Reference?.Value, mapping, end))
                    throw new InvalidDataException("Объединённые ячейки в области записи: " + merge.Reference);
            if (data.Elements<Row>().Any(r => r.RowIndex == null || r.RowIndex.Value < 1 ||
                r.RowIndex.Value > ExcelMapping.MaxRow))
                throw new InvalidDataException("В целевом листе есть строка без допустимого номера.");
            foreach (var cell in data.Descendants<Cell>())
            {
                if (cell.CellFormula?.Reference != null && Intersects(cell.CellFormula.Reference.Value, mapping, end))
                    throw new InvalidDataException("Диапазон формулы пересекает область записи: " + cell.CellFormula.Reference);
                if (cell.CellReference == null)
                    throw new InvalidDataException("В шаблоне есть ячейка без адреса.");
                int column = Index(cell);
                int row = RowNumber(cell.CellReference.Value);
                if (!(cell.Parent is Row physicalRow) || physicalRow.RowIndex.Value != row || column < 0 || column >= ExcelMapping.ColumnCount)
                    throw new InvalidDataException("Некорректный адрес ячейки: " + cell.CellReference);
                if (!columns.Contains(column)) continue;
                bool filled = cell.CellFormula != null || cell.CellValue != null || cell.InlineString != null;
                if (!filled) continue;
                if (TargetRow(row))
                {
                    if (cell.CellFormula != null) throw new InvalidDataException("Формула в области записи: " + cell.CellReference);
                    plan.Occupied++;
                }
                else if (row > end) plan.Tail++;
            }
        }

        /// <summary>Выделяет номер строки из адреса Excel.</summary>
        private static int RowNumber(string address)
        {
            string digits = new string(address.Where(char.IsDigit).ToArray());
            if (!int.TryParse(digits, out int row) || row < 1 || row > ExcelMapping.MaxRow)
                throw new InvalidDataException("Недопустимый адрес ячейки: " + address);
            return row;
        }

        /// <summary>Проверяет пересечение прямоугольника Excel с фактически назначенными столбцами и строками.</summary>
        /// <param name="reference">Адрес объединения либо диапазона формулы.</param>
        /// <param name="mapping">Физические столбцы и начало данных.</param>
        /// <param name="end">Последняя изменяемая строка.</param>
        private static bool Intersects(string reference, ExcelMapping mapping, int end)
        {
            if (string.IsNullOrEmpty(reference)) return false;
            var parts = reference.Replace("$", "").Split(':');
            int first = RowNumber(parts[0]), last = RowNumber(parts[parts.Length - 1]);
            int left = ExcelTaskImport.ColumnIndex(parts[0]), right = ExcelTaskImport.ColumnIndex(parts[parts.Length - 1]);
            bool rows = (first <= end && last >= mapping.FirstRow) ||
                (mapping.WriteHeaders && first <= mapping.HeaderRow && last >= mapping.HeaderRow);
            return rows && mapping.Columns.Any(c => c.Column >= left && c.Column <= right);
        }

        /// <summary>Записывает только назначенные ячейки с индивидуальными заголовками и сохранением стилей.</summary>
        /// <param name="workbook">Временная книга.</param>
        /// <param name="sheet">Согласованный рабочий лист.</param>
        /// <param name="tasks">Отмеченные сохранённые задачи.</param>
        /// <param name="plan">Проверенная область и правила заголовков.</param>
        private static void FillMappedSheet(WorkbookPart workbook, WorksheetPart sheet, ListTasks tasks, ExcelExportPlan plan)
        {
            var mapping = plan.Mapping;
            var data = sheet.Worksheet.GetFirstChild<SheetData>();
            var rows = data.Elements<Row>().Where(r => r.RowIndex != null).ToDictionary(r => r.RowIndex.Value);
            if (mapping.WriteHeaders)
            {
                var header = GetRow(data, rows, (uint)mapping.HeaderRow);
                foreach (var column in mapping.Columns) SetCell(header, column.Column, column.Header ?? "");
            }
            int last = mapping.FirstRow + tasks.Tasks.Count - 1;
            if (plan.ClearThrough > last)
            {
                var columns = new HashSet<int>(mapping.Columns.Select(c => c.Column));
                foreach (var row in rows.Values.Where(r => r.RowIndex.Value > last && r.RowIndex.Value <= plan.ClearThrough))
                    foreach (var cell in row.Elements<Cell>().Where(c => columns.Contains(Index(c)))) ClearCell(cell);
            }
            bool date1904 = workbook.Workbook.WorkbookProperties?.Date1904?.Value == true;
            ExportStyles dates = null;
            bool history = mapping.Columns.Any(c => c.Field == TaskField.RecentDateChanges);
            var historyWidths = mapping.Columns.Where(c => c.Field == TaskField.RecentDateChanges)
                .ToDictionary(c => c.Column, c => EnsureHistoryWidth(sheet, c.Column));
            for (int i = 0; i < tasks.Tasks.Count; i++)
            {
                Task task = tasks.Tasks[i];
                var row = GetRow(data, rows, (uint)(mapping.FirstRow + i));
                object[] values = { task.Number, task.Name, ExportDate(task.DateStart, date1904),
                    ExportDate(task.DateFinish, date1904), task.CountWorkingDays, task.PersonFamaly,
                    task.TaskNumberAfter, TaskProjectPaths.Format(task.GetTreeProjects()), null, null, null,
                    TaskMetadata.ExcelTagText(task.Tags), task.Comment ?? "", TaskMetadata.DependencyLabel(task.DependencyMode, task.Predecessors.Count > 0),
                    null, PredecessorValue(task),
                    task.Tags.Count == 0 ? task.Name : task.Tags[0] + " | " + task.Name,
                    history ? plan.Journal?.RecentDates(task.PersistentId) ?? "" : "" };
                foreach (var column in mapping.Columns)
                {
                    var cell = SetCell(row, column.Column, values[(int)column.Field]);
                    if (column.Field == TaskField.Start || column.Field == TaskField.Finish)
                        (dates ?? (dates = new ExportStyles(workbook))).SetDate(cell);
                    else if (column.Field == TaskField.RecentDateChanges)
                        (dates ?? (dates = new ExportStyles(workbook))).SetHistory(cell, row, (string)values[(int)column.Field], historyWidths[column.Column]);
                }
            }
            dates?.Save();
            sheet.Worksheet.GetFirstChild<SheetDimension>()?.Remove();
            sheet.Worksheet.Save();
        }

        /// <summary>Один номер остаётся числом для совместимости с прежними книгами; несколько записываются через точку с запятой.</summary>
        private static object PredecessorValue(Task task) => task.Predecessors.Count <= 1
            ? (object)task.TaskNumberAfter : TaskMetadata.PredecessorText(task.Predecessors);

        /// <summary>Создаёт минимальную книгу XLSM, когда пользовательский шаблон отсутствует.</summary>
        /// <param name="path">Путь новой временной книги.</param>
        /// <param name="name">Имя первого листа новой книги.</param>
        private static void CreateWorkbook(string path, string name)
        {
            using (var book = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.MacroEnabledWorkbook))
            {
                var workbook = book.AddWorkbookPart();
                workbook.Workbook = new Workbook();
                var sheet = workbook.AddNewPart<WorksheetPart>();
                sheet.Worksheet = new Worksheet(new SheetData());
                workbook.Workbook.Append(new Sheets(new Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = name }));
                sheet.Worksheet.Save(); workbook.Workbook.Save();
            }
        }

        /// <summary>Меняет только назначенные столбцы стандартного экспорта, сохраняя служебные столбцы и части шаблона.</summary>
        /// <param name="workbook">Часть книги со стилями и настройками дат.</param>
        /// <param name="sheet">Целевой лист.</param>
        /// <param name="tasks">Снимок выгружаемых задач.</param>
        /// <param name="journal">История согласованного снимка задач.</param>
        private static void FillSheet(WorkbookPart workbook, WorksheetPart sheet, ListTasks tasks, DateJournalIndex journal)
        {
            var data = sheet.Worksheet.GetFirstChild<SheetData>();
            if (data == null) throw new InvalidDataException("В шаблоне отсутствуют данные листа.");
            var mapping = ExcelMapping.Standard(true);
            ResolveStandardMetadata(workbook, sheet, mapping, tasks.Tasks.Count);
            var rows = data.Elements<Row>().Where(r => r.RowIndex != null).ToDictionary(r => r.RowIndex.Value);
            var header = GetRow(data, rows, 1);
            if (!HasStandardHeaders(header))
            {
                string[] labels = { "Номер", "Наименование", "Начало", "Окончание", "Рабочие дни", "Исполнитель", ExcelMapping.PreviousHeader };
                for (int i = 0; i < labels.Length; i++) SetCell(header, i, labels[i]);
            }
            foreach (var column in mapping.Columns.Where(c => c.Column >= 7))
                SetCell(header, column.Column, column.Header);
            var exportColumns = new HashSet<int>(mapping.Columns.Select(c => c.Column));
            foreach (var row in rows.Values.Where(r => r.RowIndex.Value >= 2))
                foreach (var cell in row.Elements<Cell>().Where(c => exportColumns.Contains(Index(c))))
                    ClearCell(cell);
            bool date1904 = workbook.Workbook.WorkbookProperties?.Date1904?.Value == true;
            var dates = new ExportStyles(workbook);
            int historyColumn = mapping.Columns.Single(c => c.Field == TaskField.RecentDateChanges).Column;
            int historyWidth = EnsureHistoryWidth(sheet, historyColumn);
            for (int i = 0; i < tasks.Tasks.Count; i++)
            {
                Task task = tasks.Tasks[i];
                var row = GetRow(data, rows, (uint)i + 2);
                SetCell(row, 0, task.Number); SetCell(row, 1, task.Name);
                dates.SetDate(SetCell(row, 2, ExportDate(task.DateStart, date1904)));
                dates.SetDate(SetCell(row, 3, ExportDate(task.DateFinish, date1904)));
                SetCell(row, 4, task.CountWorkingDays); SetCell(row, 5, task.PersonFamaly);
                SetCell(row, 6, PredecessorValue(task)); SetCell(row, 7, TaskProjectPaths.Format(task.GetTreeProjects()));
                SetCell(row, mapping.Columns.Single(c => c.Field == TaskField.Tags).Column, TaskMetadata.ExcelTagText(task.Tags));
                SetCell(row, mapping.Columns.Single(c => c.Field == TaskField.Comment).Column, task.Comment ?? "");
                SetCell(row, mapping.Columns.Single(c => c.Field == TaskField.Dependency).Column,
                    TaskMetadata.DependencyLabel(task.DependencyMode, task.Predecessors.Count > 0));
                string history = journal?.RecentDates(task.PersistentId) ?? "";
                dates.SetHistory(SetCell(row, historyColumn, history), row, history, historyWidth);
            }
            dates.Save();
            var dimension = sheet.Worksheet.GetFirstChild<SheetDimension>();
            if (dimension != null) dimension.Remove();
            sheet.Worksheet.Save();
        }

        /// <summary>Заполняет дополнительный лист фактической историей только отобранных экземпляров задач.</summary>
        /// <param name="workbook">Временная книга экспорта.</param>
        /// <param name="tasks">Точно выбранные экземпляры задач.</param>
        /// <param name="plan">Согласованные имя листа и индекс истории.</param>
        private static void FillJournalSheet(WorkbookPart workbook, ListTasks tasks, ExcelExportPlan plan)
        {
            if (plan.Journal == null) throw new InvalidDataException("Не получен согласованный снимок журнала.");
            if (FindSheet(workbook, plan.JournalSheetName, true) != null)
                throw new InvalidDataException("Лист журнала уже существует. Повторите настройку экспорта.");
            var sheet = AddSheet(workbook, plan.JournalSheetName);
            var data = sheet.Worksheet.GetFirstChild<SheetData>();
            var header = new Row { RowIndex = 1U };
            data.Append(header);
            string[] labels = { "№ выбранной задачи", "Наименование выбранной задачи", "ID выбранной задачи",
                "№ задачи в записи", "Наименование в записи", "ID задачи в записи", "Предыстория", "Когда (местное)", "Учётная запись",
                "Изменено", "Начало до", "Начало после", "Окончание до", "Окончание после", "Раб. дни до", "Раб. дни после",
                "Предшественники до", "Предшественники после", "Режим связи до", "Режим связи после", "Причина", "Операция",
                "Задачи-триггеры", "ID операции", "Исходная задача №", "ID исходной задачи" };
            for (int i = 0; i < labels.Length; i++) SetCell(header, i, labels[i]);
            uint number = 1;
            foreach (Task task in tasks.Tasks)
                foreach (var entry in plan.Journal.ForTask(task.PersistentId))
                {
                    if (number >= ExcelMapping.MaxRow) throw new InvalidDataException("Журнал превышает число строк листа Excel.");
                    var row = new Row { RowIndex = ++number };
                    data.Append(row);
                    WriteJournalRow(row, task, entry);
                }
            sheet.Worksheet.Save();
        }

        /// <summary>Передаёт реквизиты подлинной записи, явно отделяя предысторию от текущей задачи.</summary>
        private static void WriteJournalRow(Row row, Task task, DateJournalEntry entry)
        {
            var change = entry.Change; var old = change.Before; var next = change.After; var batch = entry.Batch;
            object[] values = { task.Number, task.Name, task.PersistentId.ToString(), next.Number, next.Name, next.Id.ToString(),
                next.Id == task.PersistentId ? "" : "Да", entry.Time, batch.Account ?? "", change.Changes,
                DateJournalEntry.Date(old.Start), DateJournalEntry.Date(next.Start), DateJournalEntry.Date(old.Finish),
                DateJournalEntry.Date(next.Finish), old.Days, next.Days, DateJournalEntry.Links(old), DateJournalEntry.Links(next),
                DateJournalEntry.Mode(old), DateJournalEntry.Mode(next), batch.Reason ?? "",
                DateJournalIntent.Label(batch.Source) + (change.Cascade ? " (каскад)" : ""),
                string.Join("; ", batch.Roots ?? Array.Empty<long>()), batch.OperationId.ToString(),
                change.IsDuplication ? old.Number.ToString() : "", change.IsDuplication ? old.Id.ToString() : "" };
            for (int i = 0; i < values.Length; i++) SetCell(row, i, values[i]);
        }

        /// <summary>Назначает разумную начальную ширину только столбцу, для которого в шаблоне нет заданной ширины.</summary>
        /// <param name="sheet">Рабочий лист экспорта.</param>
        /// <param name="index">Физический столбец от нуля.</param>
        /// <returns>Приближённое количество знаков в строке с учётом ширины шаблона.</returns>
        private static int EnsureHistoryWidth(WorksheetPart sheet, int index)
        {
            uint number = (uint)index + 1;
            var columns = sheet.Worksheet.GetFirstChild<Columns>();
            if (columns == null)
            {
                columns = new Columns();
                sheet.Worksheet.InsertBefore(columns, sheet.Worksheet.GetFirstChild<SheetData>());
            }
            var existing = columns.Elements<Column>().FirstOrDefault(c => c.Min.Value <= number && c.Max.Value >= number);
            if (existing != null) return Math.Max(8, (int)((existing.Width?.Value ?? 85) * 0.9));
            var column = new Column { Min = number, Max = number, Width = 100, CustomWidth = true };
            var next = columns.Elements<Column>().FirstOrDefault(c => c.Min.Value > number);
            if (next == null) columns.Append(column); else columns.InsertBefore(column, next);
            return 90;
        }

        /// <summary>Размещает новые поля за занятыми столбцами старой книги, сохраняя служебные таблицы и формулы.</summary>
        /// <param name="workbook">Книга для чтения общих строк заголовков.</param>
        /// <param name="sheet">Рабочий лист исходного шаблона или его копии.</param>
        /// <param name="mapping">Стандартная раскладка; уточняются только адреса метаданных.</param>
        /// <param name="count">Количество экспортируемых задач.</param>
        private static void ResolveStandardMetadata(WorkbookPart workbook, WorksheetPart sheet, ExcelMapping mapping, int count)
        {
            var data = sheet.Worksheet.GetFirstChild<SheetData>();
            if (data == null) throw new InvalidDataException("На листе отсутствует область данных.");
            int last = Math.Max(1, (int)data.Elements<Row>().Select(r => r.RowIndex?.Value ?? 1U).DefaultIfEmpty(1U).Max());
            var strings = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
                .Select(ExcelTaskImport.RichText).ToArray() ?? Array.Empty<string>();
            var filled = data.Descendants<Cell>().Where(c => c.CellValue != null || c.InlineString != null || c.CellFormula != null).ToArray();
            int right = Math.Max(7, filled.Select(Index).DefaultIfEmpty(7).Max());
            var ranges = sheet.Worksheet.Descendants<MergeCell>().Select(c => c.Reference?.Value)
                .Concat(filled.Select(c => c.CellFormula?.Reference?.Value))
                .Concat(sheet.TableDefinitionParts.Select(p => p.Table?.Reference?.Value));
            foreach (string range in ranges.Where(r => !string.IsNullOrEmpty(r)))
                right = Math.Max(right, ExcelTaskImport.ColumnIndex(range.Replace("$", "").Split(':').Last()));
            var header = data.Elements<Row>().FirstOrDefault(r => r.RowIndex?.Value == 1);
            foreach (var column in mapping.Columns.Where(c => c.Field == TaskField.Tags || c.Field == TaskField.Comment || c.Field == TaskField.Dependency || c.Field == TaskField.RecentDateChanges))
            {
                var existing = (header?.Elements<Cell>() ?? Enumerable.Empty<Cell>()).Where(c => Index(c) >= 8 &&
                    ExcelMapping.MatchesHeader(column, ExcelTaskImport.Display(ExcelTaskImport.CellValue(c, strings)).Trim())).ToArray();
                if (existing.Length > 1) throw new InvalidDataException("Повторяющийся заголовок стандартного поля: " + column.Header);
                column.Column = existing.Length == 1 ? Index(existing[0]) : ++right;
                if (column.Column >= ExcelMapping.ColumnCount)
                    throw new InvalidDataException("Нет свободного столбца для поля " + column.Header + ". Настройте пользовательскую раскладку.");
            }
            var metadataOnly = mapping.Copy();
            metadataOnly.Columns.RemoveAll(c => c.Column < 8);
            CheckConflicts(sheet, new ExcelExportPlan { Mapping = metadataOnly, ClearThrough = last }, count);
        }

        /// <summary>Находит строку или вставляет в правильном порядке с сохранением других данных.</summary>
        /// <param name="data">Данные листа.</param>
        /// <param name="rows">Индекс существующих строк.</param>
        /// <param name="index">Номер строки Excel.</param>
        private static Row GetRow(SheetData data, Dictionary<uint, Row> rows, uint index)
        {
            Row row;
            if (rows.TryGetValue(index, out row)) return row;
            row = new Row { RowIndex = index };
            var last = data.LastChild as Row;
            if (last == null || last.RowIndex == null || last.RowIndex.Value < index) data.Append(row);
            else data.InsertBefore(row, data.Elements<Row>().First(r => r.RowIndex != null && r.RowIndex.Value > index));
            rows.Add(index, row); return row;
        }

        /// <summary>Логический индекс ячейки; без адреса ячейка не изменяется.</summary>
        /// <param name="cell">Ячейка листа.</param>
        private static int Index(Cell cell) => cell.CellReference == null ? -1 : ExcelTaskImport.ColumnIndex(cell.CellReference.Value);

        /// <summary>Удаляет содержимое и формулу, сохраняя адрес и форматирование шаблона.</summary>
        /// <param name="cell">Ячейка сохраняемого шаблона.</param>
        private static void ClearCell(Cell cell)
        {
            cell.CellFormula = null; cell.CellValue = null; cell.InlineString = null; cell.DataType = null;
        }

        /// <summary>Записывает типизированное значение, а текст никогда не интерпретирует как формулу.</summary>
        /// <param name="row">Целевая строка.</param>
        /// <param name="index">Номер столбца от нуля.</param>
        /// <param name="value">Текстовое или числовое значение.</param>
        private static Cell SetCell(Row row, int index, object value)
        {
            var cell = row.Elements<Cell>().FirstOrDefault(c => Index(c) == index);
            if (cell == null)
            {
                cell = new Cell { CellReference = ExcelMapping.Address(index, checked((int)row.RowIndex.Value)) };
                var next = row.Elements<Cell>().FirstOrDefault(c => Index(c) > index);
                if (next == null) row.Append(cell); else row.InsertBefore(cell, next);
            }
            ClearCell(cell);
            if (value is string text)
            {
                cell.DataType = CellValues.InlineString;
                cell.InlineString = new InlineString(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
            }
            else
            {
                cell.DataType = CellValues.Number;
                cell.CellValue = new CellValue(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            return cell;
        }

        /// <summary>Сохраняет прежнюю обработку серийных дат и текстовых ранних дат.</summary>
        /// <param name="date">Календарная дата задачи.</param>
        /// <param name="date1904">Система дат книги.</param>
        private static object ExportDate(DateTime date, bool date1904)
        {
            if (date < new DateTime(date1904 ? 1904 : 1900, 1, 1)) return TaskTableRow.DateText(date);
            double serial = date.ToOADate() - (date1904 ? 1462 : 0);
            return !date1904 && date < new DateTime(1900, 3, 1) ? serial - 1 : serial;
        }

        /// <summary>Добавляет форматы дат и переноса строк, не изменяя исходные шрифты, рамки и заливки.</summary>
        private sealed class ExportStyles
        {
            /// <summary>Часть стилей книги.</summary>
            private readonly WorkbookStylesPart part;
            /// <summary>Индекс формата dd.mm.yyyy.</summary>
            private readonly uint format;
            /// <summary>Сопоставление исходных и производных стилей.</summary>
            private readonly Dictionary<uint, uint> styles = new Dictionary<uint, uint>();
            /// <summary>Производные стили переноса строк, не изменяющие исходные стили.</summary>
            private readonly Dictionary<uint, uint> wrapStyles = new Dictionary<uint, uint>();
            /// <summary>Подготавливает существующую или минимальную таблицу стилей.</summary>
            /// <param name="workbook">Часть книги со стилями.</param>
            internal ExportStyles(WorkbookPart workbook)
            {
                part = workbook.WorkbookStylesPart ?? workbook.AddNewPart<WorkbookStylesPart>();
                if (part.Stylesheet == null)
                    part.Stylesheet = new Stylesheet(new Fonts(new Font()) { Count = 1 },
                        new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }),
                            new Fill(new PatternFill { PatternType = PatternValues.Gray125 })) { Count = 2 },
                        new Borders(new Border()) { Count = 1 },
                        new CellStyleFormats(new CellFormat()) { Count = 1 },
                        new CellFormats(new CellFormat()) { Count = 1 },
                        new CellStyles(new CellStyle { Name = "Normal", FormatId = 0, BuiltinId = 0 }) { Count = 1 });
                var sheet = part.Stylesheet;
                if (sheet.NumberingFormats == null) sheet.NumberingFormats = new NumberingFormats();
                var formats = sheet.NumberingFormats;
                var found = formats.Elements<NumberingFormat>().FirstOrDefault(n => n.FormatCode?.Value == "dd.mm.yyyy");
                if (found == null)
                {
                    format = Math.Max(163u, formats.Elements<NumberingFormat>().Select(n => n.NumberFormatId.Value).DefaultIfEmpty(163u).Max()) + 1;
                    formats.Append(new NumberingFormat { NumberFormatId = format, FormatCode = "dd.mm.yyyy" });
                    formats.Count = (uint)formats.ChildElements.Count;
                }
                else format = found.NumberFormatId.Value;
            }

            /// <summary>Назначает отдельный формат даты без модификации общего стиля других ячеек.</summary>
            /// <param name="cell">Записанная ячейка даты.</param>
            internal void SetDate(Cell cell)
            {
                if (cell.DataType.Value != CellValues.Number) return;
                uint old = cell.StyleIndex?.Value ?? 0, index;
                if (!styles.TryGetValue(old, out index))
                {
                    var formats = part.Stylesheet.CellFormats;
                    if (formats == null || old >= formats.ChildElements.Count)
                        throw new InvalidDataException("Некорректный стиль даты в шаблоне.");
                    var copy = (CellFormat)formats.ChildElements[(int)old].CloneNode(true);
                    copy.NumberFormatId = format; copy.ApplyNumberFormat = true;
                    index = (uint)formats.ChildElements.Count;
                    formats.Append(copy); formats.Count = (uint)formats.ChildElements.Count;
                    styles.Add(old, index);
                }
                cell.StyleIndex = index;
            }

            /// <summary>Включает перенос строк истории, не изменяя стиль соседних ячеек.</summary>
            /// <param name="cell">Записанная ячейка истории.</param>
            /// <param name="row">Строка, высота которой не должна скрывать записи.</param>
            /// <param name="history">Отдельные события, разделённые переводом строки.</param>
            /// <param name="width">Приближённая вместимость строки по ширине столбца.</param>
            internal void SetHistory(Cell cell, Row row, string history, int width)
            {
                uint old = cell.StyleIndex?.Value ?? 0;
                if (!wrapStyles.TryGetValue(old, out uint index))
                {
                    var formats = part.Stylesheet.CellFormats;
                    if (formats == null || old >= formats.ChildElements.Count)
                        throw new InvalidDataException("Некорректный стиль истории в шаблоне.");
                    var copy = (CellFormat)formats.ChildElements[(int)old].CloneNode(true);
                    if (copy.Alignment == null) copy.Alignment = new Alignment();
                    copy.Alignment.WrapText = true; copy.ApplyAlignment = true;
                    index = (uint)formats.ChildElements.Count;
                    formats.Append(copy); formats.Count = (uint)formats.ChildElements.Count;
                    wrapStyles.Add(old, index);
                }
                cell.StyleIndex = index;
                if (string.IsNullOrEmpty(history)) return;
                int lines = history.Split('\n').Sum(line => Math.Max(1, (line.Length + width - 1) / width));
                if (lines > 1)
                {
                    row.Height = Math.Max(row.Height?.Value ?? 15, Math.Min(409, lines * 15));
                    row.CustomHeight = true;
                }
            }

            /// <summary>Сохраняет обновлённую таблицу стилей.</summary>
            internal void Save() => part.Stylesheet.Save();
        }
    }
}
