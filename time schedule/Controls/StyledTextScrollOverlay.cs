using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Оформляет существующие нативные полосы текстового поля и передаёт позицию расширенного бегунка штатному HWND.</summary>
    internal sealed class StyledTextScrollOverlay : Control
    {
        /// <summary>Поле, владеющее текстом, выделением и прокруткой.</summary>
        private readonly TextBoxBase source;
        /// <summary>Наблюдатель сообщений исходного HWND.</summary>
        private readonly ScrollMessages messages;
        /// <summary>Защищает от повторного входа при изменении Region и Bounds.</summary>
        private bool synchronizing;
        /// <summary>Последняя геометрия вертикальной полосы.</summary>
        private ScrollSnapshot vertical;
        /// <summary>Последняя геометрия горизонтальной полосы.</summary>
        private ScrollSnapshot horizontal;
        /// <summary>Ось перетаскивания только расширенного визуального ползунка.</summary>
        private DragAxis dragAxis;
        /// <summary>Смещение указателя от начала визуального бегунка.</summary>
        private int dragOffset;
        /// <summary>Последняя координата указателя вдоль оси захвата.</summary>
        private int lastDragCoordinate;
        /// <summary>Оси прокрутки, для которых захват происходит в накладке.</summary>
        private enum DragAxis { None, Horizontal, Vertical }
        /// <summary>Идентификаторы системных полос и их состояний.</summary>
        private const int ObjIdVScroll = -5, ObjIdHScroll = -6;
        /// <summary>Минимальная видимая длина бегунка, ограниченная нативной дорожкой.</summary>
        private const int MinimumThumbLength = 20;
        /// <summary>Состояния отключённой, отсутствующей и невидимой системной полосы.</summary>
        private const uint StateUnavailable = 0x0001, StateInvisible = 0x8000, StateOffscreen = 0x10000;
        /// <summary>Сообщение, пропускающее ввод мышью к нижележащему исходному окну.</summary>
        private const int WmNcHitTest = 0x0084;
        /// <summary>Нативные команды прокрутки и пропуска колеса к исходному полю.</summary>
        private const int WmHScroll = 0x0114, WmVScroll = 0x0115, WmMouseWheel = 0x020A, WmMouseHWheel = 0x020E;
        /// <summary>Позиция ползунка передаётся нативному полю стандартным запросом.</summary>
        private const int SbThumbPosition = 4, SbEndScroll = 8;
        /// <summary>Получение диапазона, размера страницы и текущей позиции.</summary>
        private const uint ScrollInfoMask = 7;
        /// <summary>Передача проверки указателя исходному окну в том же потоке.</summary>
        private static readonly IntPtr HitTransparent = new IntPtr(-1);

        /// <summary>Подключает наблюдение только внутри уже созданной рамки поля.</summary>
        /// <param name="target">Существующий многострочный текстовый контрол.</param>
        internal StyledTextScrollOverlay(TextBoxBase target)
        {
            source = target ?? throw new ArgumentNullException(nameof(target));
            messages = new ScrollMessages(this);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Visible = false;
            source.HandleCreated += SourceHandleCreated;
            source.HandleDestroyed += SourceHandleDestroyed;
            source.LocationChanged += SourceChanged;
            source.SizeChanged += SourceChanged;
            source.VisibleChanged += SourceChanged;
            source.EnabledChanged += SourceChanged;
            source.TextChanged += SourceChanged;
            source.ParentChanged += SourceParentChanged;
            source.Disposed += SourceDisposed;
            ThemeManager.Changed += ThemeChanged;
            Application.Idle += SourceChanged;
            source.Parent.Controls.Add(this);
            if (source.IsHandleCreated) SourceHandleCreated(source, EventArgs.Empty);
            Synchronize();
        }

        /// <summary>Привязывает наблюдение к новому дескриптору при его создании или пересоздании.</summary>
        private void SourceHandleCreated(object sender, EventArgs e)
        {
            if (messages.Handle != IntPtr.Zero) messages.ReleaseHandle();
            if (!source.IsDisposed && source.IsHandleCreated) messages.AssignHandle(source.Handle);
            Synchronize();
        }

        /// <summary>Отвязывает наблюдатель от уничтожаемого HWND.</summary>
        private void SourceHandleDestroyed(object sender, EventArgs e)
        {
            if (messages.Handle != IntPtr.Zero) messages.ReleaseHandle();
            if (!IsDisposed && !Disposing)
            {
                dragAxis = DragAxis.None;
                if (Capture) Capture = false;
                Visible = false;
            }
        }

        /// <summary>Отслеживает штатную прокрутку, в том числе изменение положения клавиатурой.</summary>
        private void SourceChanged(object sender, EventArgs e) { Synchronize(); }

        /// <summary>Прекращает оформление после удаления поля из его рамки.</summary>
        private void SourceParentChanged(object sender, EventArgs e)
        {
            if (!ReferenceEquals(source.Parent, Parent)) Dispose();
        }

        /// <summary>Применяет новую палитру к уже существующей геометрии.</summary>
        private void ThemeChanged(object sender, EventArgs e) { Synchronize(); Invalidate(); }
        /// <summary>Освобождает наблюдение одновременно с исходным контролом.</summary>
        private void SourceDisposed(object sender, EventArgs e) { Dispose(); }

        /// <summary>Обновляет только области, реально занятые нативными полосами.</summary>
        private void Synchronize()
        {
            if (synchronizing || IsDisposed || Disposing || source.IsDisposed || source.Disposing) return;
            if (Parent == null || !source.IsHandleCreated || !source.Visible)
            {
                EndDrag();
                if (!IsDisposed && !Disposing) Visible = false;
                return;
            }
            synchronizing = true;
            try
            {
                if (!source.Enabled && dragAxis != DragAxis.None) EndDrag();
                if (IsDisposed || Disposing || source.IsDisposed || source.Disposing) return;
                bool moved = Bounds != source.Bounds;
                if (moved) Bounds = source.Bounds;
                ScrollSnapshot v = ReadScroll(false), h = ReadScroll(true);
                if (moved || !v.Equals(vertical) || !h.Equals(horizontal) || Region == null)
                {
                    vertical = v;
                    horizontal = h;
                    UpdateScrollRegion();
                    Invalidate();
                }
                bool show = !vertical.Track.IsEmpty || !horizontal.Track.IsEmpty;
                if (Visible != show) Visible = show;
                if (show && Parent.Controls.GetChildIndex(this) != 0) BringToFront();
            }
            finally { synchronizing = false; }
        }

        /// <summary>Считывает положение ползунка и его реальные границы из Windows.</summary>
        /// <param name="isHorizontal">Горизонтальная или вертикальная полоса.</param>
        private ScrollSnapshot ReadScroll(bool isHorizontal)
        {
            var info = new ScrollBarInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollBarInfo)) };
            if (!GetScrollBarInfo(source.Handle, isHorizontal ? ObjIdHScroll : ObjIdVScroll, ref info) ||
                (info.BarState & (StateInvisible | StateOffscreen)) != 0) return default(ScrollSnapshot);
            Point origin = Parent.PointToClient(new Point(info.Bounds.Left, info.Bounds.Top));
            var track = new Rectangle(origin.X - Left, origin.Y - Top,
                info.Bounds.Right - info.Bounds.Left, info.Bounds.Bottom - info.Bounds.Top);
            if (track.Width <= 0 || track.Height <= 0 || !ClientRectangle.Contains(track)) return default(ScrollSnapshot);
            int extent = isHorizontal ? track.Width : track.Height;
            int start = Math.Max(0, Math.Min(extent, info.ThumbTop));
            int end = Math.Max(start, Math.Min(extent, info.ThumbBottom));
            var state = new ScrollSnapshot { Track = track, Start = start, End = end, LineButton = info.LineButton,
                Unavailable = (info.BarState & StateUnavailable) != 0 ||
                    (info.ThumbState & StateUnavailable) != 0 || !source.Enabled };
            ReadDragRange(ref state, isHorizontal);
            return state;
        }

        /// <summary>Разрешает расширение только при диапазоне, представимом в штатном запросе позиции.</summary>
        /// <param name="state">Геометрия полосы, дополненная диапазоном прокрутки.</param>
        /// <param name="isHorizontal">Ось прокрутки.</param>
        private void ReadDragRange(ref ScrollSnapshot state, bool isHorizontal)
        {
            if (state.Unavailable || state.End <= state.Start || state.End - state.Start >= MinimumThumbLength ||
                isHorizontal && source.RightToLeft == RightToLeft.Yes) return;
            var info = new NativeScrollInfo { Size = (uint)Marshal.SizeOf(typeof(NativeScrollInfo)), Mask = ScrollInfoMask };
            if (!GetScrollInfo(source.Handle, isHorizontal ? 0 : 1, ref info)) return;
            long maximum = (long)info.Maximum - Math.Max(0L, (long)info.Page - 1);
            if (info.Minimum < 0 || maximum > ushort.MaxValue || maximum <= info.Minimum) return;
            if (info.Position < info.Minimum || info.Position > maximum) return;
            state.CanMap = true;
            state.Minimum = info.Minimum;
            state.Maximum = (int)maximum;
            state.Position = info.Position;
        }

        /// <summary>Оставляет клиентскую текстовую область открытой для штатной отрисовки и ввода.</summary>
        private void UpdateScrollRegion()
        {
            using (var region = new Region())
            {
                region.MakeEmpty();
                if (!vertical.Track.IsEmpty) region.Union(vertical.Track);
                if (!horizontal.Track.IsEmpty) region.Union(horizontal.Track);
                if (!vertical.Track.IsEmpty && !horizontal.Track.IsEmpty)
                {
                    Rectangle corner = new Rectangle(vertical.Track.X, horizontal.Track.Y,
                        vertical.Track.Width, horizontal.Track.Height);
                    if (ClientRectangle.Contains(corner)) region.Union(corner);
                }
                Region previous = Region;
                Region = region.Clone();
                if (previous != null) previous.Dispose();
            }
        }

        /// <summary>Рисует матовую дорожку и ползунок, положение которого определяется нативной полосой.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(source.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            DrawScroll(e.Graphics, vertical, false);
            DrawScroll(e.Graphics, horizontal, true);
            if (ThemeBasicControls.IsPilot(source))
            {
                DrawScrollArrows(e.Graphics, vertical, false);
                DrawScrollArrows(e.Graphics, horizontal, true);
            }
        }

        /// <summary>Рисует ползунок в фактической области, не рассчитывая диапазон повторно.</summary>
        /// <param name="graphics">Контекст отрисовки накладки.</param>
        /// <param name="state">Геометрия и состояние, полученные от Windows.</param>
        /// <param name="horizontalAxis">Направление прокрутки.</param>
        private void DrawScroll(Graphics graphics, ScrollSnapshot state, bool horizontalAxis)
        {
            if (state.Track.IsEmpty || state.End <= state.Start) return;
            Rectangle track = state.Track;
            int thickness = Math.Min(7, horizontalAxis ? track.Height : track.Width);
            int extent = horizontalAxis ? track.Width : track.Height;
            int start, length;
            GetVisibleThumb(state, extent, out start, out length);
            Rectangle thumb = horizontalAxis
                ? new Rectangle(track.Left + start, track.Top + (track.Height - thickness) / 2,
                    length, thickness)
                : new Rectangle(track.Left + (track.Width - thickness) / 2, track.Top + start,
                    thickness, length);
            if (thumb.Width < 2 || thumb.Height < 2) return;
            using (GraphicsPath path = ThemeVisuals.InputPath(thumb))
            using (var brush = new SolidBrush(state.Unavailable ? ThemeManager.PaletteFor(this).ButtonDisabled : ThemeManager.PaletteFor(this).ButtonHover))
                graphics.FillPath(brush, path);
        }

        /// <summary>Обозначает уже существующие нативные зоны пошаговой прокрутки.</summary>
        /// <param name="graphics">Контекст накладки.</param>
        /// <param name="state">Геометрия исходной полосы.</param>
        /// <param name="horizontalAxis">Направление прокрутки.</param>
        private void DrawScrollArrows(Graphics graphics, ScrollSnapshot state, bool horizontalAxis)
        {
            Rectangle track = state.Track;
            int line = Math.Min((horizontalAxis ? track.Width : track.Height) / 2, Math.Max(0, state.LineButton));
            if (line == 0) return;
            Color color = state.Unavailable ? ThemeManager.PaletteFor(this).Grid : ThemeManager.PaletteFor(this).MutedText;
            Rectangle first = horizontalAxis ? new Rectangle(track.Left, track.Top, line, track.Height) :
                new Rectangle(track.Left, track.Top, track.Width, line);
            Rectangle last = horizontalAxis ? new Rectangle(track.Right - line, track.Top, line, track.Height) :
                new Rectangle(track.Left, track.Bottom - line, track.Width, line);
            ThemeVisuals.DrawScrollArrow(graphics, first, horizontalAxis, -1, color);
            ThemeVisuals.DrawScrollArrow(graphics, last, horizontalAxis, 1, color);
        }

        /// <summary>Определяет общую видимую и интерактивную длину ползунка в пределах нативной дорожки.</summary>
        /// <param name="state">Фактические границы ползунка и системных кнопок.</param>
        /// <param name="extent">Полный размер полосы вдоль оси.</param>
        /// <param name="start">Начало видимого ползунка.</param>
        /// <param name="length">Длина видимого ползунка.</param>
        private static void GetVisibleThumb(ScrollSnapshot state, int extent, out int start, out int length)
        {
            start = state.Start;
            length = state.End - state.Start;
            int edge = Math.Max(0, state.LineButton);
            int available = extent - 2 * edge;
            if (!state.CanMap || available <= length || start < edge || state.End > extent - edge) return;
            int nativeTravel = available - length;
            int newLength = Math.Max(length, Math.Min(MinimumThumbLength, available - Math.Min(4, nativeTravel)));
            if (newLength == length) return;
            double fraction = (double)(start - edge) / nativeTravel;
            start = edge + (int)Math.Round(fraction * (available - newLength));
            length = newLength;
        }

        /// <summary>Определяет область захвата, только если видимый ползунок действительно расширен.</summary>
        /// <param name="state">Нативный снимок полосы.</param>
        /// <param name="axis">Ось полосы.</param>
        /// <returns>Область захвата или пустой прямоугольник для нативного управления.</returns>
        private static Rectangle ExpandedThumb(ScrollSnapshot state, DragAxis axis)
        {
            bool h = axis == DragAxis.Horizontal;
            Rectangle track = state.Track;
            int start, length;
            GetVisibleThumb(state, h ? track.Width : track.Height, out start, out length);
            if (length <= state.End - state.Start) return Rectangle.Empty;
            return h ? new Rectangle(track.Left + start, track.Top, length, track.Height) :
                new Rectangle(track.Left, track.Top + start, track.Width, length);
        }

        /// <summary>Находит ось расширенного ползунка под указателем.</summary>
        /// <param name="point">Координаты указателя внутри накладки.</param>
        private DragAxis HitThumb(Point point)
        {
            if (ExpandedThumb(vertical, DragAxis.Vertical).Contains(point)) return DragAxis.Vertical;
            if (ExpandedThumb(horizontal, DragAxis.Horizontal).Contains(point)) return DragAxis.Horizontal;
            return DragAxis.None;
        }

        /// <summary>Перехватывает только расширенную область, оставляя остальной ввод нативному окну.</summary>
        /// <param name="m">Сообщение Win32.</param>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmNcHitTest)
            {
                long packed = m.LParam.ToInt64();
                Point point = PointToClient(new Point(unchecked((short)packed), unchecked((short)(packed >> 16))));
                m.Result = HitThumb(point) == DragAxis.None ? HitTransparent : new IntPtr(1);
                return;
            }
            if ((m.Msg == WmMouseWheel || m.Msg == WmMouseHWheel) && source != null && !source.IsDisposed && source.IsHandleCreated)
            {
                m.Result = SendMessage(source.Handle, m.Msg, m.WParam, m.LParam);
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>Начинает захват визуального бегунка без изменения текста, выбора и фокуса.</summary>
        /// <param name="e">Кнопка и координаты указателя.</param>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !source.Enabled) return;
            DragAxis axis = HitThumb(e.Location);
            if (axis == DragAxis.None) return;
            bool h = axis == DragAxis.Horizontal;
            Rectangle thumb = ExpandedThumb(h ? horizontal : vertical, axis);
            lastDragCoordinate = h ? e.X : e.Y;
            dragOffset = lastDragCoordinate - (h ? thumb.Left : thumb.Top);
            dragAxis = axis;
            Capture = true;
        }

        /// <summary>Передаёт фактическую позицию исходному контролу при движении расширенного бегунка.</summary>
        /// <param name="e">Текущее положение указателя.</param>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragAxis == DragAxis.None || !Capture) return;
            if (!source.IsHandleCreated || source.IsDisposed || !source.Enabled) { EndDrag(); return; }
            bool h = dragAxis == DragAxis.Horizontal;
            int coordinate = h ? e.X : e.Y;
            if (coordinate == lastDragCoordinate) return;
            lastDragCoordinate = coordinate;
            ScrollSnapshot state = h ? horizontal : vertical;
            int extent = h ? state.Track.Width : state.Track.Height;
            int start, length;
            GetVisibleThumb(state, extent, out start, out length);
            int edge = Math.Max(0, state.LineButton), travel = extent - 2 * edge - length;
            if (!state.CanMap || travel <= 0) { EndDrag(); return; }
            int offset = coordinate - (h ? state.Track.Left : state.Track.Top) - dragOffset - edge;
            double fraction = (double)Math.Max(0, Math.Min(travel, offset)) / travel;
            int position = state.Minimum + (int)Math.Round(fraction * (state.Maximum - state.Minimum));
            if (position == state.Position) return;
            int request = unchecked((position << 16) | SbThumbPosition);
            SendMessage(source.Handle, h ? WmHScroll : WmVScroll, new IntPtr(request), IntPtr.Zero);
            Synchronize();
        }

        /// <summary>Завершает пользовательское перетаскивание и освобождает захват.</summary>
        /// <param name="e">Данные освобождённой кнопки мыши.</param>
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) EndDrag();
            base.OnMouseUp(e);
        }

        /// <summary>Прекращает захват при его внешней потере.</summary>
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) EndDrag();
        }

        /// <summary>Сбрасывает состояние накладки и передаёт штатное завершение прокрутки.</summary>
        private void EndDrag()
        {
            DragAxis axis = dragAxis;
            if (axis == DragAxis.None) return;
            dragAxis = DragAxis.None;
            if (Capture) Capture = false;
            if (source.IsDisposed || !source.IsHandleCreated) return;
            SendMessage(source.Handle, axis == DragAxis.Horizontal ? WmHScroll : WmVScroll,
                new IntPtr(SbEndScroll), IntPtr.Zero);
        }

        /// <summary>Освобождает подписки и наблюдатель HWND при закрытии поля или рамки.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                dragAxis = DragAxis.None;
                if (Capture) Capture = false;
                Application.Idle -= SourceChanged;
                ThemeManager.Changed -= ThemeChanged;
                source.HandleCreated -= SourceHandleCreated;
                source.HandleDestroyed -= SourceHandleDestroyed;
                source.LocationChanged -= SourceChanged;
                source.SizeChanged -= SourceChanged;
                source.VisibleChanged -= SourceChanged;
                source.EnabledChanged -= SourceChanged;
                source.TextChanged -= SourceChanged;
                source.ParentChanged -= SourceParentChanged;
                source.Disposed -= SourceDisposed;
                if (messages.Handle != IntPtr.Zero) messages.ReleaseHandle();
            }
            base.Dispose(disposing);
        }

        /// <summary>Отображаемое состояние одной полосы; пустая область означает отсутствие полосы.</summary>
        private struct ScrollSnapshot : IEquatable<ScrollSnapshot>
        {
            /// <summary>Локальные границы всей полосы.</summary>
            internal Rectangle Track;
            /// <summary>Положение начала и конца ползунка вдоль полосы.</summary>
            internal int Start, End;
            /// <summary>Длина нативной кнопки с каждого конца полосы.</summary>
            internal int LineButton;
            /// <summary>Нативный диапазон и позиция для поддерживаемого расширенного бегунка.</summary>
            internal int Minimum, Maximum, Position;
            /// <summary>Разрешает отображение и захват расширенной геометрии.</summary>
            internal bool CanMap;
            /// <summary>Признак недоступности ползунка.</summary>
            internal bool Unavailable;
            /// <summary>Сравнивает все параметры отрисовки.</summary>
            public bool Equals(ScrollSnapshot other)
            {
                return Track == other.Track && Start == other.Start && End == other.End &&
                    LineButton == other.LineButton && Unavailable == other.Unavailable &&
                    CanMap == other.CanMap && Minimum == other.Minimum && Maximum == other.Maximum && Position == other.Position;
            }
        }

        /// <summary>Обновляет снимок после обработки штатных сообщений, не заменяя их.</summary>
        private sealed class ScrollMessages : NativeWindow
        {
            /// <summary>Декоратор, которому передаются уведомления о смене положения.</summary>
            private readonly StyledTextScrollOverlay owner;
            /// <summary>Системные сообщения прокрутки и изменения положения клавиатурой.</summary>
            private const int WmHScroll = 0x0114, WmVScroll = 0x0115, WmMouseWheel = 0x020A,
                WmMouseHWheel = 0x020E, WmKeyDown = 0x0100, WmChar = 0x0102;
            /// <summary>Системные сообщения обновления клиентской и неклиентской областей.</summary>
            private const int WmPaint = 0x000F, WmNcPaint = 0x0085;
            /// <summary>Создаёт наблюдатель без собственной логики прокрутки.</summary>
            internal ScrollMessages(StyledTextScrollOverlay owner) { this.owner = owner; }
            /// <summary>Сохраняет обработку сообщения Windows и обновляет геометрию полос.</summary>
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                switch (m.Msg)
                {
                    case WmHScroll: case WmVScroll: case WmMouseWheel: case WmMouseHWheel:
                    case WmKeyDown: case WmChar: case WmPaint: case WmNcPaint:
                        owner.Synchronize();
                        break;
                }
            }
        }

        /// <summary>Прямоугольник Win32 в экранных координатах.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            /// <summary>Экранные координаты сторон прямоугольника.</summary>
            internal int Left, Top, Right, Bottom;
        }
        /// <summary>Нативная структура SCROLLBARINFO с шестью DWORD состояний.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct ScrollBarInfo
        {
            /// <summary>Размер нативной структуры в байтах.</summary>
            internal uint Size;
            /// <summary>Экранная область полосы.</summary>
            internal NativeRect Bounds;
            /// <summary>Размер системной кнопки, границы ползунка и зарезервированное поле.</summary>
            internal int LineButton, ThumbTop, ThumbBottom, Reserved;
            /// <summary>Состояния полосы, кнопок, областей страниц и ползунка.</summary>
            internal uint BarState, StartState, BeforeState, ThumbState, AfterState, EndState;
        }
        /// <summary>Параметры стандартной полосы прокрутки SCROLLINFO.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeScrollInfo
        {
            /// <summary>Размер структуры и маска запрашиваемых полей.</summary>
            internal uint Size, Mask;
            /// <summary>Нативный диапазон прокрутки.</summary>
            internal int Minimum, Maximum;
            /// <summary>Размер видимой страницы в нативных единицах.</summary>
            internal uint Page;
            /// <summary>Положение ползунка и его временная позиция.</summary>
            internal int Position, TrackPosition;
        }
        /// <summary>Получает диапазон и позицию существующей штатной полосы.</summary>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref NativeScrollInfo info);
        /// <summary>Передаёт стандартное сообщение прокрутки исходному полю.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        /// <summary>Получает текущую экранную геометрию системного скроллбара.</summary>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetScrollBarInfo(IntPtr hwnd, int objectId, ref ScrollBarInfo info);
    }
}
