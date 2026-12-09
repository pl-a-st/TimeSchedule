using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Разрешает рабочее оформление и хранит выбор последней активированной формы TimeSchedule.</summary>
    internal static class ThemeApplication
    {
        /// <summary>Признак запуска единой системы оформления.</summary>
        private static bool started;
        /// <summary>Поток рабочих форм; отдельный STA окна прогресса не участвует в выборе.</summary>
        private static int windowThreadId;
        /// <summary>Последняя выбранная самостоятельная форма; не удерживает закрытый экземпляр.</summary>
        private static WeakReference<StyledWindowForm> selectedWindow;
        /// <summary>Защищает переход от повторного входа из событий изменения внешнего вида.</summary>
        private static bool selectingWindow;
        /// <summary>Последняя заявка на положительную активацию при вложенном событии.</summary>
        private static StyledWindowForm pendingWindow;
        /// <summary>Связь временного раскрытия с полем только для получения палитры.</summary>
        private static readonly ConditionalWeakTable<ToolStripDropDown, Control> popupSources =
            new ConditionalWeakTable<ToolStripDropDown, Control>();

        /// <summary>Признак запуска приложения из точки входа, отсутствующий в Designer.</summary>
        internal static bool IsStarted { get { return started; } }

        /// <summary>Разрешает оформление; активация учитывается только в базовой форме.</summary>
        internal static void Start()
        {
            if (started) return;
            windowThreadId = Environment.CurrentManagedThreadId;
            started = true;
        }

        /// <summary>Разрешает изменение выбора только из основного UI-потока.</summary>
        private static bool IsWindowThread => started && Environment.CurrentManagedThreadId == windowThreadId;

        /// <summary>Обрабатывает только положительную активацию самостоятельной формы.</summary>
        /// <param name="form">Форма, которая получила штатное событие Activated.</param>
        /// <remarks>Потеря фокуса, раскрытия и выход в другую программу не меняют выбранную форму.</remarks>
        internal static void SelectWindow(StyledWindowForm form)
        {
            if (!IsWindowThread || !IsAvailable(form)) return;
            pendingWindow = form;
            if (selectingWindow) return;
            selectingWindow = true;
            try
            {
                while (pendingWindow != null)
                {
                    StyledWindowForm next = pendingWindow;
                    pendingWindow = null;
                    if (IsAvailable(next)) ApplySelection(next);
                }
            }
            finally
            {
                pendingWindow = null;
                selectingWindow = false;
            }
        }

        /// <summary>Согласует только предыдущую и вновь выбранную формы; повторный выбор ничего не перерисовывает.</summary>
        /// <param name="next">Подтверждённая новая активная форма.</param>
        private static void ApplySelection(StyledWindowForm next)
        {
            StyledWindowForm previous = SelectedWindow();
            if (previous == next) return;
            selectedWindow = new WeakReference<StyledWindowForm>(next);
            if (previous != null) previous.SetWindowActivation(false);
            if (IsAvailable(next)) next.SetWindowActivation(true);
#if DEBUG
            System.Diagnostics.Trace.WriteLine("TS-08 window selection: previous=" +
                (previous == null ? "(none)" : previous.Name) + "; current=" + next.Name);
#endif
        }

        /// <summary>Устанавливает начальное оформление уже показанной формы без предположений о HWND раскрытий.</summary>
        /// <param name="form">Форма, завершившая штатный первый показ.</param>
        internal static void SynchronizeShownWindow(StyledWindowForm form)
        {
            if (!IsWindowThread || !IsAvailable(form)) return;
            StyledWindowForm current = SelectedWindow();
            if (current == null || Form.ActiveForm == form)
                SelectWindow(form);
            else
                form.SetWindowActivation(current == form);
        }

        /// <summary>Если выбрана закрывающаяся форма, восстанавливает выбор оставшегося владельца или активной формы.</summary>
        /// <param name="form">Закрытая форма.</param>
        internal static void WindowClosed(StyledWindowForm form)
        {
            if (!IsWindowThread || selectedWindow == null || !selectedWindow.TryGetTarget(out StyledWindowForm selected) ||
                selected != form) return;
            selectedWindow = null;
            StyledWindowForm replacement = Form.ActiveForm as StyledWindowForm;
            if (!IsVisibleReplacement(replacement, form)) replacement = form.Owner as StyledWindowForm;
            if (!IsVisibleReplacement(replacement, form))
            {
                replacement = null;
                foreach (Form open in Application.OpenForms)
                    if (open is StyledWindowForm styled && IsVisibleReplacement(styled, form))
                    {
                        replacement = styled;
                        break;
                    }
            }
            if (replacement != null) SelectWindow(replacement);
        }

        /// <summary>Возвращает последний выбор, пока форма не уничтожена.</summary>
        private static StyledWindowForm SelectedWindow()
        {
            return selectedWindow != null && selectedWindow.TryGetTarget(out StyledWindowForm form) &&
                IsAvailable(form) ? form : null;
        }

        /// <summary>Проверяет пригодность экземпляра для изменения палитры на UI-потоке.</summary>
        /// <param name="form">Проверяемая форма.</param>
        private static bool IsAvailable(StyledWindowForm form)
        {
            return form != null && !form.IsDisposed && !form.Disposing;
        }

        /// <summary>Проверяет, что кандидат на восстановление не закрывается и ещё отображается.</summary>
        /// <param name="candidate">Кандидат на выбор.</param>
        /// <param name="closed">Закрытая форма, которую нельзя выбирать повторно.</param>
        private static bool IsVisibleReplacement(StyledWindowForm candidate, StyledWindowForm closed)
        {
            return candidate != closed && IsAvailable(candidate) && candidate.IsHandleCreated &&
                !candidate.InvokeRequired && candidate.Visible;
        }

        /// <summary>Связывает раскрытие с исходным контролом только для получения его палитры.</summary>
        /// <param name="popup">Созданное окно списка или календаря.</param>
        /// <param name="source">Исходное поле той же формы.</param>
        internal static void AssociatePopup(ToolStripDropDown popup, Control source)
        {
            popupSources.Add(popup, source);
        }

        /// <summary>Находит форму для палитры контрола, включая временные раскрытия; не управляет активацией.</summary>
        /// <param name="control">Контрол переднего окна или источника раскрытия.</param>
        internal static StyledWindowForm ResolveControlForm(Control control)
        {
            var visited = new HashSet<Control>();
            for (Control current = control; current != null && visited.Add(current);)
            {
                if (current is StyledWindowForm form) return form;
                if (current is Form) return null;
                if (current is ToolStripDropDown dropdown && popupSources.TryGetValue(dropdown, out Control source)) current = source;
                else if (current is ContextMenuStrip menu && menu.SourceControl != null) current = menu.SourceControl;
                else if (current is ToolStripDropDown popup && popup.OwnerItem != null) current = popup.OwnerItem.Owner;
                else current = current.Parent;
            }
            return null;
        }

    }
}
