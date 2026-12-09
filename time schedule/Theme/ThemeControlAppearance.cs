using System;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using System.Windows.Forms.Design.Behavior;

namespace time_schedule
{
    /// <summary>Цветовая роль кнопки в общей палитре без изменения её геометрии.</summary>
    public enum ButtonColorRole
    {
        /// <summary>Сохраняет существующую цветовую роль типа кнопки.</summary>
        Default,
        /// <summary>Использует обычный цвет кнопки.</summary>
        Normal,
        /// <summary>Использует акцентный цвет текущей темы.</summary>
        Accent
    }

    /// <summary>Задаёт дополнительные параметры внешнего вида стандартных контролов в Designer.</summary>
    [ProvideProperty("ButtonColorRole", typeof(Button))]
    [ProvideProperty("DatePickerVisualHeight", typeof(DateTimePicker))]
    public sealed class ThemeControlAppearance : Component, IExtenderProvider
    {
        /// <summary>Хранит явно выбранные цветовые роли без удержания закрытых форм.</summary>
        private static readonly ConditionalWeakTable<Button, ButtonRoleValue> buttonRoles =
            new ConditionalWeakTable<Button, ButtonRoleValue>();
        /// <summary>Хранит заданную высоту независимо от момента создания визуальной поверхности даты.</summary>
        private static readonly ConditionalWeakTable<DateTimePicker, DateHeightValue> dateHeights =
            new ConditionalWeakTable<DateTimePicker, DateHeightValue>();

        /// <summary>Предварительный просмотр принадлежит одному экземпляру компонента в Designer.</summary>
        private DatePickerDesignPreview datePreview;

        /// <summary>Настройка цветовой роли конкретной кнопки.</summary>
        private sealed class ButtonRoleValue
        {
            /// <summary>Явно выбранная роль в палитре.</summary>
            internal ButtonColorRole Role;
        }

        /// <summary>Настройка высоты конкретного поля даты.</summary>
        private sealed class DateHeightValue
        {
            /// <summary>Желаемая визуальная высота в пикселях.</summary>
            internal int Height;
        }

        /// <summary>Создаёт компонент для добавления из Toolbox.</summary>
        public ThemeControlAppearance() { }

        /// <summary>Регистрирует компонент в контейнере формы.</summary>
        /// <param name="container">Контейнер компонентов Designer.</param>
        public ThemeControlAppearance(IContainer container) { container.Add(this); }

        /// <summary>Предоставляет параметры кнопкам и полям даты.</summary>
        /// <param name="extendee">Объект, редактируемый в Designer.</param>
        /// <returns>Признак поддерживаемого типа.</returns>
        public bool CanExtend(object extendee) { return extendee is Button || extendee is DateTimePicker; }

        /// <summary>Возвращает явно выбранную цветовую роль.</summary>
        /// <param name="button">Исходная кнопка.</param>
        [Category("Appearance"), DefaultValue(ButtonColorRole.Default)]
        [Description("Цветовая роль кнопки TimeSchedule при исполнении.")]
        public ButtonColorRole GetButtonColorRole(Button button)
        {
            return buttonRoles.TryGetValue(button, out ButtonRoleValue value) ? value.Role : ButtonColorRole.Default;
        }

        /// <summary>Задаёт цветовую роль без изменения геометрии и событий кнопки.</summary>
        /// <param name="button">Исходная кнопка.</param>
        /// <param name="value">Выбранная роль в палитре.</param>
        public void SetButtonColorRole(Button button, ButtonColorRole value)
        {
            if (value == ButtonColorRole.Default) buttonRoles.Remove(button);
            else buttonRoles.GetValue(button, key => new ButtonRoleValue()).Role = value;
            if (button.IsHandleCreated && !button.IsDisposed && ThemeBasicControls.IsPilot(button))
            {
                ThemeBasicControls.Apply(button, ThemeManager.PaletteFor(button));
                button.Invalidate();
            }
        }

        /// <summary>Определяет акцент с приоритетом явной роли и сохранением прежних признаков кнопок.</summary>
        /// <param name="button">Кнопка либо переключатель, оформляемый общим рендерером.</param>
        internal static bool IsAccentButton(ButtonBase button)
        {
            if (button is Button actual && buttonRoles.TryGetValue(actual, out ButtonRoleValue value))
                return value.Role == ButtonColorRole.Accent;
            return button is StyledButton styled && styled.IsAccent ||
                button is ButtonForShedule legacy && legacy.ThemeAccent;
        }

        /// <summary>Возвращает заданную визуальную высоту или ноль для прежнего поведения.</summary>
        /// <param name="picker">Исходное поле даты.</param>
        [Category("Appearance"), DefaultValue(0)]
        [Description("Визуальная высота поля даты в пикселях. В Designer увеличенная область выделяется контуром. 0 — прежняя высота. Для обычного поля даты с выпадающим календарём.")]
        public int GetDatePickerVisualHeight(DateTimePicker picker) { return GetConfiguredDateHeight(picker); }

        /// <summary>Задаёт высоту видимой поверхности без изменения нативного поля и его событий.</summary>
        /// <param name="picker">Исходное поле даты.</param>
        /// <param name="value">Высота в пикселях или ноль для сброса.</param>
        public void SetDatePickerVisualHeight(DateTimePicker picker, int value)
        {
            int height = Math.Max(0, value);
            bool hadHeight = dateHeights.TryGetValue(picker, out _);
            if (height == 0) dateHeights.Remove(picker);
            else dateHeights.GetValue(picker, key => new DateHeightValue()).Height = height;
            if (picker.IsDisposed) return;
            if (!ThemeApplication.IsStarted && (DesignMode || picker.Site?.DesignMode == true))
            {
                UpdateDatePreview(picker, height);
                return;
            }
            if (!ThemeBasicControls.IsPilot(picker) || picker.ShowCheckBox || picker.ShowUpDown) return;
            if (height > 0 || hadHeight)
                ThemeControlStyler.SetDatePickerVisualHeight(picker, height == 0 ? picker.Height : height);
        }

        /// <summary>Показывает будущую геометрию без создания runtime-оболочек в Designer.</summary>
        /// <param name="picker">Редактируемый контрол даты.</param>
        /// <param name="height">Настроенная высота видимой поверхности.</param>
        private void UpdateDatePreview(DateTimePicker picker, int height)
        {
            if (height == 0 && datePreview == null) return;
            ISite site = picker.Site ?? Site;
            if (site == null) return;
            if (datePreview == null) datePreview = new DatePickerDesignPreview(site);
            datePreview.Update(picker, height);
        }

        /// <summary>Освобождает вспомогательный слой и его подписки при закрытии Designer или удалении компонента.</summary>
        /// <param name="disposing">Освобождаются ли управляемые ресурсы.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && datePreview != null)
            {
                datePreview.Dispose();
                datePreview = null;
            }
            base.Dispose(disposing);
        }

        /// <summary>Получает настройку при создании тематической поверхности даты.</summary>
        /// <param name="picker">Исходное поле даты.</param>
        internal static int GetConfiguredDateHeight(DateTimePicker picker)
        {
            return dateHeights.TryGetValue(picker, out DateHeightValue value) ? value.Height : 0;
        }
    }

    /// <summary>Отображает увеличенную область DateTimePicker в штатном слое Designer без изменения дерева компонентов.</summary>
    internal sealed class DatePickerDesignPreview : IDisposable
    {
        /// <summary>Службы текущего документа Designer.</summary>
        private readonly IServiceProvider services;
        /// <summary>Сайт компонента для служб, доступных через контекст конкретного элемента.</summary>
        private readonly ISite site;
        /// <summary>Хост для восстановления предварительного просмотра после загрузки документа.</summary>
        private readonly IDesignerHost host;
        /// <summary>События изменений и удаления компонентов формы.</summary>
        private readonly IComponentChangeService changes;
        /// <summary>Контролы с явно заданной высотой и их графические обозначения.</summary>
        private readonly Dictionary<DateTimePicker, DateHeightGlyph> fields = new Dictionary<DateTimePicker, DateHeightGlyph>();
        /// <summary>Штатный графический слой текущего документа Designer.</summary>
        private Adorner adorner;
        /// <summary>Служба размещения графических обозначений относительно контролов.</summary>
        private BehaviorService behavior;
        /// <summary>Предотвращает повторное освобождение ресурсов.</summary>
        private bool disposed;
        /// <summary>Предотвращает повторную диагностику отсутствующей службы Designer.</summary>
        private bool missingServiceReported;

        /// <summary>Подключает только службы Designer, не создавая контролов или окон приложения.</summary>
        /// <param name="site">Службы редактируемого документа.</param>
        internal DatePickerDesignPreview(ISite site)
        {
            this.site = site;
            host = site.GetService(typeof(IDesignerHost)) as IDesignerHost;
            services = host != null ? (IServiceProvider)host : site;
            changes = services.GetService(typeof(IComponentChangeService)) as IComponentChangeService;
            if (host != null) host.LoadComplete += LoadComplete;
            if (changes != null)
            {
                changes.ComponentChanged += ComponentChanged;
                changes.ComponentRemoved += ComponentRemoved;
            }
        }

        /// <summary>Обновляет набор полей с явно заданной высотой и перерисовывает границы.</summary>
        /// <param name="picker">Исходный контрол даты.</param>
        /// <param name="height">Заданная визуальная высота или ноль.</param>
        internal void Update(DateTimePicker picker, int height)
        {
            if (disposed) return;
            if (height == 0) { Remove(picker); return; }
            if (!fields.ContainsKey(picker))
            {
                fields.Add(picker, null);
                picker.LocationChanged += GeometryChanged;
                picker.SizeChanged += GeometryChanged;
                picker.ParentChanged += GeometryChanged;
                picker.VisibleChanged += GeometryChanged;
                picker.Disposed += PickerDisposed;
            }
            EnsureAdorner();
            Invalidate();
        }

        /// <summary>Создаёт графический слой при готовности штатного хоста и присоединяет ожидающие поля.</summary>
        private void EnsureAdorner()
        {
            if (disposed || fields.Count == 0 || host != null && host.Loading) return;
            if (adorner == null)
            {
                behavior = services.GetService(typeof(BehaviorService)) as BehaviorService ??
                    site.GetService(typeof(BehaviorService)) as BehaviorService;
                if (behavior == null)
                {
                    if (!missingServiceReported)
                    {
                        Trace.WriteLine("TS-04 date designer: BehaviorService unavailable.");
                        missingServiceReported = true;
                    }
                    return;
                }
                adorner = new Adorner();
                behavior.Adorners.Add(adorner);
            }
            foreach (DateTimePicker picker in new List<DateTimePicker>(fields.Keys))
            {
                if (fields[picker] != null || picker.IsDisposed) continue;
                var glyph = new DateHeightGlyph(behavior, picker);
                fields[picker] = glyph;
                adorner.Glyphs.Add(glyph);
            }
        }

        /// <summary>Восстанавливает обозначения при повторном открытии и десериализации формы.</summary>
        private void LoadComplete(object sender, EventArgs e) { EnsureAdorner(); Invalidate(); }

        /// <summary>Обновляет графический слой при перемещении, изменении шрифта и иных свойств компонентов.</summary>
        private void ComponentChanged(object sender, ComponentChangedEventArgs e) { EnsureAdorner(); Invalidate(); }

        /// <summary>Убирает обозначение удалённого поля.</summary>
        private void ComponentRemoved(object sender, ComponentEventArgs e)
        {
            if (e.Component is DateTimePicker picker) Remove(picker);
        }

        /// <summary>Обновляет границы при перемещении или изменении размеров контрола.</summary>
        private void GeometryChanged(object sender, EventArgs e) { Invalidate(); }

        /// <summary>Убирает обозначение при завершении жизненного цикла поля.</summary>
        private void PickerDisposed(object sender, EventArgs e) { Remove((DateTimePicker)sender); }

        /// <summary>Снимает подписки одного поля, не трогая его штатные события и свойства.</summary>
        /// <param name="picker">Поле, исключаемое из предварительного просмотра.</param>
        private void Remove(DateTimePicker picker)
        {
            if (!fields.TryGetValue(picker, out DateHeightGlyph glyph)) return;
            fields.Remove(picker);
            picker.LocationChanged -= GeometryChanged;
            picker.SizeChanged -= GeometryChanged;
            picker.ParentChanged -= GeometryChanged;
            picker.VisibleChanged -= GeometryChanged;
            picker.Disposed -= PickerDisposed;
            if (adorner != null && glyph != null) adorner.Glyphs.Remove(glyph);
            Invalidate();
        }

        /// <summary>Перерисовывает графический слой, не вмешиваясь в выбор контролов или изменение формы.</summary>
        private void Invalidate()
        {
            if (disposed || adorner == null || behavior == null) return;
            try
            {
                if (behavior.Adorners.Contains(adorner)) adorner.Invalidate();
            }
            catch (ObjectDisposedException ex)
            {
                Trace.WriteLine("TS-04 date designer shutdown: " + ex.Message);
            }
        }

        /// <summary>Удаляет все временные обозначения и освобождает подписки документа Designer.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (host != null) host.LoadComplete -= LoadComplete;
            if (changes != null)
            {
                changes.ComponentChanged -= ComponentChanged;
                changes.ComponentRemoved -= ComponentRemoved;
            }
            foreach (DateTimePicker picker in new List<DateTimePicker>(fields.Keys)) Remove(picker);
            try
            {
                if (adorner != null && behavior != null && behavior.Adorners.Contains(adorner))
                {
                    behavior.Adorners.Remove(adorner);
                    behavior.Invalidate();
                }
            }
            catch (ObjectDisposedException ex)
            {
                Trace.WriteLine("TS-04 date designer shutdown: " + ex.Message);
            }
            finally
            {
                adorner = null;
                behavior = null;
            }
        }

        /// <summary>Неинтерактивный контур будущей поверхности даты, не участвующий в сериализации формы.</summary>
        private sealed class DateHeightGlyph : Glyph
        {
            /// <summary>Преобразует координаты штатного поля в координаты графического слоя Designer.</summary>
            private readonly BehaviorService behavior;
            /// <summary>Контрол, для которого рассчитывается предварительная геометрия.</summary>
            private readonly DateTimePicker picker;

            /// <summary>Создаёт обозначение, не перехватывающее мышь и штатные команды Designer.</summary>
            /// <param name="behavior">Служба графического слоя.</param>
            /// <param name="picker">Редактируемое поле.</param>
            internal DateHeightGlyph(BehaviorService behavior, DateTimePicker picker) : base(null)
            {
                this.behavior = behavior;
                this.picker = picker;
            }

            /// <summary>Возвращает нативные границы в координатах графического слоя.</summary>
            private Rectangle NativeBounds
            {
                get
                {
                    if (picker.IsDisposed || picker.Parent == null || !picker.IsHandleCreated ||
                        !picker.Visible || picker.ShowCheckBox || picker.ShowUpDown) return Rectangle.Empty;
                    return new Rectangle(behavior.ControlToAdornerWindow(picker), picker.Size);
                }
            }

            /// <summary>Возвращает полные будущие границы с учётом заданной высоты.</summary>
            public override Rectangle Bounds
            {
                get
                {
                    Rectangle native = NativeBounds;
                    int height = ThemeControlAppearance.GetConfiguredDateHeight(picker);
                    return native.IsEmpty || height <= native.Height ? Rectangle.Empty :
                        StyledDatePickerSkin.CalculateVisualBounds(native, height);
                }
            }

            /// <summary>Оставляет обработку мыши штатным элементам и маркерам выбора Designer.</summary>
            /// <param name="p">Позиция указателя в графическом слое.</param>
            public override Cursor GetHitTest(Point p) { return null; }

            /// <summary>Показывает добавленную область сверху и снизу, не закрывая содержимое штатного поля.</summary>
            /// <param name="pe">Графический контекст слоя Designer.</param>
            public override void Paint(PaintEventArgs pe)
            {
                Rectangle native = NativeBounds;
                Rectangle outer = Bounds;
                if (native.IsEmpty || outer.Width < 2 || outer.Height < 2) return;
                using (var brush = new SolidBrush(Color.FromArgb(54, SystemColors.Highlight)))
                using (var pen = new Pen(SystemColors.Highlight) { DashStyle = DashStyle.Dash })
                {
                    pe.Graphics.FillRectangle(brush, Rectangle.FromLTRB(outer.Left, outer.Top, outer.Right, native.Top));
                    pe.Graphics.FillRectangle(brush, Rectangle.FromLTRB(outer.Left, native.Bottom, outer.Right, outer.Bottom));
                    pe.Graphics.DrawRectangle(pen, outer.X, outer.Y, outer.Width - 1, outer.Height - 1);
                }
            }
        }
    }
}
