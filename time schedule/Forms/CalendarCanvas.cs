using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общий жест календарной полосы, не зависящий от источника задач.</summary>
    internal enum CalendarGrabMode { Move, ResizeStart, ResizeFinish }

    /// <summary>Геометрия, ввод и отрисовка штатного календаря; не читает и не изменяет Program или хранилище.</summary>
    internal static class CalendarCanvas
    {
        /// <summary>Находит визуально верхнюю полосу в координатах модели.</summary>
        internal static TaskButton Hit(IEnumerable<TaskButton> bands, Point location)
        {
            var list = bands as IList<TaskButton> ?? bands.ToList();
            for (int i = list.Count - 1; i >= 0; i--)
                foreach (var planned in list[i].CanvasPilotSegments)
                {
                    var area = new Rectangle(planned.X + 1, planned.Y + 1, planned.Width - 2, planned.Height - 1);
                    if (area.Width > 0 && area.Height > 0 && area.Contains(location)) return list[i];
                }
            return null;
        }

        /// <summary>Различает перенос и край всей задачи, исключая внутренние недельные стыки.</summary>
        internal static CalendarGrabMode Grab(TaskButton band, Point location)
        {
            if (band == null) return CalendarGrabMode.Move;
            int left = int.MaxValue, right = int.MinValue;
            foreach (var segment in band.CanvasPilotSegments)
            {
                left = Math.Min(left, segment.Left + 1);
                right = Math.Max(right, segment.Right - 2);
            }
            if (left > right) return CalendarGrabMode.Move;
            int startDistance = Math.Abs(location.X - left), finishDistance = Math.Abs(location.X - right);
            if (startDistance <= 8 && startDistance <= finishDistance) return CalendarGrabMode.ResizeStart;
            return finishDistance <= 8 ? CalendarGrabMode.ResizeFinish : CalendarGrabMode.Move;
        }

        /// <summary>Отличает щелчок от начала перетаскивания по системному порогу.</summary>
        internal static bool DragStarted(Point start, Point current) =>
            Math.Abs(current.X - start.X) > SystemInformation.DragSize.Width / 2 ||
            Math.Abs(current.Y - start.Y) > SystemInformation.DragSize.Height / 2;

        /// <summary>Рабочий столбец начала при перемещении с сохранением точки захвата.</summary>
        internal static int DragOffset(TaskButton band, Point start) =>
            (start.X - band.CanvasPilotSegments.First().X) / Constants.COLUMN_WITH;

        /// <summary>Рабочий столбец при изменении границы, включая ограничение краями видимого календаря.</summary>
        internal static int EdgeColumn(int x, int count) => Math.Max(0, Math.Min(count - 1, x / Constants.COLUMN_WITH));

        /// <summary>Преобразует точное колесо в шаги, сохраняя неполные дельты отдельно для каждой оси.</summary>
        internal static int WheelSteps(int delta, ref int remainder)
        {
            int accumulated = remainder + delta;
            remainder = accumulated % 120;
            return accumulated / 120 * 3;
        }

        /// <summary>Штатная прокрутка к дате с пятью рабочими столбцами контекста.</summary>
        internal static int DateOffset(IEnumerable<DateTime> dates, DateTime target)
        {
            int offset = dates.TakeWhile(date => date.Date < target.Date).Count() * Constants.COLUMN_WITH;
            return offset > 5 * Constants.COLUMN_WITH ? offset - 5 * Constants.COLUMN_WITH : offset;
        }

        /// <summary>Изменяет яркость полосы при наведении без изменения исходного цвета задачи.</summary>
        private static Color HoverColor(Color color)
        {
            const int maxChannel = 255, hoverStrength = 24;
            int luminance = (299 * color.R + 587 * color.G + 114 * color.B) / 1000;
            Color tint = luminance < 100 ? Color.White : Color.Black;
            return Color.FromArgb(color.A,
                (color.R * (maxChannel - hoverStrength) + tint.R * hoverStrength) / maxChannel,
                (color.G * (maxChannel - hoverStrength) + tint.G * hoverStrength) / maxChannel,
                (color.B * (maxChannel - hoverStrength) + tint.B * hoverStrength) / maxChannel);
        }

        /// <summary>Рисует штатные сегменты, включая временную полосу переноса и смещение приоритетных соседей.</summary>
        /// <param name="graphics">Текущий холст.</param>
        /// <param name="clip">Видимая область.</param>
        /// <param name="band">Спланированные сегменты задачи.</param>
        /// <param name="x">Смещение горизонтального viewport.</param>
        /// <param name="y">Смещение вертикального viewport.</param>
        /// <param name="brush">Кеш кистей владельца.</param>
        /// <param name="font">Кеш шрифтов статусов владельца.</param>
        /// <param name="hovered">Подсветка наведения.</param>
        /// <param name="temporary">Временная раскладка жеста.</param>
        /// <param name="projected">Задача перемещается, а не только уступает полосу соседу.</param>
        /// <param name="selected">Выбранная задача, если календарь поддерживает выбор.</param>
        /// <param name="palette">Палитра владельца.</param>
        /// <param name="segments">Счётчик действительно нарисованных сегментов.</param>
        internal static void DrawBand(Graphics graphics, Rectangle clip, TaskButton band, int x, int y,
            Func<Color, Brush> brush, Func<Task, Font> font, bool hovered, bool temporary, bool projected,
            bool selected, ThemePalette palette, ref int segments)
        {
            Task task = band.Task;
            var planned = band.CanvasPilotSegments.ToList();
            Color color = ThemeVisuals.TaskDisplayColor(task.Color);
            if (hovered) color = HoverColor(color);
            if (temporary && projected) color = Color.FromArgb(195, color);
            using (var outline = temporary ? new Pen(Color.FromArgb(230, 55, 55, 65), 1) { DashStyle = DashStyle.Dash } :
                selected ? new Pen(palette.Focus, 2) : null)
                for (int i = 0; i < planned.Count; i++)
                {
                    Rectangle rect = ThemeVisuals.TaskBandBounds(planned[i], x, y,
                        task.PlaceInSynchTask == 0 && planned[i].Y > 0, band.IsRightWeekSeparator(i),
                        band.IsWeekSplit(i - 1), band.IsWeekSplit(i));
                    if (rect.Width <= 0 || rect.Height <= 0 || !clip.IntersectsWith(rect)) continue;
                    ThemeVisuals.FillTask(graphics, rect, brush(color), outline, i == 0, i == planned.Count - 1);
                    ThemeVisuals.DrawCalendarTaskLabel(graphics, task, rect, font(task),
                        i == 0 || band.IsWeekSplit(i - 1), i == planned.Count - 1);
                    segments++;
                }
        }

        /// <summary>Рисует видимую сетку по координатам строк и дат текущего представления.</summary>
        /// <param name="graphics">Поверхность календаря.</param>
        /// <param name="clip">Видимые границы.</param>
        /// <param name="rows">Начало, высота и признак последней строки исполнителя.</param>
        /// <param name="dates">Координаты столбцов рабочих дат.</param>
        /// <param name="palette">Палитра владельца.</param>
        internal static void DrawGrid(Graphics graphics, Rectangle clip,
            IEnumerable<(int Y, int Height, bool Last)> rows, IEnumerable<(int X, DateTime Date)> dates, ThemePalette palette)
        {
            using (var rowPen = new Pen(ThemeVisuals.CalendarGridFor(palette), 1))
            using (var separator = new Pen(ThemeVisuals.CalendarPersonSeparatorFor(palette), 1))
            using (var monday = new Pen(ThemeVisuals.CalendarWeekSeparatorFor(palette), 2))
            {
                foreach (var row in rows)
                {
                    int bottom = row.Y + row.Height;
                    for (int y = row.Y + Constants.ROW_HIGHT; y < bottom; y += Constants.ROW_HIGHT)
                        if (y >= clip.Top && y <= clip.Bottom) graphics.DrawLine(rowPen, clip.Left, y, clip.Right, y);
                    int top = row.Last ? bottom - 1 : bottom;
                    int height = row.Last ? 1 : Constants.MIN_ROW_HIGHT;
                    if (top < clip.Bottom && top + height > clip.Top)
                        ThemeVisuals.DrawCalendarPersonSeparator(graphics, separator, rowPen, clip.Left, clip.Right, bottom, row.Last);
                }
                foreach (var date in dates)
                {
                    if (date.X < clip.Left) continue;
                    if (date.X > clip.Right) break;
                    graphics.DrawLine(date.Date.DayOfWeek == DayOfWeek.Monday ? monday : rowPen,
                        date.X, clip.Top, date.X, clip.Bottom);
                }
            }
        }

        /// <summary>Общая подсказка полосы календаря; черновые и реальные номера различаются.</summary>
        /// <param name="task">Задача полосы календаря.</param>
        /// <param name="draft">Указывает на временный номер шаблона.</param>
        /// <param name="predecessorNames">Наименования предшественников из полного снимка проекта.</param>
        internal static string TaskHint(Task task, bool draft = false, IReadOnlyDictionary<long, string> predecessorNames = null)
        {
            string number = (draft ? "Черновик №" : "№") + Math.Abs(task.Number);
            string previous = task.Predecessors.Count == 0 ? "" : "\nПредшественники (" +
                TaskMetadata.DependencyLabel(task.DependencyMode) + "):\n" +
                string.Join("\n", task.Predecessors.Select(n => "№" + Math.Abs(n) +
                    (predecessorNames != null && predecessorNames.TryGetValue(n, out string name) ? " — " + name : "")));
            string tags = task.Tags.Count == 0 ? "" : "\nТеги: " + string.Join("; ", task.Tags);
            string comment = string.IsNullOrEmpty(task.Comment) ? "" : "\nКомментарий:\n" + task.Comment;
            return number + "\n" + task.Name + "\nдо " + task.DateFinish.ToShortDateString() + "\nСтатус: " +
                ((TaskStatusRus)(int)task.Status).ToString().Replace("_", " ") + previous + tags + comment;
        }

        /// <summary>Формирует подпись по текущей личной настройке без изменения наименования задачи.</summary>
        internal static string TaskCaption(Task task) => TaskCaption(task, CalendarDisplayPreferences.ShowMainTag);

        /// <summary>Сохраняет признак комментария и добавляет только первый (основной) тег при включённом режиме.</summary>
        /// <param name="task">Отображаемая задача.</param>
        /// <param name="showMainTag">Включение префикса только в представлении.</param>
        internal static string TaskCaption(Task task, bool showMainTag) =>
            (string.IsNullOrEmpty(task.Comment) ? "" : "✎ ") +
            (showMainTag ? TaskMetadata.NameWithMainTag(task.Name, task.Tags) : task.Name ?? string.Empty);

        /// <summary>Оформляет штатную ячейку шкалы дат без изменения её размеров.</summary>
        internal static void ApplyDateTheme(DateTextBox date, Font font, ThemePalette palette)
        {
            TextBox box = date.TextBox;
            box.BackColor = date.Date == DateTime.Today ? palette.Accent : palette.Surface;
            box.ForeColor = palette.Text;
            box.BorderStyle = BorderStyle.None;
            box.Font = font;
            box.Text = ThemeVisuals.CalendarDate(date.Date);
        }

        /// <summary>Оформляет настоящую кнопку исполнителя, как в главном календаре.</summary>
        internal static void ApplyPersonTheme(Button button, Font font, ThemePalette palette)
        {
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            ApplyPersonColors(button, palette);
            button.Font = font;
            button.Paint -= PaintPersonCell;
            button.Paint += PaintPersonCell;
            button.Invalidate();
        }

        /// <summary>Обновляет цвета при смене темы или активности окна.</summary>
        internal static void ApplyPersonColors(Button button, ThemePalette palette)
        {
            button.BackColor = palette.Button;
            button.ForeColor = palette.Text;
            button.FlatAppearance.MouseOverBackColor = palette.ButtonHover;
            button.FlatAppearance.MouseDownBackColor = palette.ButtonPressed;
        }

        /// <summary>Единичная вертикальная граница рядом с календарной сеткой.</summary>
        private static void PaintPersonCell(object sender, PaintEventArgs e)
        {
            if (!(sender is Button button) || button.Width < 2 || button.Height < 2) return;
            using (var pen = new Pen(ThemeVisuals.CalendarHeaderLineFor(ThemeManager.PaletteFor(button))))
                e.Graphics.DrawLine(pen, button.Width - 1, 0, button.Width - 1, button.Height - 1);
        }
    }

    /// <summary>Штатная кнопка ячейки исполнителя; календарь оформляет её самостоятельно.</summary>
    internal sealed class CalendarPersonButton : Button { }

    /// <summary>Маршрутизирует колесо над шкалой, сеткой и кнопками исполнителей независимо от фокуса дочернего элемента.</summary>
    internal sealed class CalendarWheelFilter : IMessageFilter
    {
        /// <summary>Владелец и календарные поверхности.</summary>
        private readonly Form owner;
        private readonly Control[] surfaces;
        /// <summary>Обработчик дельты и блокировка при недоступном календаре.</summary>
        private readonly Action<int, bool> scroll;
        private readonly Func<bool> enabled;

        /// <summary>Привязывает фильтр к конкретному экземпляру календаря; подпиской управляет его владелец.</summary>
        internal CalendarWheelFilter(Form owner, Action<int, bool> scroll, Func<bool> enabled, params Control[] surfaces)
        { this.owner = owner; this.scroll = scroll; this.enabled = enabled; this.surfaces = surfaces; }

        /// <summary>Перехватывает только колесо над видимым календарём активной формы.</summary>
        public bool PreFilterMessage(ref Message message)
        {
            if (message.Msg != 0x020A || owner.IsDisposed || !owner.Visible || Form.ActiveForm != owner || !enabled()) return false;
            Point position = Control.MousePosition;
            if (!surfaces.Any(s => s.Visible && s.RectangleToScreen(s.ClientRectangle).Contains(position))) return false;
            int delta = unchecked((short)((message.WParam.ToInt64() >> 16) & 0xFFFF));
            scroll(delta, (Control.ModifierKeys & Keys.Shift) == Keys.Shift);
            return true;
        }
    }
}
