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
            ApplyEditorTheme();
            bool showTaskNumber = nUpDnTaskNumber.Visible;
            ThemeControlStyler.EnsureInputFrames(this);
            ThemeControlStyler.GetVisualControl(nUpDnTaskNumber).Visible = showTaskNumber;
            ThemeControlStyler.GetVisualControl(nUpDnPreviousTask).Visible = false;
            ThemeControlStyler.EnsureInputSkins(this);
            AlignProjectField();
        }

        /// <summary>
        /// Выравнивает строку проектов, оставляя место для номера при редактировании задачи
        /// и используя всю ширину строки при создании задачи. Групповое редактирование
        /// сохраняет место для флажка разрешения изменения проектов.
        /// </summary>
        private void AlignProjectField()
        {
            Control visual = ThemeControlStyler.GetVisualControl(tBxProjects);
            if (visual == null || visual.Parent == null || !ReferenceEquals(visual.Parent, button2.Parent)) return;
            if (CreateOrChange == CreateOrChange.ChangeToSelectTasks)
            {
                label9.Left = visual.Left + Math.Max(0, (visual.Width - label9.Width) / 2);
                return;
            }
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

        /// <summary>Подключает единую тему и оформление раскрываемых списков.</summary>
        private void InitializeEditorTheme()
        {
            if (editorThemeConnected) return;
            editorThemeConnected = true;
            editorThemeFont = (Font)Control.DefaultFont.Clone();
            ThemeControlStyler.EnableComboList(cmBxPerson);
            ThemeControlStyler.EnableComboList(cmBxTaskStatus);
            ThemeControlStyler.EnableComboList(dependencyMode);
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
