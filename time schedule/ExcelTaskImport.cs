using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using System.Diagnostics;

namespace time_schedule
{
    /// <summary>Строка Excel с исходным номером и накопленными ошибками преобразования.</summary>
    internal sealed class ExcelImportRow
    {
        /// <summary>Номер строки листа.</summary>
        internal int Row;
        /// <summary>Заголовок старой книги задаёт построчный формат тегов.</summary>
        internal bool LegacyTagLines;
        /// <summary>Преобразованное описание новой задачи.</summary>
        internal BatchTaskSpec Spec;
        /// <summary>Исходные значения для отображения даже при ошибке преобразования.</summary>
        internal string[] Values;
        /// <summary>Ошибки входного формата, отдельно от проверки модели.</summary>
        internal readonly List<string> Errors = new List<string>();
        /// <summary>Физические адреса по смысловым полям; null означает отсутствие назначения.</summary>
        internal string[] Addresses;
        /// <summary>Ошибки исходных ячеек по смысловому индексу.</summary>
        internal readonly Dictionary<int, string> FieldErrors = new Dictionary<int, string>();
    }

    /// <summary>Содержимое листа, не удерживающее открытого пакета.</summary>
    internal sealed class ExcelImportSheet
    {
        /// <summary>Имена рабочих листов в порядке книги.</summary>
        internal readonly List<string> SheetNames = new List<string>();
        /// <summary>Непустые строки выбранного листа.</summary>
        internal List<ExcelImportRow> Rows;
    }

    /// <summary>Читает A–H непосредственно из XLSX/XLSM без запуска Excel.</summary>
    internal static class ExcelTaskImport
    {
        /// <summary>Читает пакет в рабочем потоке с кооперативной отменой и освобождением файла.</summary>
        /// <param name="path">Путь книги только для чтения.</param>
        /// <param name="sheetIndex">Индекс рабочего листа, начиная с нуля.</param>
        /// <param name="token">Запрос отмены между строками.</param>
        /// <param name="mapping">Сопоставление или null для стандартного режима.</param>
        internal static System.Threading.Tasks.Task<ExcelImportSheet> ReadAsync(string path, int sheetIndex,
            CancellationToken token, ExcelMapping mapping = null) =>
            System.Threading.Tasks.Task.Run(() => Read(path, sheetIndex, token, mapping), token);

        /// <summary>Открывает пакет без выполнения макросов, обновления ссылок и пересчёта формул.</summary>
        /// <param name="path">Путь книги.</param>
        /// <param name="sheetIndex">Номер рабочего листа от нуля.</param>
        /// <param name="token">Запрос отмены.</param>
        /// <param name="mapping">Сопоставление или null для стандартного режима.</param>
        /// <param name="sampleCount">Ноль для полной загрузки, иначе ограничение выборки.</param>
        internal static ExcelImportSheet Read(string path, int sheetIndex, CancellationToken token,
            ExcelMapping mapping = null, int sampleCount = 0)
        {
            mapping = mapping ?? ExcelMapping.Standard(false);
            mapping.Validate();
            if (mapping.Export) throw new InvalidDataException("Выбран шаблон экспорта.");
            var watch = Stopwatch.StartNew();
            using (var source = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                CheckWorkbookPackage(path, source);
                source.Position = 0;
                token.ThrowIfCancellationRequested();
                using (var book = SpreadsheetDocument.Open(source, false))
                {
                    var workbook = book.WorkbookPart;
                    if (workbook?.Workbook?.Sheets == null) throw new InvalidDataException("В книге отсутствует описание листов.");
                    var sheets = workbook.Workbook.Sheets.Elements<Sheet>()
                        .Where(x => x.Id != null && workbook.GetPartById(x.Id.Value) is WorksheetPart).ToArray();
                    sheetIndex = mapping.ResolveSheetIndex(sheets.Select(x => x.Name.Value).ToArray(), sheetIndex);
                    if (sheetIndex < 0 || sheetIndex >= sheets.Length)
                        throw new InvalidDataException("В книге нет выбранного рабочего листа.");
                    var result = new ExcelImportSheet();
                    result.SheetNames.AddRange(sheets.Select(x => x.Name.Value));
                    var sheet = (WorksheetPart)workbook.GetPartById(sheets[sheetIndex].Id.Value);
                    var strings = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
                        .Select(RichText).ToArray() ?? Array.Empty<string>();
                    bool date1904 = workbook.Workbook.WorkbookProperties?.Date1904?.Value == true;
                    result.Rows = ReadRows(sheet, strings, date1904, token, mapping, sampleCount);
                    Trace.WriteLine("TimeSchedule OpenXml read: rows=" + result.Rows.Count + "; ms=" + watch.ElapsedMilliseconds);
                    return result;
                }
            }
        }

        /// <summary>Читает только имена рабочих листов, не загружая данные и не выполняя макросы.</summary>
        internal static string[] SheetNames(string path)
        {
            using (var source = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                CheckWorkbookPackage(path, source); source.Position = 0;
                using (var book = SpreadsheetDocument.Open(source, false))
                {
                    var workbook = book.WorkbookPart;
                    if (workbook?.Workbook?.Sheets == null) throw new InvalidDataException("В книге отсутствуют листы.");
                    return workbook.Workbook.Sheets.Elements<Sheet>()
                        .Where(x => x.Id != null && workbook.GetPartById(x.Id.Value) is WorksheetPart)
                        .Select(x => x.Name.Value).ToArray();
                }
            }
        }

        /// <summary>Потоково читает назначенные ячейки; выборка ограничивает число непустых строк.</summary>
        /// <param name="sheet">Рабочий лист.</param>
        /// <param name="strings">Общие строки книги.</param>
        /// <param name="date1904">Система дат.</param>
        /// <param name="token">Кооперативная отмена.</param>
        /// <param name="mapping">Смысловые назначения полей.</param>
        /// <param name="sampleCount">Ноль для полной загрузки, иначе предел выборки.</param>
        private static List<ExcelImportRow> ReadRows(WorksheetPart sheet, string[] strings, bool date1904,
            CancellationToken token, ExcelMapping mapping, int sampleCount)
        {
            var result = new List<ExcelImportRow>();
            var columns = mapping.Columns.ToDictionary(c => c.Column, c => (int)c.Field);
            if (mapping.IsStandard)
            {
                columns[6] = (int)TaskField.Previous; // Старые книги без нового заголовка.
                foreach (int i in new[] { 7, 8, 9, 10 }) columns.Remove(i);
            }
            int rowNumber = 0;
            bool legacyTagLines = false;
            using (var reader = OpenXmlReader.Create(sheet))
                while (reader.Read())
                {
                    token.ThrowIfCancellationRequested();
                    if (!reader.IsStartElement || reader.ElementType != typeof(Row)) continue;
                    var row = (Row)reader.LoadCurrentElement();
                    rowNumber = row.RowIndex == null ? rowNumber + 1 : checked((int)row.RowIndex.Value);
                    if (mapping.IsStandard && rowNumber == 1)
                    {
                        int headerColumn = -1;
                        foreach (var header in row.Elements<Cell>())
                        {
                            headerColumn = header.CellReference == null ? headerColumn + 1 : ColumnIndex(header.CellReference.Value);
                            string label = Display(CellValue(header, strings)).Trim();
                            var configured = mapping.Columns.FirstOrDefault(c => c.Column >= 6 &&
                                (headerColumn < 8 ? c.Column == headerColumn : c.Column >= 8) &&
                                ExcelMapping.MatchesHeader(c, label));
                            if (configured != null)
                            {
                                int field = (int)configured.Field;
                                if (configured.Field == TaskField.Tags)
                                    legacyTagLines = string.Equals(label, ExcelMapping.LegacyTagHeader, StringComparison.OrdinalIgnoreCase);
                                if (columns.ContainsValue(field) && !columns.ContainsKey(headerColumn))
                                    throw new InvalidDataException("Повторяющийся заголовок стандартного поля: " + label);
                                columns[headerColumn] = field;
                            }
                        }
                        // Заголовки метаданных отличают новую книгу, даже если исходный XLSM сохранил старый заголовок G.
                        if (columns.Values.Any(f => f == (int)TaskField.Tags || f == (int)TaskField.Comment || f == (int)TaskField.Dependency))
                            columns[6] = (int)TaskField.PreviousList;
                        continue;
                    }
                    if (!mapping.IsStandard && rowNumber < mapping.FirstRow && rowNumber == mapping.HeaderRow)
                    {
                        var tag = mapping.Columns.FirstOrDefault(c => c.Field == TaskField.Tags);
                        int physical = -1;
                        foreach (var header in row.Elements<Cell>())
                        {
                            physical = header.CellReference == null ? physical + 1 : ColumnIndex(header.CellReference.Value);
                            if (tag != null && physical == tag.Column)
                                legacyTagLines = string.Equals(Display(CellValue(header, strings)).Trim(), ExcelMapping.LegacyTagHeader,
                                    StringComparison.OrdinalIgnoreCase);
                        }
                    }
                    if (rowNumber < mapping.FirstRow) continue;
                    var values = new object[ExcelMapping.Labels.Length]; var addresses = new string[ExcelMapping.Labels.Length];
                    foreach (var pair in columns) addresses[pair.Value] = ExcelMapping.Address(pair.Key, rowNumber);
                    int column = -1;
                    foreach (var cell in row.Elements<Cell>())
                    {
                        column = cell.CellReference == null ? column + 1 : ColumnIndex(cell.CellReference.Value);
                        if (columns.TryGetValue(column, out int field)) values[field] = CellValue(cell, strings);
                    }
                    if (values.All(IsBlank)) continue;
                    if (rowNumber > ExcelMapping.MaxRow || (mapping.IsStandard && rowNumber > 100001) ||
                        result.Count >= 100000)
                        throw new InvalidDataException("Лист содержит слишком много данных. Разделите книгу на меньшие пакеты.");
                    var parsed = ParseCells(values, rowNumber, date1904, addresses);
                    parsed.LegacyTagLines = legacyTagLines; result.Add(parsed);
                    if (sampleCount > 0 && result.Count >= sampleCount) break;
                }
            return result;
        }

        /// <summary>Преобразует ссылку Excel в нулевой индекс столбца.</summary>
        /// <param name="reference">Адрес ячейки.</param>
        internal static int ColumnIndex(string reference)
        {
            int index = 0;
            foreach (char ch in reference)
            {
                if (ch < 'A' || ch > 'Z') break;
                index = checked(index * 26 + ch - 'A' + 1);
            }
            return index - 1;
        }

        /// <summary>Извлекает обычный и форматированный текст, без фонетических аннотаций.</summary>
        /// <param name="element">Общая или встроенная строка.</param>
        internal static string RichText(OpenXmlCompositeElement element) =>
            string.Concat(element.ChildElements.Select(c => c is Text t ? t.Text : c is Run r ? r.Text?.Text : ""));

        /// <summary>Сохраняет тип ячейки, различая ошибку, строку, число, логическое значение и кэш формулы.</summary>
        /// <param name="cell">Ячейка из строки листа.</param>
        /// <param name="strings">Таблица общих строк.</param>
        internal static object CellValue(Cell cell, string[] strings)
        {
            if (cell.DataType != null && cell.DataType.Value == CellValues.InlineString)
                return cell.InlineString == null ? "" : RichText(cell.InlineString);
            string text = cell.CellValue?.Text;
            if (text == null) return cell.CellFormula == null ? null : new ErrorWrapper(0);
            if (cell.DataType != null)
            {
                var type = cell.DataType.Value;
                if (type == CellValues.SharedString)
                {
                    int index;
                    return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out index) &&
                        index >= 0 && index < strings.Length ? (object)strings[index] : new ErrorWrapper(0);
                }
                if (type == CellValues.Error) return new ErrorWrapper(0);
                if (type == CellValues.Boolean) return text == "1";
                if (type == CellValues.String || type == CellValues.Date) return text;
            }
            double number;
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                ? (object)number : new ErrorWrapper(0);
        }

        /// <summary>Проверяет допустимый тип пакета и сохраняет прежний отказ для книг с листами XLM.</summary>
        /// <param name="path">Исходное имя для проверки формата.</param>
        /// <param name="stream">Открытая для чтения книга, остаётся во владении вызывающего кода.</param>
        private static void CheckWorkbookPackage(string path, Stream stream)
        {
            string extension = Path.GetExtension(path);
            if (!string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".xlsm", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Поддерживаются книги XLSX и XLSM.");
            using (var package = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, true))
            {
                if (package.Entries.Any(entry => entry.FullName.StartsWith("xl/macrosheets/",
                    StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Книги с листами макросов Excel 4.0 не поддерживаются.");
                var contentTypes = package.GetEntry("[Content_Types].xml");
                if (contentTypes == null) throw new InvalidDataException("Файл не является книгой Excel.");
                using (var reader = new StreamReader(contentTypes.Open()))
                    if (reader.ReadToEnd().IndexOf("macrosheet", StringComparison.OrdinalIgnoreCase) >= 0)
                        throw new InvalidDataException("Книги с листами макросов Excel 4.0 не поддерживаются.");
            }
        }

        /// <summary>Преобразует прямоугольный тестовый массив, используя общий разбор строки.</summary>
        /// <param name="values">Массив A–G или A–H, включая пустые ячейки.</param>
        /// <param name="date1904">Система отсчёта дат книги.</param>
        /// <param name="token">Кооперативная отмена обработки строк.</param>
        internal static List<ExcelImportRow> Parse(object[,] values, bool date1904, CancellationToken token)
        {
            var rows = new List<ExcelImportRow>();
            int firstRow = values.GetLowerBound(0), firstCol = values.GetLowerBound(1);
            for (int i = firstRow; i <= values.GetUpperBound(0); i++)
            {
                token.ThrowIfCancellationRequested();
                var cells = Enumerable.Range(firstCol, Math.Min(8, values.GetLength(1))).Select(c => values[i, c]).ToArray();
                if (cells.All(IsBlank)) continue;
                int number = i - firstRow + 2;
                rows.Add(ParseCells(cells, number, date1904));
            }
            return rows;
        }

        /// <summary>Преобразует одну непустую строку с точным номером листа.</summary>
        /// <param name="cells">Значения A–G или A–H.</param>
        /// <param name="number">Номер строки книги.</param>
        /// <param name="date1904">Система серийных дат.</param>
        /// <param name="addresses">Физические адреса; отсутствующее поле имеет null.</param>
        private static ExcelImportRow ParseCells(object[] cells, int number, bool date1904, string[] addresses = null)
        {
            var row = new ExcelImportRow { Row = number, Values = cells.Select(Display).ToArray(),
                Spec = new BatchTaskSpec { Id = -number, Source = "Строка " + number } };
            row.Addresses = addresses ?? Enumerable.Range(0, 8)
                .Select(i => i < cells.Length ? ExcelMapping.Address(i, number) : null).ToArray();
            ParseRow(row, cells, date1904);
            for (int i = 0; i < row.Values.Length; i++)
                if (row.Addresses[i] == null) row.Values[i] = null;
            if (cells.Length > 7 && IsError(cells[7])) row.Errors.Add("H: ошибка значения проекта.");
            foreach (TaskField field in new[] { TaskField.Tags, TaskField.Comment, TaskField.Dependency, TaskField.PreviousList })
                if ((int)field < cells.Length && IsError(cells[(int)field]))
                    row.Errors.Add((char)('A' + (int)field) + ": ошибка Excel.");
            for (int i = 0; i < row.Errors.Count; i++)
            {
                string error = row.Errors[i];
                int field = error[0] - 'A';
                string address = row.Addresses[field];
                if (address == null) continue;
                row.Errors[i] = address + error.Substring(1);
                row.FieldErrors[field] = error.Substring(2).Trim();
            }
            return row;
        }

        /// <summary>Разбирает поля независимо, чтобы не терять частично заполненные строки.</summary>
        /// <param name="row">Описание и диагностика исходной строки.</param>
        /// <param name="c">Значения A–G; необязательный H читается в табличный черновик.</param>
        /// <param name="date1904">Система серийных дат книги.</param>
        private static void ParseRow(ExcelImportRow row, object[] c, bool date1904)
        {
            BatchTaskSpec s = row.Spec;
            long n;
            if (!IsBlank(c[0]))
            {
                if (TryNumber(c[0], true, out n)) { if (n > 0) s.Id = n; }
                else row.Errors.Add("A: нужен целый номер ≥ 0.");
            }
            s.Name = TextCell(c[1], "B", row);
            if (!IsBlank(c[2]) && !TryDate(c[2], date1904, out s.Start)) row.Errors.Add("C: неверная дата.");
            if (!IsBlank(c[3]) && !TryDate(c[3], date1904, out s.Finish)) row.Errors.Add("D: неверная дата.");
            if (!IsBlank(c[4]))
            {
                if (TryNumber(c[4], false, out n)) s.WorkingDays = n;
                else row.Errors.Add("E: нужно целое число > 0.");
            }
            s.Person = TextCell(c[5], "F", row);
            if (!IsBlank(c[6]))
            {
                if (TryNumber(c[6], true, out n)) s.PredecessorId = n;
                else row.Errors.Add("G: нужен целый номер ≥ 0.");
            }
        }

        /// <summary>Пустая Excel-ячейка или строка из пробелов.</summary>
        private static bool IsBlank(object value) => value == null || value is DBNull ||
            (value is string && string.IsNullOrWhiteSpace((string)value));

        /// <summary>Excel Value2 передаёт ошибки как ErrorWrapper или отрицательный HRESULT Int32.</summary>
        private static bool IsError(object value) => value is ErrorWrapper || (value is int && (int)value < 0);

        /// <summary>Представляет исходное значение, включая ошибку ячейки.</summary>
        internal static string Display(object value) => IsBlank(value) ? "" :
            IsError(value) ? "#ОШИБКА Excel" : Convert.ToString(value, CultureInfo.CurrentCulture);

        /// <summary>Читает текст без принятия ошибки Excel в качестве имени.</summary>
        private static string TextCell(object value, string field, ExcelImportRow row)
        {
            if (IsBlank(value)) return "";
            if (IsError(value) || !(value is string))
            {
                row.Errors.Add(field + ": требуется текст.");
                return "";
            }
            return ((string)value).Trim();
        }

        /// <summary>Принимает целые номера и длительности, без округления и переполнения.</summary>
        /// <param name="value">Исходное значение Value2.</param>
        /// <param name="zeroAllowed">Разрешить ноль для отсутствующего предшественника.</param>
        /// <param name="number">Проверенный целый номер.</param>
        private static bool TryNumber(object value, bool zeroAllowed, out long number)
        {
            number = 0;
            if (IsBlank(value) || IsError(value) || value is bool) return false;
            if (value is double)
            {
                double d = (double)value;
                if (double.IsNaN(d) || double.IsInfinity(d) || d != Math.Truncate(d) ||
                    d < 0 || d > 9007199254740991d) return false;
                number = (long)d;
            }
            else if (!long.TryParse(Display(value).Trim(), NumberStyles.Integer,
                CultureInfo.CurrentCulture, out number)) return false;
            return number >= (zeroAllowed ? 0 : 1);
        }

        /// <summary>Разбирает серийную дату Excel 1900/1904 или текстовую дату локали, без скрытого времени.</summary>
        /// <param name="value">Серийное либо текстовое значение Excel.</param>
        /// <param name="date1904">Использовать систему отсчёта 1904.</param>
        /// <param name="date">Полученная календарная дата.</param>
        private static bool TryDate(object value, bool date1904, out DateTime date)
        {
            date = default(DateTime);
            if (IsBlank(value) || IsError(value) || value is bool) return false;
            if (value is DateTime) date = (DateTime)value;
            else if (value is double)
            {
                double serial = (double)value;
                if (double.IsNaN(serial) || double.IsInfinity(serial) || serial != Math.Truncate(serial) ||
                    serial < (date1904 ? 0 : 1) || (!date1904 && serial == 60)) return false;
                try
                {
                    date = date1904 ? new DateTime(1904, 1, 1).AddDays(serial) :
                        new DateTime(1899, 12, 31).AddDays(serial >= 61 ? serial - 1 : serial);
                }
                catch (ArgumentOutOfRangeException) { return false; }
            }
            else if (!DateTime.TryParseExact(Display(value).Trim(), new[] { "d.M.yyyy", "yyyy-MM-dd" },
                CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date) &&
                !DateTime.TryParse(Display(value).Trim(), CultureInfo.CurrentCulture,
                DateTimeStyles.AllowWhiteSpaces, out date) &&
                !DateTime.TryParse(Display(value).Trim(), CultureInfo.GetCultureInfo("ru-RU"),
                DateTimeStyles.AllowWhiteSpaces, out date)) return false;
            return date.TimeOfDay == TimeSpan.Zero;
        }
    }
}
