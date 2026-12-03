using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Отдельная нативная поверхность полосы: не входит в Controls, не участвует в Layout и пропускает ввод владельцу.</summary>
    internal sealed class ThemeScrollSurface : NativeWindow, IDisposable
    {
        /// <summary>Последний законченный кадр полосы.</summary>
        private Bitmap frame;
        /// <summary>Нативный родитель поверхности.</summary>
        private IntPtr parent;
        /// <summary>Последние координаты относительно родителя.</summary>
        private Rectangle bounds;
        /// <summary>Состояние, для которого построен текущий кадр.</summary>
        private object frameState;
        /// <summary>Признак сбоя рисования; предотвращает повторное появление пустого слоя.</summary>
        private bool paintFailed;
        /// <summary>Проверяет наличие актуального кадра без выделения Bitmap.</summary>
        /// <param name="owner">Текущий исходный HWND.</param>
        /// <param name="state">Снимок геометрии, палитры и состояния.</param>
        internal bool HasFrame(IntPtr owner, object state)
        {
            return Handle != IntPtr.Zero && parent == GetParent(owner) && frame != null && Equals(frameState, state);
        }
        /// <summary>Стиль дочернего окна с отсечением соседних HWND.</summary>
        private const int ChildStyle = 0x40000000 | 0x04000000;
        /// <summary>Не активировать декоративное окно при взаимодействии мышью.</summary>
        private const int NoActivate = 0x08000000;
        /// <summary>Сообщения отрисовки и прозрачного hit-test.</summary>
        private enum SurfaceMessage { Paint = 0x000F, EraseBackground = 0x0014, MouseActivate = 0x0021, HitTest = 0x0084 }
        /// <summary>Размещает готовый кадр непосредственно над владельцем, но ниже остальных перекрывающих окон.</summary>
        /// <param name="owner">HWND исходного контрола.</param>
        /// <param name="screen">Экранные границы нативной полосы.</param>
        /// <param name="image">Новый кадр или null для актуального существующего кадра.</param>
        /// <param name="state">Состояние, использованное при отрисовке.</param>
        /// <param name="siblings">Другие поверхности того же контрола.</param>
        internal void ShowFrame(IntPtr owner, Rectangle screen, Bitmap image, object state, params ThemeScrollSurface[] siblings)
        {
            if (paintFailed) throw new InvalidOperationException("Не удалось отрисовать декоративную поверхность прокрутки.");
            IntPtr targetParent = GetParent(owner);
            if (targetParent == IntPtr.Zero) throw new InvalidOperationException("У полосы нет родительского HWND.");
            if (parent != targetParent || Handle == IntPtr.Zero)
            {
                Clear();
                CreateHandle(new CreateParams { ClassName = "STATIC", Style = ChildStyle, ExStyle = NoActivate,
                    Parent = targetParent, Width = screen.Width, Height = screen.Height });
                parent = targetParent;
            }
            Point location = screen.Location;
            if (!ScreenToClient(parent, ref location)) throw new Win32Exception(Marshal.GetLastWin32Error());
            Rectangle target = new Rectangle(location, screen.Size);
            IntPtr previous = GetWindow(owner, 3);
            while (previous != IntPtr.Zero && (previous == Handle || IsSibling(previous, siblings)))
                previous = GetWindow(previous, 3);
            IntPtr actualPrevious = GetWindow(Handle, 3);
            while (actualPrevious != IntPtr.Zero && IsSibling(actualPrevious, siblings))
                actualPrevious = GetWindow(actualPrevious, 3);
            bool correctOrder = actualPrevious == previous;
            if (bounds != target || !IsWindowVisible(Handle) || !correctOrder)
            {
                if (!SetWindowPos(Handle, previous, target.X, target.Y, target.Width, target.Height, 0x0010 | 0x0040))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                bounds = target;
            }
            if (image != null)
            {
                Bitmap old = frame;
                frame = image;
                frameState = state;
                old?.Dispose();
                InvalidateRect(Handle, IntPtr.Zero, false);
                UpdateWindow(Handle);
            }
        }
        /// <summary>Проверяет принадлежность окна группе декоративных поверхностей владельца.</summary>
        /// <param name="hwnd">Проверяемый дескриптор.</param>
        /// <param name="siblings">Другие поверхности владельца.</param>
        private static bool IsSibling(IntPtr hwnd, ThemeScrollSurface[] siblings)
        {
            foreach (ThemeScrollSurface sibling in siblings)
                if (sibling != null && sibling.Handle == hwnd) return true;
            return false;
        }

        /// <summary>Убирает поверхность и освобождает кадр при исчезновении полосы или HWND.</summary>
        internal void Clear()
        {
            if (Handle != IntPtr.Zero) DestroyHandle();
            parent = IntPtr.Zero;
            bounds = Rectangle.Empty;
            frame?.Dispose();
            frame = null;
            frameState = null;
        }
        /// <summary>Освобождает нативное окно и графический ресурс.</summary>
        public void Dispose() { Clear(); }
        /// <summary>Пропускает hit-test исходному контролу; рисует только собственный законченный кадр.</summary>
        /// <param name="m">Сообщение Windows.</param>
        protected override void WndProc(ref Message m)
        {
            switch ((SurfaceMessage)m.Msg)
            {
                case SurfaceMessage.HitTest: m.Result = new IntPtr(-1); return;
                case SurfaceMessage.MouseActivate: m.Result = new IntPtr(3); return;
                case SurfaceMessage.EraseBackground: m.Result = new IntPtr(1); return;
                case SurfaceMessage.Paint: PaintFrame(m.HWnd); m.Result = IntPtr.Zero; return;
                default: base.WndProc(ref m); return;
            }
        }
        /// <summary>Выполняет штатный цикл BeginPaint/EndPaint для декоративного HWND.</summary>
        /// <param name="hwnd">Дескриптор поверхности.</param>
        private void PaintFrame(IntPtr hwnd)
        {
            IntPtr dc = BeginPaint(hwnd, out PaintStruct paint);
            if (dc == IntPtr.Zero) return;
            try
            {
                using (Graphics graphics = Graphics.FromHdc(dc))
                {
                    if (frame != null) graphics.DrawImageUnscaled(frame, 0, 0);
                    else graphics.Clear(ThemeManager.Palette.Window);
                }
            }
            catch (Exception ex) when (ex is ExternalException || ex is ArgumentException || ex is InvalidOperationException)
            {
                paintFailed = true;
                System.Diagnostics.Trace.WriteLine("TS-04 scroll surface: " + ex);
            }
            finally { EndPaint(hwnd, ref paint); }
            if (paintFailed) Clear();
        }
        /// <summary>PAINTSTRUCT Win32; BOOL представлен 32-битным полем.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct PaintStruct
        {
            /// <summary>Контекст устройства.</summary>
            internal IntPtr Dc;
            /// <summary>Признак стирания, границы перерисовки и системные флаги.</summary>
            internal int Erase, Left, Top, Right, Bottom, Restore, IncUpdate;
            /// <summary>Зарезервированные 32 байта Windows.</summary>
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] internal byte[] Reserved;
        }
        /// <summary>Определяет родителя нативного окна.</summary>
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
        /// <summary>Читает соседний HWND по Z-порядку.</summary>
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        /// <summary>Преобразует экранные координаты в клиентские.</summary>
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
        /// <summary>Проверяет видимость HWND.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hwnd);
        /// <summary>Размещает поверхность без активации.</summary>
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        /// <summary>Помечает кадр для перерисовки.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, [MarshalAs(UnmanagedType.Bool)] bool erase);
        /// <summary>Выполняет отрисовку помеченной области.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UpdateWindow(IntPtr hwnd);
        /// <summary>Начинает отрисовку клиентской области.</summary>
        [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PaintStruct paint);
        /// <summary>Завершает цикл отрисовки.</summary>
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EndPaint(IntPtr hwnd, ref PaintStruct paint);
    }
}
