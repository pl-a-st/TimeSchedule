using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>
    /// Тематический разделитель с собственной геометрией либо с привязкой
    /// к контролу или контейнеру в той же рабочей области.
    /// </summary>
    [ToolboxItem(true)]
    public sealed class StyledSeparator : Control
    {
        /// <summary>Контрол, определяющий горизонтальные границы и верхнюю координату привязки.</summary>
        private Control targetControl;
        /// <summary>Расстояние от верхней границы цели до верхней границы линии.</summary>
        private int targetOffset;
        /// <summary>Отступ от каждого горизонтального края цели.</summary>
        private int targetInset;
        /// <summary>Цель и её предки, перемещения которых влияют на геометрию линии.</summary>
        private readonly List<Control> trackedControls = new List<Control>();
        /// <summary>Защита от повторного перерасчёта при изменении собственных границ.</summary>
        private bool synchronizing;
        /// <summary>Признак подписки на общую палитру при наличии рабочего HWND.</summary>
        private bool themeSubscribed;

        /// <summary>Создаёт разделитель, доступный в Toolbox и не участвующий в табуляции.</summary>
        public StyledSeparator()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        /// <summary>Начальный размер для свободно размещаемого разделителя.</summary>
        protected override Size DefaultSize { get { return new Size(100, 1); } }

        /// <summary>Контрол или группа, положение и ширину которых отслеживает линия.</summary>
        [Category("Layout"), DefaultValue(null)]
        [Description("Контрол или контейнер для привязки линии. Без привязки используются Location и Size.")]
        public Control TargetControl
        {
            get { return targetControl; }
            set
            {
                if (ReferenceEquals(value, this) || ReferenceEquals(targetControl, value)) return;
                targetControl = value;
                RebindGeometry();
            }
        }

        /// <summary>Вертикальный отступ линии вверх от целевого контрола в пикселях.</summary>
        [Category("Layout"), DefaultValue(0)]
        [Description("Расстояние от верхней границы цели до верхней границы линии.")]
        public int TargetOffset
        {
            get { return targetOffset; }
            set { targetOffset = value; UpdateGeometry(); }
        }

        /// <summary>Симметричный горизонтальный отступ линии от краёв целевого контрола.</summary>
        [Category("Layout"), DefaultValue(0)]
        [Description("Отступ линии от левого и правого края цели; может быть отрицательным.")]
        public int TargetInset
        {
            get { return targetInset; }
            set { targetInset = value; UpdateGeometry(); }
        }

        /// <summary>Переподключает цель после переноса разделителя в другой контейнер.</summary>
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            RebindGeometry();
        }

        /// <summary>Пересчитывает подписки при переносе цели или её контейнера.</summary>
        private void RebindGeometry()
        {
            if (trackedControls == null || IsDisposed || Disposing) return;
            UnbindGeometry();
            for (Control control = targetControl; control != null && control != Parent; control = control.Parent)
            {
                if (control == this || control.IsDisposed) break;
                trackedControls.Add(control);
                control.LocationChanged += TargetGeometryChanged;
                control.SizeChanged += TargetGeometryChanged;
                control.VisibleChanged += TargetGeometryChanged;
                control.ParentChanged += TargetParentChanged;
                control.Disposed += TargetDisposed;
            }
            UpdateGeometry();
        }

        /// <summary>Освобождает подписки предыдущей цепочки контейнеров.</summary>
        private void UnbindGeometry()
        {
            foreach (Control control in trackedControls)
            {
                control.LocationChanged -= TargetGeometryChanged;
                control.SizeChanged -= TargetGeometryChanged;
                control.VisibleChanged -= TargetGeometryChanged;
                control.ParentChanged -= TargetParentChanged;
                control.Disposed -= TargetDisposed;
            }
            trackedControls.Clear();
        }

        /// <summary>Обновляет положение линии при изменении наблюдаемой геометрии.</summary>
        private void TargetGeometryChanged(object sender, EventArgs e) { UpdateGeometry(); }

        /// <summary>Перестраивает наблюдаемую цепочку после смены родителя.</summary>
        private void TargetParentChanged(object sender, EventArgs e) { RebindGeometry(); }

        /// <summary>Прекращает наблюдение за уничтоженной целью или её контейнером.</summary>
        private void TargetDisposed(object sender, EventArgs e)
        {
            targetControl = null;
            UnbindGeometry();
            if (!Disposing && !IsDisposed) Visible = false;
        }

        /// <summary>
        /// Определяет границы цели в координатах родителя линии без требования
        /// созданного HWND; одинаково работает в Designer и при исполнении.
        /// </summary>
        private void UpdateGeometry()
        {
            if (synchronizing || IsDisposed || Disposing || Parent == null ||
                targetControl == null || targetControl.IsDisposed) return;
            Point origin = Point.Empty;
            Control control = targetControl;
            while (control != null && control != Parent)
            {
                if (control == this) return;
                origin.Offset(control.Left, control.Top);
                control = control.Parent;
            }
            if (control != Parent) return;

            synchronizing = true;
            try
            {
                Rectangle bounds = new Rectangle(origin.X + targetInset, origin.Y - targetOffset,
                    Math.Max(0, targetControl.Width - 2 * targetInset), Height);
                if (Bounds != bounds) Bounds = bounds;
                if (ThemeApplication.IsStarted && Parent.Visible && Visible != targetControl.Visible)
                    Visible = targetControl.Visible;
            }
            finally { synchronizing = false; }
        }

        /// <summary>Подключает уведомления темы только в рабочем приложении.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (ThemeApplication.IsStarted && !themeSubscribed)
            {
                ThemeManager.Changed += ThemeChanged;
                themeSubscribed = true;
            }
            UpdateGeometry();
        }

        /// <summary>Освобождает подписку при уничтожении или пересоздании HWND.</summary>
        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnsubscribeTheme();
            base.OnHandleDestroyed(e);
        }

        /// <summary>Перерисовывает линию при смене общей палитры без изменения геометрии.</summary>
        private void ThemeChanged(object sender, EventArgs e) { Invalidate(); }

        /// <summary>Отключает уведомления темы при завершении жизненного цикла HWND.</summary>
        private void UnsubscribeTheme()
        {
            if (!themeSubscribed) return;
            ThemeManager.Changed -= ThemeChanged;
            themeSubscribed = false;
        }

        /// <summary>
        /// Рисует разделитель цветом темы в приложении
        /// и контрастным цветом в Designer.
        /// </summary>
        /// <param name="e">Контекст отрисовки разделителя.</param>
        protected override void OnPaint(PaintEventArgs e)
        {
            Color background = Parent == null ? BackColor : Parent.BackColor;
            Color lineColor = ThemeApplication.IsStarted
                ? ThemeManager.PaletteFor(this).Grid
                : (background.GetBrightness() >= 0.5f ? Color.Black : Color.White);

            using (var brush = new SolidBrush(lineColor))
                e.Graphics.FillRectangle(brush, ClientRectangle);

            base.OnPaint(e);
        }

        /// <summary>Освобождает наблюдение за геометрией и темой до уничтожения контрола.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnsubscribeTheme();
                UnbindGeometry();
                targetControl = null;
            }
            base.Dispose(disposing);
        }
    }
}
