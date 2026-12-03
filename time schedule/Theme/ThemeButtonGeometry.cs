using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Геометрия кнопки; значение по умолчанию сохраняет существующий стиль её типа.</summary>
    public enum ButtonGeometry
    {
        /// <summary>Оставить геометрию, предусмотренную существующим типом кнопки.</summary>
        Default,
        /// <summary>Прямоугольная кнопка без скругления.</summary>
        Square,
        /// <summary>Командная кнопка с утверждённым радиусом.</summary>
        Rounded
    }

    /// <summary>Добавляет свойство геометрии обычным кнопкам через стандартный механизм Designer.</summary>
    [ProvideProperty("ButtonGeometry", typeof(Button))]
    public sealed class ThemeButtonGeometry : Component, IExtenderProvider
    {
        /// <summary>Хранит явно заданную геометрию, не занимая Tag и не удерживая закрытые формы.</summary>
        private static readonly ConditionalWeakTable<Button, GeometryValue> values = new ConditionalWeakTable<Button, GeometryValue>();
        /// <summary>Значение расширяемого свойства.</summary>
        private sealed class GeometryValue
        {
            /// <summary>Выбранная геометрия.</summary>
            internal ButtonGeometry Geometry;
        }
        /// <summary>Создаёт компонент, доступный в Toolbox.</summary>
        public ThemeButtonGeometry() { }
        /// <summary>Регистрирует компонент в штатном контейнере формы.</summary>
        /// <param name="container">Контейнер компонентов Designer.</param>
        public ThemeButtonGeometry(IContainer container) { container.Add(this); }
        /// <summary>Предоставляет свойство только кнопкам.</summary>
        /// <param name="extendee">Объект, редактируемый в Designer.</param>
        /// <returns>Доступно ли свойство геометрии.</returns>
        public bool CanExtend(object extendee) { return extendee is Button; }
        /// <summary>Возвращает явно заданную геометрию кнопки.</summary>
        /// <param name="button">Исходная кнопка.</param>
        [Category("Appearance"), DefaultValue(ButtonGeometry.Default), Description("Геометрия кнопки TimeSchedule при исполнении.")]
        public ButtonGeometry GetButtonGeometry(Button button) { return GetGeometry(button); }
        /// <summary>Задаёт геометрию без изменения размеров, событий и свойств WinForms.</summary>
        /// <param name="button">Исходная кнопка.</param>
        /// <param name="value">Выбранная геометрия.</param>
        public void SetButtonGeometry(Button button, ButtonGeometry value)
        {
            if (value == ButtonGeometry.Default) values.Remove(button);
            else values.GetValue(button, key => new GeometryValue()).Geometry = value;
            if (ThemeBasicControls.IsPilot(button)) button.Invalidate();
        }
        /// <summary>Читает расширяемое свойство для общего рендерера.</summary>
        /// <param name="button">Исходная кнопка.</param>
        internal static ButtonGeometry GetGeometry(Button button)
        {
            return values.TryGetValue(button, out GeometryValue value) ? value.Geometry : ButtonGeometry.Default;
        }
    }
}
