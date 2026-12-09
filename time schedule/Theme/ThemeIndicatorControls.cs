using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Оформляет штатные календарь, индикатор и регулятор без замены их моделей и событий.</summary>
    internal sealed class ThemeIndicatorControls : NativeWindow
    {
        /// <summary>Один адаптер на экземпляр контрола.</summary>
        private static readonly ConditionalWeakTable<Control, ThemeIndicatorControls> attached = new ConditionalWeakTable<Control, ThemeIndicatorControls>();
        /// <summary>Исходный контрол, сохраняющий штатную обработку ввода.</summary>
        private readonly Control source;
        /// <summary>Признаки отключённой системной темы календаря и диагностированного сбоя.</summary>
        private bool calendarThemeDisabled, failed;
        /// <summary>Таймер неопределённого прогресса; работает только у видимого индикатора Marquee.</summary>
        private Timer marqueeTimer;
        /// <summary>Текущая фаза движения в пределах полного прохода.</summary>
        private int marqueeFrame;
        /// <summary>Количество кадров одного прохода, как у StyledMarqueeProgressIndicator.</summary>
        private const int MarqueeFrames = 80;
        /// <summary>Сообщения рисования и изменения нативного индикатора.</summary>
        private const int WmPaint = 0x000F, WmEraseBackground = 0x0014, WmTimer = 0x0113, ReflectedNotify = 0x204E;
        /// <summary>Уведомление custom draw и стадии рисования регулятора.</summary>
        private const int NmCustomDraw = -12, PrePaint = 1, ItemPrePaint = 0x10001, NotifyItems = 0x20, SkipDefault = 4;
        /// <summary>Части штатного регулятора.</summary>
        private enum TrackPart { Ticks = 1, Thumb = 2, Channel = 3 }
        /// <summary>Команды чтения геометрии и делений регулятора.</summary>
        private const int GetThumbRect = 0x0419, GetChannelRect = 0x041A;

        /// <summary>Подключает оформление после формирования испытательной формы.</summary>
        /// <param name="control">Штатный контрол.</param>
        /// <param name="palette">Текущая палитра.</param>
        internal static void Apply(Control control, ThemePalette palette)
        {
            if (!(control is MonthCalendar) && !(control is ProgressBar) && !(control is TrackBar)) return;
            if (!attached.TryGetValue(control, out ThemeIndicatorControls adapter))
            {
                adapter = new ThemeIndicatorControls(control);
                attached.Add(control, adapter);
            }
            adapter.RefreshTheme(palette);
        }

        /// <summary>Обновляет только цвета уже подключённого отдельного календаря.</summary>
        internal static void RefreshWindowColors(MonthCalendar calendar, ThemePalette palette)
        {
            if (attached.TryGetValue(calendar, out ThemeIndicatorControls adapter)) adapter.RefreshTheme(palette);
        }

        /// <summary>Подписывается на жизненный цикл исходного HWND, не создавая его принудительно.</summary>
        /// <param name="control">Оформляемый контрол.</param>
        private ThemeIndicatorControls(Control control)
        {
            source = control;
            source.HandleCreated += HandleCreated;
            source.HandleDestroyed += HandleDestroyed;
            source.EnabledChanged += AppearanceChanged;
            source.ParentChanged += AppearanceChanged;
            source.VisibleChanged += AppearanceChanged;
            source.Disposed += SourceDisposed;
            if (source.IsHandleCreated) AssignHandle(source.Handle);
        }

        /// <summary>Восстанавливает оформление после пересоздания штатного HWND.</summary>
        private void HandleCreated(object sender, EventArgs e)
        {
            if (Handle != IntPtr.Zero) ReleaseHandle();
            AssignHandle(source.Handle);
            calendarThemeDisabled = false;
            RefreshTheme(ThemeManager.PaletteFor(source));
        }

        /// <summary>Отвязывается от уничтоженного HWND.</summary>
        private void HandleDestroyed(object sender, EventArgs e)
        {
            calendarThemeDisabled = false;
            marqueeTimer?.Stop();
            if (Handle != IntPtr.Zero) ReleaseHandle();
        }

        /// <summary>Освобождает наблюдатель и все подписки вместе с контролом.</summary>
        private void SourceDisposed(object sender, EventArgs e)
        {
            HandleDestroyed(sender, e);
            source.HandleCreated -= HandleCreated;
            source.HandleDestroyed -= HandleDestroyed;
            source.EnabledChanged -= AppearanceChanged;
            source.ParentChanged -= AppearanceChanged;
            source.VisibleChanged -= AppearanceChanged;
            if (marqueeTimer != null)
            {
                marqueeTimer.Tick -= MarqueeTick;
                marqueeTimer.Dispose();
                marqueeTimer = null;
            }
            source.Disposed -= SourceDisposed;
            attached.Remove(source);
        }

        /// <summary>Обновляет цвета при изменении доступности и контейнера.</summary>
        private void AppearanceChanged(object sender, EventArgs e) { RefreshTheme(ThemeManager.PaletteFor(source)); }

        /// <summary>Обновляет оформление без изменения размеров, значения и диапазона.</summary>
        /// <param name="palette">Действующая палитра.</param>
        private void RefreshTheme(ThemePalette palette)
        {
            if (failed || source.IsDisposed || source.Disposing || !ThemeBasicControls.IsPilot(source)) return;
            try
            {
                if (source is MonthCalendar calendar) ApplyCalendar(calendar, palette);
                else if (source is TrackBar) source.BackColor = source.Parent?.BackColor ?? palette.Window;
                else if (source is ProgressBar progress) SyncMarquee(progress);
                source.Invalidate();
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            { Fail(ex); }
        }

        /// <summary>Использует штатную палитру MonthCalendar, которую визуальные стили Windows обычно игнорируют.</summary>
        /// <param name="calendar">Исходный календарь с неизменённой логикой дат.</param>
        /// <param name="palette">Цвета текущей темы.</param>
        private void ApplyCalendar(MonthCalendar calendar, ThemePalette palette)
        {
            Color surface = calendar.Enabled ? palette.Surface : palette.ButtonDisabled;
            Color text = calendar.Enabled ? palette.Text : palette.MutedText;
            calendar.BackColor = surface;
            calendar.ForeColor = text;
            calendar.TitleBackColor = palette.MutedText;
            calendar.TitleForeColor = surface;
            calendar.TrailingForeColor = palette.MutedText;
            if (Handle == IntPtr.Zero) return;
            if (!calendarThemeDisabled)
            {
                ThemeCalendarChrome.DisableNativeTheme(Handle);
                calendarThemeDisabled = true;
            }
            ThemeCalendarChrome.ApplyColors(Handle, palette, calendar.Enabled);
        }

        /// <summary>Включает анимацию только для видимого штатного Marquee с положительной скоростью.</summary>
        private void SyncMarquee(ProgressBar progress)
        {
            bool active = !failed && progress.Style == ProgressBarStyle.Marquee && progress.MarqueeAnimationSpeed > 0 &&
                progress.Enabled && progress.Visible && progress.IsHandleCreated && progress.RightToLeft != RightToLeft.Yes;
            if (!active) { marqueeTimer?.Stop(); return; }
            if (marqueeTimer == null)
            {
                marqueeTimer = new Timer();
                marqueeTimer.Tick += MarqueeTick;
            }
            int interval = Math.Max(15, progress.MarqueeAnimationSpeed);
            if (marqueeTimer.Interval != interval) marqueeTimer.Interval = interval;
            if (!marqueeTimer.Enabled) marqueeTimer.Start();
        }

        /// <summary>Сдвигает только изображение бегунка, не меняя Value штатного индикатора.</summary>
        private void MarqueeTick(object sender, EventArgs e)
        {
            if (source.IsDisposed || source.Disposing) { marqueeTimer?.Stop(); return; }
            SyncMarquee((ProgressBar)source);
            if (!marqueeTimer.Enabled) return;
            marqueeFrame = (marqueeFrame + 1) % MarqueeFrames;
            source.Invalidate();
        }

        /// <summary>Оставляет штатные сообщения ввода, перехватывая только операции рисования.</summary>
        /// <param name="m">Исходное сообщение Windows.</param>
        protected override void WndProc(ref Message m)
        {
            if (!failed && !source.IsDisposed && !source.Disposing && ThemeBasicControls.IsPilot(source))
            {
                if (source is ProgressBar progress && progress.RightToLeft != RightToLeft.Yes)
                {
                    if (m.Msg == WmEraseBackground) { m.Result = new IntPtr(1); return; }
                    if (m.Msg == WmTimer && progress.Style == ProgressBarStyle.Marquee) { m.Result = IntPtr.Zero; return; }
                    if (m.Msg == WmPaint && PaintProgress(progress)) { m.Result = IntPtr.Zero; return; }
                }
                if (source is TrackBar track && m.Msg == ReflectedNotify && TryDrawTrack(track, ref m)) return;
            }
            base.WndProc(ref m);
            if (failed || source.IsDisposed || source.Disposing || !ThemeBasicControls.IsPilot(source)) return;
            if (source is ProgressBar indicator && m.Msg >= 0x0401 && m.Msg <= 0x040A)
            {
                SyncMarquee(indicator);
                source.Invalidate();
            }
            if (source is MonthCalendar calendar && ThemeCalendarChrome.IsNavigationMessage(m.Msg))
                ThemeCalendarChrome.DrawNavigation(Handle, calendar.Enabled, calendar.RightToLeft == RightToLeft.Yes, ThemeManager.PaletteFor(calendar));

        }

        /// <summary>Рисует определённый прогресс в стиле принятого индикатора загрузки.</summary>
        /// <param name="progress">Штатный индикатор с действительными границами и значением.</param>
        private bool PaintProgress(ProgressBar progress)
        {
            IntPtr hwnd = Handle, dc = BeginPaint(hwnd, out PaintStruct paint);
            if (dc == IntPtr.Zero) return false;
            Exception failure = null;
            try
            {
                using (Graphics graphics = Graphics.FromHdc(dc)) DrawProgress(graphics, progress);
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            { failure = ex; }
            finally { EndPaint(hwnd, ref paint); }
            if (failure != null) Fail(failure);
            return true;
        }

        /// <summary>Рисует рамку и пропорциональную заливку на существующей поверхности индикатора.</summary>
        /// <param name="graphics">Контекст штатной области перерисовки.</param>
        /// <param name="progress">Значение и размеры исходного контрола.</param>
        private void DrawProgress(Graphics graphics, ProgressBar progress)
        {
            ThemePalette palette = ThemeManager.PaletteFor(source);
            graphics.Clear(progress.Parent?.BackColor ?? palette.Window);
            Rectangle outer = new Rectangle(1, 1, progress.Width - 3, progress.Height - 3);
            if (outer.Width < 2 || outer.Height < 2) return;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            FillRounded(graphics, outer, progress.Enabled ? palette.Surface : palette.ButtonDisabled);
            Rectangle inner = Rectangle.Inflate(outer, -4, -5);
            if (progress.Style == ProgressBarStyle.Marquee) DrawMarquee(graphics, inner, progress.Enabled ? palette.Focus : palette.MutedText);
            else
            {
                double range = (double)progress.Maximum - progress.Minimum;
                double fraction = range > 0 ? (progress.Value - (double)progress.Minimum) / range : 1;
                int width = (int)Math.Round(inner.Width * Math.Max(0, Math.Min(1, fraction)));
                if (width > 0 && inner.Height > 0)
                    FillRounded(graphics, new Rectangle(inner.X, inner.Y, width, inner.Height), progress.Enabled ? palette.Focus : palette.MutedText);
            }
            using (var path = ThemeVisuals.InputPath(outer))
            using (var pen = new Pen(palette.Grid)) graphics.DrawPath(pen, path);
        }

        /// <summary>Рисует движущийся фрагмент, ограниченный геометрией внутренней дорожки.</summary>
        private void DrawMarquee(Graphics graphics, Rectangle inner, Color color)
        {
            if (inner.Width < 2 || inner.Height < 2) return;
            int width = Math.Min(inner.Width, Math.Max(28, inner.Width / 4));
            int left = inner.Left - width + (int)Math.Round((inner.Width + width) * (double)marqueeFrame / MarqueeFrames);
            GraphicsState state = graphics.Save();
            try
            {
                using (var clip = ThemeVisuals.InputPath(inner)) graphics.SetClip(clip, CombineMode.Intersect);
                FillRounded(graphics, new Rectangle(left, inner.Top, width, inner.Height), color);
            }
            finally { graphics.Restore(state); }
        }

        /// <summary>Обрабатывает отражённый WinForms запрос custom draw штатного регулятора обеих ориентаций.</summary>
        /// <param name="track">Исходный регулятор.</param>
        /// <param name="m">Отражённое уведомление WM_NOTIFY.</param>
        private bool TryDrawTrack(TrackBar track, ref Message m)
        {
            if (m.LParam == IntPtr.Zero || track.RightToLeft == RightToLeft.Yes) return false;
            NativeHeader header = Marshal.PtrToStructure<NativeHeader>(m.LParam);
            if (header.Code != NmCustomDraw || header.From != Handle) return false;
            NativeDraw draw = Marshal.PtrToStructure<NativeDraw>(m.LParam);
            if (draw.Stage == PrePaint) { m.Result = new IntPtr(NotifyItems); return true; }
            if (draw.Stage != ItemPrePaint || draw.Dc == IntPtr.Zero) return false;
            try
            {
                using (Graphics graphics = Graphics.FromHdc(draw.Dc))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    if (!DrawTrackPart(graphics, track, draw)) return false;
                }
                m.Result = new IntPtr(SkipDefault);
                return true;
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            { Fail(ex); return false; }
        }

        /// <summary>Оформляет части регулятора в границах, определённых нативным механизмом.</summary>
        /// <param name="graphics">Контекст custom draw.</param>
        /// <param name="track">Штатный регулятор.</param>
        /// <param name="draw">Геометрия текущей части.</param>
        private bool DrawTrackPart(Graphics graphics, TrackBar track, NativeDraw draw)
        {
            ThemePalette palette = ThemeManager.PaletteFor(source);
            Rectangle bounds = draw.Bounds.Rectangle;
            if ((TrackPart)draw.Item.ToUInt64() != TrackPart.Ticks && (bounds.Width < 1 || bounds.Height < 1)) return false;
            switch ((TrackPart)draw.Item.ToUInt64())
            {
                case TrackPart.Channel:
                    FillRounded(graphics, bounds, track.Enabled ? palette.ButtonHover : palette.ButtonDisabled);
                    return true;
                case TrackPart.Thumb:
                    Color fill = !track.Enabled ? palette.ButtonDisabled : (draw.State & 1) != 0 ? palette.Accent : palette.Focus;
                    FillRounded(graphics, Rectangle.Inflate(bounds, -1, -1), fill);
                    if (track.Focused) ThemeBasicControls.DrawFocus(graphics, Rectangle.Inflate(bounds, -2, -2), 3, palette.ButtonFocus);
                    return true;
                case TrackPart.Ticks:
                    return DrawTicks(graphics, track, palette);
                default: return false;
            }
        }

        /// <summary>Распределяет деления TickFrequency по диапазону штатного регулятора и фактической дорожке.</summary>
        /// <param name="graphics">Контекст регулятора.</param>
        /// <param name="track">Исходный регулятор.</param>
        /// <param name="palette">Цвета темы.</param>
        private bool DrawTicks(Graphics graphics, TrackBar track, ThemePalette palette)
        {
            if (track.TickStyle == TickStyle.None) return true;
            NativeRect channel = new NativeRect(), thumb = new NativeRect();
            SendMessage(Handle, GetChannelRect, IntPtr.Zero, ref channel);
            SendMessage(Handle, GetThumbRect, IntPtr.Zero, ref thumb);
            bool vertical = track.Orientation == Orientation.Vertical;
            Rectangle channelBounds = channel.Rectangle, thumbBounds = thumb.Rectangle;
            if (channelBounds.Width <= 0 || channelBounds.Height <= 0 || thumbBounds.Width <= 0 || thumbBounds.Height <= 0) return false;
            int half = (vertical ? thumbBounds.Height : thumbBounds.Width) / 2;
            int first = (vertical ? channelBounds.Top : channelBounds.Left) + half;
            int last = (vertical ? channelBounds.Bottom : channelBounds.Right) - half - 1;
            long range = (long)track.Maximum - track.Minimum;
            int frequency = track.TickFrequency;
            int length = vertical ? track.ClientSize.Height : track.ClientSize.Width;
            if (first < 0 || last >= length || last < first || range <= 0 || frequency <= 0 || range / frequency > 10000) return false;
            using (var pen = new Pen(track.Enabled ? palette.MutedText : palette.Grid))
            {
                for (long offset = 0; offset < range; offset += frequency)
                    DrawTick(graphics, pen, track, thumbBounds, first + (int)Math.Round((last - first) * (double)offset / range));
                DrawTick(graphics, pen, track, thumbBounds, last);
            }
            return true;
        }

        /// <summary>Рисует отметку на заданной стороне бегунка в соответствующей ориентации.</summary>
        private static void DrawTick(Graphics graphics, Pen pen, TrackBar track, Rectangle thumb, int position)
        {
            bool vertical = track.Orientation == Orientation.Vertical;
            if (track.TickStyle == TickStyle.TopLeft || track.TickStyle == TickStyle.Both)
            {
                if (vertical) graphics.DrawLine(pen, thumb.Left - 5, position, thumb.Left - 2, position);
                else graphics.DrawLine(pen, position, thumb.Top - 5, position, thumb.Top - 2);
            }
            if (track.TickStyle == TickStyle.BottomRight || track.TickStyle == TickStyle.Both)
            {
                if (vertical) graphics.DrawLine(pen, thumb.Right + 1, position, thumb.Right + 4, position);
                else graphics.DrawLine(pen, position, thumb.Bottom + 1, position, thumb.Bottom + 4);
            }
        }

        /// <summary>Использует общую геометрию скруглений без выделения ресурса за пределами кадра.</summary>
        private static void FillRounded(Graphics graphics, Rectangle bounds, Color color)
        {
            if (bounds.Width < 1 || bounds.Height < 1) return;
            using (var brush = new SolidBrush(color))
                if (bounds.Width < 2 || bounds.Height < 2) graphics.FillRectangle(brush, bounds);
                else using (var path = ThemeVisuals.InputPath(bounds)) graphics.FillPath(brush, path);
        }

        /// <summary>Отключает необязательную отрисовку при диагностированном сбое и возвращает штатный режим.</summary>
        /// <param name="ex">Исключение визуального адаптера.</param>
        private void Fail(Exception ex)
        {
            failed = true;
            marqueeTimer?.Stop();
            System.Diagnostics.Trace.WriteLine("TS-04 indicator fallback: " + source.Name + " " + ex);
            if (!source.IsDisposed && !source.Disposing) source.Invalidate();
        }

        /// <summary>NMHDR с указателями, корректными для x86 и x64.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeHeader
        {
            /// <summary>HWND источника и идентификатор контрола.</summary>
            internal IntPtr From, Id;
            /// <summary>Код уведомления.</summary>
            internal int Code;
        }
        /// <summary>NMCUSTOMDRAW штатного контрола.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeDraw
        {
            /// <summary>Заголовок уведомления.</summary>
            internal NativeHeader Header;
            /// <summary>Стадия рисования.</summary>
            internal int Stage;
            /// <summary>Контекст устройства.</summary>
            internal IntPtr Dc;
            /// <summary>Границы части контрола.</summary>
            internal NativeRect Bounds;
            /// <summary>Идентификатор части.</summary>
            internal UIntPtr Item;
            /// <summary>Состояние части.</summary>
            internal uint State;
            /// <summary>Связанные данные элемента.</summary>
            internal IntPtr ItemParam;
        }
        /// <summary>Нативные границы прямоугольника.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            /// <summary>Координаты границ.</summary>
            internal int Left, Top, Right, Bottom;
            /// <summary>Преобразование в координаты GDI+.</summary>
            internal Rectangle Rectangle { get { return System.Drawing.Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }
        /// <summary>PAINTSTRUCT с 32-битными полями BOOL.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct PaintStruct
        {
            /// <summary>Контекст устройства.</summary>
            internal IntPtr Dc;
            /// <summary>Флаги и границы обновления.</summary>
            internal int Erase, Left, Top, Right, Bottom, Restore, IncUpdate;
            /// <summary>Резерв Windows.</summary>
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] internal byte[] Reserved;
        }
        /// <summary>Отправляет штатную команду контрола.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        /// <summary>Читает прямоугольник части регулятора.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, ref NativeRect rect);
        /// <summary>Получает контекст штатной перерисовки.</summary>
        [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PaintStruct paint);
        /// <summary>Завершает штатный цикл перерисовки.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EndPaint(IntPtr hwnd, ref PaintStruct paint);
    }
}
