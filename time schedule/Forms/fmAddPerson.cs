using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace time_schedule {
    public enum CreatePerson {
        yes,
        no
    }
    public partial class fmAddPerson : UnifiedWindowForm {
        /// <summary>Устанавливает Enter как подтверждение ввода имени исполнителя.</summary>
        public fmAddPerson() {
            InitializeComponent();
            AcceptButton = btnAddPerson;
        }
        /// <summary>Физический путь справочника открытого проекта; прежние вызовы используют текущий путь программы.</summary>
        private readonly string personFile;
        /// <summary>Успешно сохранённая версия справочника для вызывающей формы.</summary>
        internal ListPersons SavedPersons { get; private set; }

        /// <summary>Открывает штатный редактор с предварительно введённым именем.</summary>
        internal fmAddPerson(string file, string initial) : this()
        {
            personFile = file;
            personName.Text = initial ?? "";
            Text = "Добавить исполнителя";
        }

        public CreatePerson CreatePerson { get; private set; } = CreatePerson.no;
        public void SetCreatePerson(CreatePerson createPerson) {
            CreatePerson = createPerson;
        }
        public string GetPersonName() {
            return personName.Text;
        }
        /// <summary>Добавляет исполнителя в актуальный согласованный список без потери чужих записей.</summary>
        private void btnAddPerson_Click(object sender, EventArgs e) {
            string name = personName.Text.Trim();
            if (name.Length == 0) {
                ThemedMessageBox.Show("Не указано имя исполнителя.");
                return;
            }
            try {
                string currentFile = Dals.TakeMainPathFile(Constants.PERSONS_BIN);
                SavedPersons = TaskStore.UpdatePersons(personFile ?? currentFile, people => {
                    if (people.Persons.Any(p => string.Equals(p.PersonFamaly?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                        throw new TaskConflictException("Исполнитель с таким именем уже существует.");
                    people.AddPerson(new Person(name));
                });
                if (personFile == null || string.Equals(System.IO.Path.GetFullPath(personFile), System.IO.Path.GetFullPath(currentFile), StringComparison.OrdinalIgnoreCase))
                    Program.listPersons = SavedPersons;
                personName.Text = name;
                CreatePerson = CreatePerson.yes;
                this.Close();
            }
            catch (System.IO.IOException ex) {
                ThemedMessageBox.Show("Не удалось записать нового исполнителя: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex) {
                ThemedMessageBox.Show("Нет доступа к файлу исполнителей: " + ex.Message);
            }
            catch (Exception ex) when (ex is System.IO.InvalidDataException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is System.Runtime.Serialization.SerializationException || ex is System.Security.SecurityException) {
                System.Diagnostics.Trace.TraceWarning(ex.ToString());
                ThemedMessageBox.Show("Не удалось записать нового исполнителя: " + ex.Message);
            }
        }

        private void fmAddPerson_Load(object sender, EventArgs e) {
            this.TopMost = true;
        }
    }
}
