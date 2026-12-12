using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общий выбор отображаемых зависимостей календаря.</summary>
    internal enum CalendarLinkMode { All, Selected, None }

    /// <summary>Связь, независимая от геометрии и хранилища календаря.</summary>
    internal sealed class CalendarLink
    {
        /// <summary>Ключи обеих задач и описания для скрытых концов.</summary>
        internal long From, To;
        /// <summary>Описание предшественника и последователя.</summary>
        internal string FromText, ToText;
    }

    /// <summary>Рисование линий и маркеров скрытых связей для общих календарных поверхностей.</summary>
    internal sealed class CalendarLinks
    {
        /// <summary>Области подсказок в координатах текущего Paint.</summary>
        private readonly Dictionary<Rectangle, string> markers = new Dictionary<Rectangle, string>();
        /// <summary>Подсказка скрытых концов по позиции указателя.</summary>
        internal string Hint(Point point) => markers.Where(p => p.Key.Contains(point)).Select(p => p.Value).FirstOrDefault();

        /// <summary>Показывает горизонтальные стрелки на нижней дорожке собственных полос, не перекрывая подписи.</summary>
        /// <param name="graphics">Текущий холст.</param>
        /// <param name="owner">Тематический владелец.</param>
        /// <param name="links">Полный граф зависимостей.</param>
        /// <param name="bands">Границы видимых задач, включая за пределами viewport.</param>
        /// <param name="obstacles">Фактические сегменты всех полос.</param>
        /// <param name="filtered">Задачи, скрытые именно фильтром проектов.</param>
        /// <param name="mode">Режим отображения.</param>
        /// <param name="selected">Выбранная задача.</param>
        internal void Draw(Graphics graphics, Control owner, IEnumerable<CalendarLink> links,
            Dictionary<long, Rectangle[]> bands, List<Rectangle> obstacles, ISet<long> filtered, CalendarLinkMode mode, long selected)
        {
            markers.Clear();
            if (mode == CalendarLinkMode.None) return;
            var hidden = new Dictionary<Tuple<long, bool>, List<string>>();
            var palette = ThemeManager.PaletteFor(owner);
            Color color = ThemeVisuals.CalendarLinkColor(palette);
            Color markerColor = palette.Window.GetBrightness() < 0.5f ? palette.Focus : color;
            var state = graphics.Save();
            try
            {
                var clip = Rectangle.Ceiling(graphics.ClipBounds);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var outline = new Pen(ThemeVisuals.CalendarLinkOutline(palette), 2.8f) { LineJoin = LineJoin.Round })
                using (var pen = new Pen(color, 1.5f) { LineJoin = LineJoin.Round })
                using (var brush = new SolidBrush(color))
                {
                    foreach (var link in links)
                    {
                        if (mode == CalendarLinkMode.Selected && link.From != selected && link.To != selected) continue;
                        bool hasFrom = bands.TryGetValue(link.From, out Rectangle[] fromSegments);
                        bool hasTo = bands.TryGetValue(link.To, out Rectangle[] toSegments);
                        if (hasFrom && hasTo)
                        {
                            Rectangle from = fromSegments.Last(), to = toSegments.First();
                            var area = Rectangle.Inflate(Rectangle.Union(from, to), 12, 12);
                            if (!area.IntersectsWith(clip)) continue;
                            var route = Route(from, to, owner.Height);
                            if (route != null)
                                DrawBehindBands(graphics, outline, pen, brush, route, from, to, obstacles.Where(r => r.IntersectsWith(area)));
                        }
                        else if ((hasFrom && filtered.Contains(link.To)) || (hasTo && filtered.Contains(link.From)))
                        {
                            AddMarker(hidden, hasFrom ? link.From : link.To, hasTo, hasTo ? link.FromText : link.ToText);
                        }
                    }
                }
            }
            finally { graphics.Restore(state); }
            foreach (var entry in hidden)
            {
                bool left = entry.Key.Item2;
                Rectangle band = left ? bands[entry.Key.Item1].First() : bands[entry.Key.Item1].Last();
                var marker = new Rectangle(left ? band.Left - 27 : band.Right, band.Top, 27, Math.Min(21, band.Height));
                if (obstacles.Any(r => r.IntersectsWith(marker)))
                {
                    marker = new Rectangle(left ? band.Left - 9 : band.Right, band.Top, 9, Math.Min(21, band.Height));
                    if (obstacles.Any(r => r.IntersectsWith(marker)))
                    {
                        int x = left ? band.Left : band.Right - 9;
                        marker = new Rectangle(x, band.Top - 3, 9, 3);
                        if (marker.Top < 0 || obstacles.Any(r => r.IntersectsWith(marker)))
                            marker = new Rectangle(x, band.Bottom, 9, 3);
                        if (marker.Bottom > owner.Height || obstacles.Any(r => r.IntersectsWith(marker))) continue;
                    }
                }
                using (var brush = new SolidBrush(markerColor)) graphics.FillRectangle(brush, marker);
                if (marker.Height >= 10) TextRenderer.DrawText(graphics, marker.Width < 20 ? (left ? "‹" : "›") : left ? "‹ " + entry.Value.Count : entry.Value.Count + " ›",
                    owner.Font, marker, palette.Window, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                markers[marker] = (left ? "Предшественники скрыты фильтром проектов:" : "Последователи скрыты фильтром проектов:") + "\r\n" + string.Join("\r\n", entry.Value);
            }
        }

        /// <summary>Объединяет подсказки для одной кромки задачи.</summary>
        private static void AddMarker(Dictionary<Tuple<long, bool>, List<string>> markers, long id, bool left, string text)
        {
            var key = Tuple.Create(id, left);
            if (!markers.TryGetValue(key, out List<string> list)) markers[key] = list = new List<string>();
            list.Add(text);
        }

        /// <summary>Горизонтальная дорожка в нижней части сегмента, ниже наименования задачи.</summary>
        private static int TrackY(Rectangle band) => Math.Max(band.Top + 1, band.Bottom - 4);

        /// <summary>Строит маршрут под текстом с горизонтальной стрелкой к центру первого сегмента последователя.</summary>
        /// <param name="from">Последний сегмент предшественника.</param>
        /// <param name="to">Первый сегмент последователя.</param>
        /// <param name="height">Высота доступного холста.</param>
        internal static Point[] Route(Rectangle from, Rectangle to, int height = int.MaxValue)
        {
            if (from.Width < 12 || to.Width < 12 || from.Height < 12 || to.Height < 12) return null;
            var a = new Point(from.Left + from.Width / 2, TrackY(from));
            var b = new Point(to.Left + to.Width / 2, TrackY(to));
            int left = from.Right, right = to.Left - 1;
            var candidates = new List<Point[]>();
            if (a.Y == b.Y) candidates.Add(new[] { a, b });
            if (right < left && a.Y != b.Y)
                candidates.Add(new[] { a, new Point(to.Left - 1, a.Y), new Point(to.Left - 1, b.Y), b });
            if (right >= left)
            {
                foreach (int x in new[] { left + (right - left) / 2, left, right }.Distinct())
                    candidates.Add(new[] { a, new Point(x, a.Y), new Point(x, b.Y), b });
                foreach (int y in new[] { Math.Min(from.Top, to.Top) - 4, Math.Max(from.Bottom, to.Bottom) + 4 })
                    candidates.Add(new[] { a, new Point(left, a.Y), new Point(left, y),
                        new Point(right, y), new Point(right, b.Y), b });
            }
            return candidates.Select(Simplify).Where(p => p.Length >= 2 && p.Distinct().Count() == p.Length &&
                p.All(q => q.Y >= 0 && q.Y < height) && p[p.Length - 2].Y == b.Y &&
                Math.Abs(b.X - p[p.Length - 2].X) >= 7)
                .OrderBy(p => p.Zip(p.Skip(1), Distance).Sum() + 8 * p.Length).FirstOrDefault();
        }

        /// <summary>Длина ортогонального звена в пикселях.</summary>
        private static int Distance(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

        /// <summary>Удаляет нулевые и избыточные звенья, исключая артефакты GDI+ при поворотах.</summary>
        private static Point[] Simplify(Point[] points)
        {
            var result = new List<Point>();
            foreach (var p in points)
            {
                if (result.Count > 0 && result[result.Count - 1] == p) continue;
                if (result.Count >= 2)
                {
                    Point a = result[result.Count - 2], b = result[result.Count - 1];
                    if (a.X == b.X && b.X == p.X && (long)(b.Y - a.Y) * (p.Y - b.Y) >= 0 ||
                        a.Y == b.Y && b.Y == p.Y && (long)(b.X - a.X) * (p.X - b.X) >= 0)
                        result.RemoveAt(result.Count - 1);
                }
                result.Add(p);
            }
            return result.ToArray();
        }

        /// <summary>Прячет части линии за чужими полосами, оставляя видимыми собственные концы.</summary>
        /// <param name="graphics">Холст календаря.</param>
        /// <param name="outline">Контур.</param>
        /// <param name="pen">Основная линия.</param>
        /// <param name="brush">Заливка стрелки.</param>
        /// <param name="route">Маршрут связи.</param>
        /// <param name="from">Сегмент предшественника.</param>
        /// <param name="to">Сегмент последователя.</param>
        /// <param name="obstacles">Полосы в области связи.</param>
        private static void DrawBehindBands(Graphics graphics, Pen outline, Pen pen, Brush brush, Point[] route,
            Rectangle from, Rectangle to, IEnumerable<Rectangle> obstacles)
        {
            var state = graphics.Save();
            try
            {
                foreach (var band in obstacles)
                    if (band != from && band != to) graphics.ExcludeClip(band);
                DrawArrow(graphics, outline, pen, brush, route);
            }
            finally { graphics.Restore(state); }
        }

        /// <summary>Рисует явную стрелку на последнем ненулевом звене, независимо от GDI+ LineCap.</summary>
        /// <param name="graphics">Холст календаря.</param>
        /// <param name="outline">Контур для контраста на разных поверхностях.</param>
        /// <param name="pen">Основная линия связи.</param>
        /// <param name="brush">Заливка наконечника.</param>
        /// <param name="route">Проверенный маршрут стрелки.</param>
        private static void DrawArrow(Graphics graphics, Pen outline, Pen pen, Brush brush, Point[] route)
        {
            Point tip = route[route.Length - 1], previous = route[route.Length - 2];
            int dx = Math.Sign(tip.X - previous.X), dy = Math.Sign(tip.Y - previous.Y);
            int length = Math.Min(7, Math.Abs(tip.X - previous.X) + Math.Abs(tip.Y - previous.Y));
            if (length == 0) return;
            graphics.DrawLines(outline, route);
            graphics.DrawLines(pen, route);
            var center = new Point(tip.X - dx * length, tip.Y - dy * length);
            var arrow = new[] { tip, new Point(center.X - dy * 2, center.Y + dx * 2),
                new Point(center.X + dy * 2, center.Y - dx * 2) };
            graphics.DrawPolygon(outline, arrow);
            graphics.FillPolygon(brush, arrow);
        }
    }
}
