using System;
using System.Drawing;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Оформление редактора задач через общую систему тем без изменения логики редактирования.</summary>
    public partial class fmAddChangeTask
    {
        /// <summary>Редактор оформляется собственным адаптером с сохранением цвета задачи.</summary>
        protected override bool AutoThemeStandardControls { get { return false; } }

        /// <summary>Шрифт редактора, принадлежащий экземпляру формы.</summary>
        private Font editorThemeFont;
        /// <summary>Признак подключения к событиям темы.</summary>
        private bool editorThemeConnected;

        /// <summary>Оформляет поля после штатного создания и компоновки редактора.</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            HarmonizeEditorGeometry();
            ThemeControlStyler.EnsureInputFrames(this);
            ThemeControlStyler.EnsureInputSkins(this);
            AlignProjectField();
            AlignTaskNameField();
            HarmonizeWorkOptionFields();
        }

        /// <summary>
        /// Отделяет поля дат от нижней линии группы и убирает пустую область под последней кнопкой.
        /// Размер измеряется после размещения содержимого под собственным заголовком окна.
        /// </summary>
        private void HarmonizeEditorGeometry()
        {
            const int borderSpace = 10;
            const int buttonGap = 9;
            const int bottomSpace = 14;
            nUpDnPreviousTask.Top = label6.Bottom + 5;
            rBnPreviousTask.Top = nUpDnPreviousTask.Top + 4;
            nUpDnCounWorkDay.Top = label5.Bottom + 5;
            rBnWorksDay.Top = nUpDnCounWorkDay.Top + 1;
            dTmTaskDateStart.Top = label3.Bottom + 6;
            dTmTaskDateFinish.Top = label4.Bottom + 6;
            rBnDayStart.Top = dTmTaskDateStart.Top;
            int requiredBottom = Math.Max(Math.Max(dTmTaskDateStart.Bottom, dTmTaskDateFinish.Bottom),
                Math.Max(rBnDayFinish.Bottom, rBnWorksDay.Bottom));
            int groupHeight = Math.Max(groupBox1.Height, requiredBottom + borderSpace);
            groupBox1.Height = groupHeight;
            groupBox2.Height = groupHeight;
            int groupBottom = Math.Max(groupBox1.Bottom, groupBox2.Bottom);
            btnCopyAnotherProject.Top = groupBottom + buttonGap;
            Control content = btnCopyAnotherProject.Parent;
            if (content == null) return;
            btnCopyAnotherProject.Left = Math.Max(0, (content.ClientSize.Width - btnCopyAnotherProject.Width) / 2);
            int desiredHeight = WindowChromeHeight + btnCopyAnotherProject.Bottom + bottomSpace;
            if (ClientSize.Height != desiredHeight)
                ClientSize = new Size(ClientSize.Width, desiredHeight);
        }

        /// <summary>
        /// Выравнивает строку проектов, оставляя место для номера при редактировании задачи
        /// и используя всю ширину строки при создании задачи.
        /// </summary>
        private void AlignProjectField()
        {
            Control visual = ThemeControlStyler.GetVisualControl(tBxProjects);
            if (visual == null || visual.Parent == null || !ReferenceEquals(visual.Parent, button2.Parent)) return;
            const int buttonGap = 6;
            const int taskNumberGap = 12;
            Control taskNumber = ThemeControlStyler.GetVisualControl(nUpDnTaskNumber);
            int visualLeft = nUpDnTaskNumber.Visible && taskNumber != null &&
                ReferenceEquals(taskNumber.Parent, visual.Parent)
                ? taskNumber.Right + taskNumberGap : groupBox1.Left;
            int visualRight = button2.Left - buttonGap;
            int visualWidth = visualRight - visualLeft;
            if (visualWidth <= 0) return;
            ThemeControlStyler.SetVisualBounds(tBxProjects,
                new Rectangle(visualLeft, visual.Top, visualWidth, visual.Height));
            label9.Left = visualLeft + Math.Max(0, (visualWidth - label9.Width) / 2);
        }

        /// <summary>
        /// Выравнивает визуальные границы приоритета со статусом и сохраняет
        /// одинаковый зазор между рамками названия работы и приоритета.
        /// </summary>
        private void AlignTaskNameField()
        {
            const int fieldGap = 6;
            Control taskName = ThemeControlStyler.GetVisualControl(tBxTaskName);
            Control priority = ThemeControlStyler.GetVisualControl(nUpDnPrioirity);
            Control status = ThemeControlStyler.GetVisualControl(cmBxTaskStatus);
            if (taskName == null || priority == null || status == null ||
                taskName.Parent == null || !ReferenceEquals(taskName.Parent, priority.Parent) ||
                !ReferenceEquals(priority.Parent, status.Parent)) return;

            ThemeControlStyler.SetVisualBounds(nUpDnPrioirity,
                new Rectangle(status.Left, priority.Top, status.Width, priority.Height));
            int visualNameWidth = status.Left - fieldGap - taskName.Left;
            if (visualNameWidth > 100)
                ThemeControlStyler.SetVisualBounds(tBxTaskName,
                    new Rectangle(taskName.Left, taskName.Top, visualNameWidth, taskName.Height));
        }

        /// <summary>
        /// Выравнивает числовые поля и даты: режимы числового ввода стоят рядом с полями,
        /// а режимы выбора даты — в строке подписей над полноширинными полями дат.
        /// </summary>
        private void HarmonizeWorkOptionFields()
        {
            const int fieldInset = 6;
            const int optionGap = 8;
            const int rightInset = 8;
            Control previousDays = ThemeControlStyler.GetVisualControl(nUpDnPreviousTask);
            Control workingDays = ThemeControlStyler.GetVisualControl(nUpDnCounWorkDay);
            if (previousDays == null || workingDays == null) return;

            int availableStart = groupBox1.ClientSize.Width - fieldInset - optionGap - rightInset -
                rBnPreviousTask.PreferredSize.Width;
            int availableFinish = groupBox2.ClientSize.Width - fieldInset - optionGap - rightInset -
                rBnWorksDay.PreferredSize.Width;
            int numericWidth = Math.Min(availableStart, availableFinish);
            int dateWidth = Math.Min(groupBox1.ClientSize.Width, groupBox2.ClientSize.Width) -
                fieldInset - rightInset;
            if (numericWidth < 90 || dateWidth < 90) return;

            ThemeControlStyler.SetVisualBounds(nUpDnPreviousTask,
                new Rectangle(fieldInset, previousDays.Top, numericWidth, previousDays.Height));
            ThemeControlStyler.SetVisualBounds(nUpDnCounWorkDay,
                new Rectangle(fieldInset, workingDays.Top, numericWidth, workingDays.Height));
            dTmTaskDateStart.Left = fieldInset;
            dTmTaskDateStart.Width = dateWidth;
            dTmTaskDateFinish.Left = fieldInset;
            dTmTaskDateFinish.Width = dateWidth;

            previousDays = ThemeControlStyler.GetVisualControl(nUpDnPreviousTask);
            workingDays = ThemeControlStyler.GetVisualControl(nUpDnCounWorkDay);
            int visualHeight = Math.Max(previousDays.Height, workingDays.Height);
            ThemeControlStyler.SetDatePickerVisualHeight(dTmTaskDateStart, visualHeight);
            ThemeControlStyler.SetDatePickerVisualHeight(dTmTaskDateFinish, visualHeight);
            int optionLeft = fieldInset + numericWidth + optionGap;
            AlignWorkOption(rBnPreviousTask, previousDays, optionLeft);
            AlignWorkOption(rBnWorksDay, workingDays, optionLeft);
            rBnDayStart.Left = groupBox1.ClientSize.Width - rightInset - rBnDayStart.PreferredSize.Width;
            rBnDayFinish.Left = groupBox2.ClientSize.Width - rightInset - rBnDayFinish.PreferredSize.Width;
            rBnDayStart.Top = label3.Top + (label3.Height - rBnDayStart.Height) / 2;
            rBnDayFinish.Top = label4.Top + (label4.Height - rBnDayFinish.Height) / 2;
        }

        /// <summary>Выравнивает переключатель по вертикальному центру своего поля.</summary>
        /// <param name="option">Радиокнопка варианта начала или окончания работы.</param>
        /// <param name="field">Внешняя поверхность соответствующего поля.</param>
        /// <param name="left">Единая левая граница радиокнопки в группе.</param>
        private static void AlignWorkOption(RadioButton option, Control field, int left)
        {
            option.Left = left;
            option.Top = field.Top + (field.Height - option.Height) / 2;
        }

        /// <summary>Подключает единую тему и оформление раскрываемых списков.</summary>
        private void InitializeEditorTheme()
        {
            if (editorThemeConnected) return;
            editorThemeConnected = true;
            editorThemeFont = (Font)Control.DefaultFont.Clone();
            ThemeControlStyler.EnableComboList(cmBxPerson);
            ThemeControlStyler.EnableComboList(cmBxTaskStatus);
            ThemeManager.Changed += EditorThemeChanged;
            FormClosed += EditorThemeClosed;
            Disposed += EditorThemeDisposed;
            ApplyEditorTheme();
        }

        /// <summary>Оформляет поля и кнопки, не перекрашивая образец выбранного цвета задачи.</summary>
        private void ApplyEditorTheme()
        {
            if (IsDisposed) return;
            ThemeControlStyler.Apply(this, editorThemeFont, bTnColor);
            bTnColor.Font = editorThemeFont;
            bTnColor.Invalidate();
        }

        /// <summary>Обновляет внешний вид открытого редактора при смене темы.</summary>
        private void EditorThemeChanged(object sender, EventArgs e) { ApplyEditorTheme(); }

        /// <summary>Снимает подписку при закрытии даже при сохранённом экземпляре модальной формы.</summary>
        private void EditorThemeClosed(object sender, FormClosedEventArgs e)
        {
            ThemeManager.Changed -= EditorThemeChanged;
            editorThemeConnected = false;
        }

        /// <summary>Освобождает созданный шрифт и подписки жизненного цикла формы.</summary>
        private void EditorThemeDisposed(object sender, EventArgs e)
        {
            ThemeManager.Changed -= EditorThemeChanged;
            FormClosed -= EditorThemeClosed;
            Disposed -= EditorThemeDisposed;
            if (editorThemeFont != null)
            {
                editorThemeFont.Dispose();
                editorThemeFont = null;
            }
        }
    }
}
