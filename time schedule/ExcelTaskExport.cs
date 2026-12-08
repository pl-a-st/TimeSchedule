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
    /// <summary>Формирует книгу без автоматизации Excel, сохраняя шаблон и не публикуя частично записанный файл.</summary>
    internal static class ExcelTaskExport
    {
        /// <summary>Заполняет временную копию шаблона и публикует её только после успешного закрытия пакета.</summary>
        /// <param name="path">Целевой путь XLSM.</param>
        /// <param name="template">Шаблон XLSM, если он существует.</param>
        /// <param name="tasks">Снимок выбранных задач.</param>
        /// <param name="overwrite">Разрешение заменить существующий результат.</param>
        internal static void Write(string path, string template, ListTasks tasks, bool overwrite)
        {
            path = Path.GetFullPath(path); template = Path.GetFullPath(template);
            if (string.Equals(path, template, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Нельзя сохранять результат поверх шаблона.");
            if (tasks.Tasks.Count > 1048575) throw new InvalidDataException("Слишком много строк для листа Excel.");
            string temp = Path.Combine(Path.GetDirectoryName(path), ".TimeSchedule-" + Guid.NewGuid().ToString("N") + ".xlsm");
            var watch = Stopwatch.StartNew();
            try
            {
                if (File.Exists(template)) File.Copy(template, temp);
                else CreateWorkbook(temp);
                using (var book = SpreadsheetDocument.Open(temp, true))
                {
                    var workbook = book.WorkbookPart;
                    var first = workbook?.Workbook.Sheets?.Elements<Sheet>().FirstOrDefault();
                    if (first == null || !(workbook.GetPartById(first.Id.Value) is WorksheetPart sheet))
                        throw new InvalidDataException("Первый лист шаблона не является рабочим листом.");
                    FillSheet(workbook, sheet, tasks);
                    if (workbook.CalculationChainPart != null) workbook.DeletePart(workbook.CalculationChainPart);
                    if (workbook.Workbook.CalculationProperties == null)
                        workbook.Workbook.CalculationProperties = new CalculationProperties();
                    workbook.Workbook.CalculationProperties.FullCalculationOnLoad = true;
                    workbook.Workbook.Save();
                }
                if (overwrite && File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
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

        /// <summary>Создаёт минимальную книгу XLSM, когда пользовательский шаблон отсутствует.</summary>
        /// <param name="path">Путь новой временной книги.</param>
        private static void CreateWorkbook(string path)
        {
            using (var book = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.MacroEnabledWorkbook))
            {
                var workbook = book.AddWorkbookPart();
                workbook.Workbook = new Workbook();
                var sheet = workbook.AddNewPart<WorksheetPart>();
                sheet.Worksheet = new Worksheet(new SheetData());
                workbook.Workbook.Append(new Sheets(new Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = "Задачи" }));
                sheet.Worksheet.Save(); workbook.Workbook.Save();
            }
        }

        /// <summary>Меняет только A–H первого листа, не затрагивая прочие листы, стили и части шаблона.</summary>
        /// <param name="workbook">Часть книги со стилями и настройками дат.</param>
        /// <param name="sheet">Целевой лист.</param>
        /// <param name="tasks">Снимок выгружаемых задач.</param>
        private static void FillSheet(WorkbookPart workbook, WorksheetPart sheet, ListTasks tasks)
        {
            var data = sheet.Worksheet.GetFirstChild<SheetData>();
            if (data == null) throw new InvalidDataException("В шаблоне отсутствуют данные листа.");
            var rows = data.Elements<Row>().Where(r => r.RowIndex != null).ToDictionary(r => r.RowIndex.Value);
            var header = GetRow(data, rows, 1);
            if (!header.Elements<Cell>().Any(c => Index(c) >= 0 && Index(c) <= 6 &&
                (c.CellValue != null || c.InlineString != null || c.CellFormula != null)))
            {
                string[] labels = { "Номер", "Наименование", "Начало", "Окончание", "Рабочие дни", "Исполнитель", "Начать после №" };
                for (int i = 0; i < labels.Length; i++) SetCell(header, i, labels[i]);
            }
            SetCell(header, 7, "Проект");
            foreach (var row in rows.Values.Where(r => r.RowIndex.Value >= 2))
                foreach (var cell in row.Elements<Cell>().Where(c => Index(c) >= 0 && Index(c) < 8))
                    ClearCell(cell);
            bool date1904 = workbook.Workbook.WorkbookProperties?.Date1904?.Value == true;
            var dates = new DateStyles(workbook);
            for (int i = 0; i < tasks.Tasks.Count; i++)
            {
                Task task = tasks.Tasks[i];
                var row = GetRow(data, rows, (uint)i + 2);
                SetCell(row, 0, task.Number); SetCell(row, 1, task.Name);
                dates.SetDate(SetCell(row, 2, ExportDate(task.DateStart, date1904)));
                dates.SetDate(SetCell(row, 3, ExportDate(task.DateFinish, date1904)));
                SetCell(row, 4, task.CountWorkingDays); SetCell(row, 5, task.PersonFamaly);
                SetCell(row, 6, task.TaskNumberAfter); SetCell(row, 7, TaskProjectPaths.Format(task.GetTreeProjects()));
            }
            dates.Save();
            var dimension = sheet.Worksheet.GetFirstChild<SheetDimension>();
            if (dimension != null) dimension.Remove();
            sheet.Worksheet.Save();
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
                cell = new Cell { CellReference = ((char)('A' + index)).ToString() + row.RowIndex.Value.ToString(CultureInfo.InvariantCulture) };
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

        /// <summary>Добавляет только формат даты, сохраняя исходные шрифты, рамки, заливки и остальные стили.</summary>
        private sealed class DateStyles
        {
            /// <summary>Часть стилей книги.</summary>
            private readonly WorkbookStylesPart part;
            /// <summary>Индекс формата dd.mm.yyyy.</summary>
            private readonly uint format;
            /// <summary>Сопоставление исходных и производных стилей.</summary>
            private readonly Dictionary<uint, uint> styles = new Dictionary<uint, uint>();
            /// <summary>Подготавливает существующую или минимальную таблицу стилей.</summary>
            /// <param name="workbook">Часть книги со стилями.</param>
            internal DateStyles(WorkbookPart workbook)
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

            /// <summary>Сохраняет обновлённую таблицу стилей.</summary>
            internal void Save() => part.Stylesheet.Save();
        }
    }
}
