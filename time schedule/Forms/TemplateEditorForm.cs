using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Редактор переносимого шаблона; календарные даты не входят в файл.</summary>
    public sealed partial class TemplateEditorForm : TemplateDraftForm
    {
        /// <summary>Хранилище и исходная ревизия.</summary>
        private readonly ProjectTemplateStore store;
        /// <summary>Исходная запись либо null для нового файла.</summary>
        private readonly TemplateEntry entry;
        /// <summary>Фактический путь успешно сохранённого файла.</summary>
        internal string SavedPath { get; private set; }
        /// <summary>Создаёт интерфейс редактора без доступа к данным.</summary>
        public TemplateEditorForm() { InitializeComponent(); }

        /// <summary>Открывает независимый черновик.</summary>
        internal TemplateEditorForm(string file, ProjectTemplate draft, TemplateEntry entry, DateTime? example = null) : this()
        {
            InitializeDraft(file, false);
            store = new ProjectTemplateStore(file); this.entry = entry; template = draft.Copy();
            name.Text = draft.Name; description.Text = draft.Description;
            name.KeyPress += (sender, args) => { if (!char.IsControl(args.KeyChar) && ProjectTemplateStore.InvalidNameChar(args.KeyChar)) args.Handled = true; };
            SelectDirection(template.Direction, example);
            Recalculate();
        }
        /// <summary>Сохраняет только переносимые свойства после полной проверки.</summary>
        internal override void AcceptDraft()
        {
            template.Direction = Direction; template.Name = name.Text.Trim(); template.Description = description.Text.Trim();
            string filename = ProjectTemplateStore.FileNameFor(template.Name);
            string path = entry == null ? TemplateProjectForm.ChooseTemplatePath(this, store.DirectoryPath, template.Name) :
                Path.Combine(Path.GetDirectoryName(entry.Path), filename);
            if (path == null) return;
            SavedPath = store.Save(template, entry, path); DialogResult = DialogResult.OK; Close();
        }
    }
}
