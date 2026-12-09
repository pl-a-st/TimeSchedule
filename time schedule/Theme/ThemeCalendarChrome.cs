using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Общая палитра и оформление навигации штатного календаря и нативного раскрытия DateTimePicker.</summary>
    internal static class ThemeCalendarChrome
    {
        /// <summary>Адаптеры нативного раскрытия, привязанные к сроку жизни поля даты.</summary>
        private static readonly ConditionalWeakTable<DateTimePicker, PickerAdapter> pickers = new ConditionalWeakTable<DateTimePicker, PickerAdapter>();
        /// <summary>Команды календаря для палитры, диапазонов и геометрии.</summary>
        private const int SetColor = 0x100A, GetMonthRange = 0x1007, GetRange = 0x1011, GetView = 0x1016, GetGridInfo = 0x1018, GetPickerCalendar = 0x1008;

        /// <summary>Отключает визуальный стиль отдельного HWND для применения штатной цветовой палитры.</summary>
        internal static void DisableNativeTheme(IntPtr hwnd)
        {
            int result = SetWindowTheme(hwnd, string.Empty, string.Empty);
            if (result < 0) throw new ExternalException("Не удалось отключить системное оформление календаря.", result);
        }

        /// <summary>Выбирает контрастный цвет названий дней недели, связанный Windows с фоном заголовка.</summary>
        internal static void ApplyColors(IntPtr hwnd, ThemePalette palette, bool enabled)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
            Color surface = enabled ? palette.Surface : palette.ButtonDisabled;
            Color text = enabled ? palette.Text : palette.MutedText;
            Color[] colors = { surface, text, palette.MutedText, surface, surface, palette.MutedText };
            for (int i = 0; i < colors.Length; i++)
                SendMessage(hwnd, SetColor, new IntPtr(i), new IntPtr(ColorTranslator.ToWin32(colors[i])));
            InvalidateRect(hwnd, IntPtr.Zero, false);
        }

        /// <summary>Подключает штатный выпадающий календарь; собственный StyledDateTimePicker продолжает использовать прежнее раскрытие.</summary>
        internal static void ApplyPicker(DateTimePicker picker, ThemePalette palette)
        {
            if (picker is StyledDateTimePicker) return;
            if (!pickers.TryGetValue(picker, out PickerAdapter adapter))
            {
                adapter = new PickerAdapter(picker);
                pickers.Add(picker, adapter);
            }
            adapter.Refresh(palette);
        }

        /// <summary>Сообщения, после которых штатный календарь может перерисовать навигацию.</summary>
        internal static bool IsNavigationMessage(int message)
        {
            return message == 0x000F || message == 0x0200 || message == 0x0201 || message == 0x0202 ||
                message == 0x02A3 || message == 0x0113 || message == 0x0100 || message == 0x000A;
        }

        /// <summary>Оформляет только кнопки с подтверждённой геометрией и диапазоном; штатный ввод не перехватывается.</summary>
        internal static void DrawNavigation(IntPtr hwnd, bool enabled, bool rtl, ThemePalette palette)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || !IsWindowVisible(hwnd) || rtl) return;
            if (SendMessage(hwnd, GetView, IntPtr.Zero, IntPtr.Zero) != IntPtr.Zero) return;
            if (!TryPart(hwnd, 2, out Rectangle previous) || !TryPart(hwnd, 1, out Rectangle next)) return;
            if (!GetClientRect(hwnd, out NativeRect client) || !client.Bounds.Contains(previous) || !client.Bounds.Contains(next)) return;
            NativeRange shown = new NativeRange(), limits = new NativeRange();
            if (SendMessage(hwnd, GetMonthRange, IntPtr.Zero, ref shown).ToInt64() <= 0 || shown.Start.Year == 0 || shown.End.Year == 0) return;
            long flags = SendMessage(hwnd, GetRange, IntPtr.Zero, ref limits).ToInt64();
            bool prevEnabled = enabled && ((flags & 1) == 0 || MonthKey(shown.Start) > MonthKey(limits.Start));
            bool nextEnabled = enabled && ((flags & 2) == 0 || MonthKey(shown.End) < MonthKey(limits.End));
            IntPtr dc = GetDC(hwnd);
            if (dc == IntPtr.Zero) return;
            try
            {
                Point mouse = Cursor.Position;
                if (!ScreenToClient(hwnd, ref mouse)) mouse = new Point(-1, -1);
                using (Graphics graphics = Graphics.FromHdc(dc))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    DrawArrow(graphics, previous, false, prevEnabled, mouse, palette);
                    DrawArrow(graphics, next, true, nextEnabled, mouse, palette);
                }
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            { System.Diagnostics.Trace.WriteLine("TS-04 calendar navigation fallback: " + ex); }
            finally { ReleaseDC(hwnd, dc); }
        }

        /// <summary>Сравнивает отображаемые месяцы без преобразования необязательных дат в DateTime.</summary>
        private static int MonthKey(SystemTime date) { return date.Year * 12 + date.Month; }

        /// <summary>Читает прямоугольник части из MCGRIDINFO; отсутствие поддержки сохраняет штатную кнопку.</summary>
        private static bool TryPart(IntPtr hwnd, uint part, out Rectangle bounds)
        {
            var info = new CalendarGridInfo { Size = (uint)Marshal.SizeOf(typeof(CalendarGridInfo)), Part = part, Flags = 2 };
            bool success = SendMessage(hwnd, GetGridInfo, IntPtr.Zero, ref info) != IntPtr.Zero;
            bounds = info.Rect.Bounds;
            return success && bounds.Width >= 8 && bounds.Height >= 8;
        }

        /// <summary>Рисует матовую кнопку поверх её штатного прямоугольника без изменения зоны нажатия.</summary>
        private static void DrawArrow(Graphics graphics, Rectangle bounds, bool right, bool enabled, Point mouse, ThemePalette palette)
        {
            Color surface = !enabled ? palette.ButtonDisabled : bounds.Contains(mouse) ?
                ((Control.MouseButtons & MouseButtons.Left) != 0 ? palette.ButtonPressed : palette.ButtonHover) : palette.Button;
            using (var background = new SolidBrush(palette.MutedText)) graphics.FillRectangle(background, bounds);
            Rectangle face = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            using (var path = ThemeVisuals.InputPath(face))
            using (var fill = new SolidBrush(surface)) graphics.FillPath(fill, path);
            ThemeVisuals.DrawScrollArrow(graphics, bounds, true, right ? 1 : -1, enabled ? palette.Text : palette.MutedText);
        }

        /// <summary>Сопровождает только временный нативный HWND календаря, а не модель даты.</summary>
        private sealed class PickerAdapter : NativeWindow
        {
            /// <summary>Поле даты, которому принадлежит раскрытие.</summary>
            private readonly DateTimePicker picker;
            /// <summary>Последняя успешно применённая палитра.</summary>
            private ThemePalette applied;
            /// <summary>Подключает события открытия, закрытия и уничтожения.</summary>
            internal PickerAdapter(DateTimePicker source)
            {
                picker = source;
                picker.DropDown += Opened;
                picker.CloseUp += Closed;
                picker.HandleDestroyed += Closed;
                picker.Disposed += Disposed;
            }
            /// <summary>Применяет цвета при открытом календаре, не создавая HWND принудительно.</summary>
            internal void Refresh(ThemePalette palette)
            {
                if (Handle != IntPtr.Zero && IsWindow(Handle) && !ReferenceEquals(applied, palette))
                {
                    ApplyColors(Handle, palette, picker.Enabled);
                    applied = palette;
                }
            }
            /// <summary>Получает HWND штатного раскрытия и подключает декоративную отрисовку.</summary>
            private void Opened(object sender, EventArgs e)
            {
                Closed(sender, e);
                if (!picker.IsHandleCreated || !ThemeBasicControls.IsPilot(picker)) return;
                IntPtr hwnd = SendMessage(picker.Handle, GetPickerCalendar, IntPtr.Zero, IntPtr.Zero);
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return;
                try
                {
                    DisableNativeTheme(hwnd);
                    if (!IsWindow(hwnd)) return;
                    AssignHandle(hwnd);
                    Refresh(ThemeManager.PaletteFor(picker));
                }
                catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
                {
                    Closed(sender, e);
                    System.Diagnostics.Trace.WriteLine("TS-04 date popup fallback: " + ex);
                }
            }
            /// <summary>Снимает только собственный перехват; HWND уничтожает Windows.</summary>
            private void Closed(object sender, EventArgs e)
            {
                if (Handle != IntPtr.Zero) ReleaseHandle();
                applied = null;
            }
            /// <summary>Освобождает все подписки вместе с полем даты.</summary>
            private void Disposed(object sender, EventArgs e)
            {
                Closed(sender, e);
                picker.DropDown -= Opened;
                picker.CloseUp -= Closed;
                picker.HandleDestroyed -= Closed;
                picker.Disposed -= Disposed;
                pickers.Remove(picker);
            }
            /// <summary>Сохраняет штатную обработку всех сообщений и оформляет только подтверждённую навигацию.</summary>
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (Handle != IntPtr.Zero && !picker.IsDisposed && !picker.Disposing && IsNavigationMessage(m.Msg))
                    DrawNavigation(Handle, picker.Enabled, picker.RightToLeft == RightToLeft.Yes, ThemeManager.PaletteFor(picker));
            }
        }

        /// <summary>Штатная структура SYSTEMTIME.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct SystemTime
        {
            /// <summary>Поля календарной даты и времени.</summary>
            internal ushort Year, Month, DayOfWeek, Day, Hour, Minute, Second, Milliseconds;
        }
        /// <summary>Массив двух SYSTEMTIME для диапазонов.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRange
        {
            /// <summary>Начало и конец диапазона.</summary>
            internal SystemTime Start, End;
        }
        /// <summary>Прямоугольник Windows.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            /// <summary>Границы в координатах клиента.</summary>
            internal int Left, Top, Right, Bottom;
            /// <summary>Управляемое представление геометрии.</summary>
            internal Rectangle Bounds { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }
        /// <summary>MCGRIDINFO с указателями соответствующей разрядности процесса.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct CalendarGridInfo
        {
            /// <summary>Размер, часть и запрашиваемые поля.</summary>
            internal uint Size, Part, Flags;
            /// <summary>Индексы и 32-битный BOOL выбора.</summary>
            internal int Calendar, Row, Column, Selected;
            /// <summary>Начальная и конечная даты.</summary>
            internal SystemTime Start, End;
            /// <summary>Возвращаемый прямоугольник.</summary>
            internal NativeRect Rect;
            /// <summary>Необязательный указатель имени и его длина.</summary>
            internal IntPtr Name;
            internal UIntPtr NameLength;
        }
        /// <summary>Устанавливает системную тему отдельного HWND.</summary>
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);
        /// <summary>Передаёт штатную команду окну.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        /// <summary>Получает даты диапазона.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, ref NativeRange range);
        /// <summary>Получает геометрию части календаря.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, ref CalendarGridInfo info);
        /// <summary>Проверяет существование нативного окна.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindow(IntPtr hwnd);
        /// <summary>Проверяет видимость нативного окна.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(IntPtr hwnd);
        /// <summary>Получает границы клиентской области.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rect);
        /// <summary>Преобразует положение курсора в координаты клиента.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
        /// <summary>Запрашивает перерисовку штатной поверхности.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, bool erase);
        /// <summary>Получает DC клиента для декоративной навигации.</summary>
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        /// <summary>Возвращает полученный DC системе.</summary>
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    }
}
