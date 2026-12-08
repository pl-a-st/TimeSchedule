using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Threading;

namespace time_schedule
{
    public enum HasLoad
    {
        Yes,
        No
    }
    public enum ApllyingChaced
    {
        Yes,
        No
    }
    public enum StatusFmProjectTree
    {
        ForAll,
        ForTaskCreate,
        ForTaskChange
    }
    public enum ClickButton
    {
        Aplly,
        Cancel
    }
    [Serializable]
    public partial class fmProjectTree : UnifiedWindowForm
    {
        public HasLoad HasLoad
        {
            get; private set;
        } = HasLoad.No;
        public ApllyingChaced ApllyingChaced
        {
            get; private set;
        } = ApllyingChaced.No;
        public StatusFmProjectTree StatusFmProjectTree
        {
            get; private set;
        }
        public ClickButton ClickButton
        {
            get; private set;
        } = ClickButton.Cancel;
        /// <summary>Режим фильтра таблицы, не допускающий изменения или сохранения справочника.</summary>
        private bool taskFilterMode;
        /// <summary>Дополнительные критерии, которые не являются настоящими ветвями справочника.</summary>
        private CheckBox filterEmpty, filterInvalid;
        /// <summary>Пользователь сбросил только фильтр проектов.</summary>
        internal bool FilterResetRequested { get; private set; }
        /// <summary>Выбраны задачи без проекта.</summary>
        internal bool FilterWithoutProject => filterEmpty?.Checked == true;
        /// <summary>Выбраны строки с некорректным форматом проектного пути.</summary>
        internal bool FilterInvalidProject => filterInvalid?.Checked == true;

        public fmProjectTree()
        {
            InitializeComponent();
        }

        /// <summary>Разрешает только выбор существующих ветвей, без редактирования общего дерева.</summary>
        internal void SetSelectionOnly()
        {
            button1.Enabled = button2.Enabled = button5.Enabled = button6.Enabled = btnSave.Enabled = false;
        }

        /// <summary>Настраивает существующую форму для выбора ветвей фильтра, без команд изменения дерева.</summary>
        /// <param name="includeEmpty">Предыдущий отбор задач без проекта.</param>
        /// <param name="showInvalid">Показывать отбор строк с некорректным форматом пути.</param>
        /// <param name="includeInvalid">Предыдущий отбор таких строк.</param>
        internal void ConfigureTaskFilter(bool includeEmpty, bool showInvalid, bool includeInvalid)
        {
            taskFilterMode = true; Text = "Фильтр по проектам";
            SetSelectionOnly();
            button1.Visible = button2.Visible = button5.Visible = button6.Visible = false;
            projectTreeView.ShowNodeToolTips = true;
            filterEmpty = new CheckBox { Text = "Без проекта", Checked = includeEmpty, Width = 100, Height = 30,
                Location = new Point(button1.Left - 4, button1.Top), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Controls.Add(filterEmpty);
            if (showInvalid)
            {
                filterInvalid = new CheckBox { Text = "Ошибочные\r\nпути", Checked = includeInvalid, Width = 100, Height = 44,
                    Location = new Point(button1.Left - 4, button2.Top + 10), Anchor = AnchorStyles.Top | AnchorStyles.Right };
                Controls.Add(filterInvalid);
            }
            btnSave.Text = "Сбросить\r\nфильтр"; btnSave.Enabled = true;
            btnSave.Click -= btnSave_Click;
            btnSave.Click += (s, e) => { FilterResetRequested = true; ClickButton = ClickButton.Aplly; Close(); };
            ClientSize = new Size(Math.Max(ClientSize.Width, 560), ClientSize.Height);
        }

        /// <summary>Раскрывает пути к выбранным и временным узлам, не меняя отметки.</summary>
        private void ExpandTaskFilterBranches()
        {
            foreach (TreeNode node in projectTreeView.Nodes) ExpandTaskFilterBranch(node, false);
        }

        /// <summary>Показывает родительские ветви, ведущие к активному выбору или отсутствующим путям.</summary>
        /// <param name="node">Текущий узел дерева фильтра.</param>
        /// <param name="parentChecked">Отметка уже охвачена выбранным родителем.</param>
        private static bool ExpandTaskFilterBranch(TreeNode node, bool parentChecked)
        {
            bool childRelevant = false;
            foreach (TreeNode child in node.Nodes)
                childRelevant |= ExpandTaskFilterBranch(child, parentChecked || node.Checked);
            if (childRelevant) node.Expand();
            return childRelevant || (!parentChecked && node.Checked) || !string.IsNullOrEmpty(node.ToolTipText);
        }

        public TreeView GetTreeView()
        {
            return projectTreeView;
        }
        public void SetHasLoad(HasLoad hasLoad)
        {
            HasLoad = hasLoad;
        }
        public void SetStatusFmProjectTree(StatusFmProjectTree statusFmProjectTree)
        {
            StatusFmProjectTree = statusFmProjectTree;
        }
        public void SetTreeView(TreeProjects treeProjects)
        {
            projectTreeView.Nodes.Clear();
            projectTreeView.CheckBoxes = true;

            foreach (TreeNode node in treeProjects.ListTreeNode)
            {
                projectTreeView.Nodes.Add(new TreeNode(node.Text) { ToolTipText = node.ToolTipText });
                projectTreeView.Nodes[projectTreeView.Nodes.Count - 1].Checked =
                    node.Checked;
                if (node.Tag != null)
                {
                    projectTreeView.Nodes[projectTreeView.Nodes.Count - 1].Expand();
                }
                if (node.Nodes.Count > 0)
                {
                    foreach (TreeNode copyNode in node.Nodes)
                    {
                        CopyNodeToProjectTreeView(
                            projectTreeView.Nodes[projectTreeView.Nodes.Count - 1],
                            copyNode);
                    }
                }
            }
            //foreach (TreeNode node in treeProjects.ListTreeNode) {
            //    projectTreeView.Nodes.Add(node.Clone() as TreeNode);
            //}
        }
        private void CopyNodeToProjectTreeView(TreeNode changedNode, TreeNode copyNode)
        {
            changedNode.Nodes.Add(new TreeNode(copyNode.Text) { ToolTipText = copyNode.ToolTipText });
            changedNode.LastNode.Checked = copyNode.Checked;
            if (copyNode.Tag != null)
            {
                changedNode.LastNode.Expand();
            }
            if (copyNode.Nodes.Count > 0)
            {
                foreach (TreeNode ReqCopyNode in copyNode.Nodes)
                {
                    CopyNodeToProjectTreeView(changedNode.LastNode, ReqCopyNode);
                }
            }

        }
        private void MarkExpandNodes(TreeNode treeNode)
        {
            if (treeNode.IsExpanded)
            {
                treeNode.Tag = true;
            }
            else
            {
                treeNode.Tag = null;
            }
            foreach (TreeNode node in treeNode.Nodes)
            {
                MarkExpandNodes(node);
            }
        }
        private void Apply_Click(object sender, EventArgs e)
        {

            foreach (TreeNode node in projectTreeView.Nodes)
            {
                if (node.IsExpanded)
                {
                    node.Tag = true;
                }
                else
                {
                    node.Tag = null;
                }
                MarkExpandNodes(node);
            }
            //Program.ProjetTree = projectTreeView;
            TreeProjects treeProjects = new TreeProjects();
            treeProjects.SetTreeViewProjects(projectTreeView);
            ClickButton = ClickButton.Aplly;
            this.Close();

        }

        private void fmProjectTree_Load(object sender, EventArgs e)
        {
            projectTreeView.CheckBoxes = true;
            if (projectTreeView.Nodes.Count == 0 && !taskFilterMode)
            {
                projectTreeView.Nodes.Add(new TreeNode("Все"));
                projectTreeView.Nodes[0].Checked = true;
            }
            if (taskFilterMode)
            {
                ExpandTaskFilterBranches();
                SetHasLoad(HasLoad.Yes);
            }
            this.TopMost = true;
        }
        private bool CheckNameAndAddNode(fmInpootText inpootText, bool isNameCorrecrt)
        {
            isNameCorrecrt = true;
            foreach (TreeNode treeNode in projectTreeView.SelectedNode.Nodes)
            {
                if (treeNode.Text == inpootText.GetTextBox().Text)
                {
                    ThemedMessageBox.Show("Такое название уже существует.");
                    isNameCorrecrt = false;
                    return isNameCorrecrt;
                }
            }
            projectTreeView.SelectedNode.Nodes.Add(inpootText.GetTextBox().Text);
            projectTreeView.SelectedNode.Expand();
            this.ApllyCheckedToParentIfAllChieldChecked(projectTreeView.SelectedNode);
            return isNameCorrecrt;
        }
        private void addNode_Click(object sender, EventArgs e)
        {
            projectTreeView.Focus();
            fmInpootText inpootText = new fmInpootText();
            inpootText.GetLabel().Text = "Введите имя узла";
            inpootText.GetBtnYes().Text = "Ок";
            inpootText.Text = "Ввод названия";
            bool isNameCorrecrt = false;
            do
            {
                inpootText.ShowDialog();
                if (inpootText.ChoiceIsMade == ChoiceIsMade.yes)
                {
                    isNameCorrecrt = CheckNameAndAddNode(inpootText, isNameCorrecrt);
                }
                else
                {
                    break;
                }
            }
            while (!isNameCorrecrt);
            CheckChecked(projectTreeView.SelectedNode);
        }

        private void RemoveNode_Click(object sender, EventArgs e)
        {
            projectTreeView.Focus();
            if (projectTreeView.SelectedNode.Level == 0)
            {
                ThemedMessageBox.Show("Нельзя удалять корневой элемент!");
                return;
            }
            DialogResult result = ThemedMessageBox.Show(this,
                "Вы уверены что хотите удалить ветку?",
                "Сообщение",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button1);
            this.Activate();
            if (result == DialogResult.Yes)
            {
                projectTreeView.SelectedNode.Remove();
            }
            projectTreeView.Focus();

        }

        private void cancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }
        private void RestoreExpand(TreeNode treeNode)
        {
            if (treeNode.Tag != null)
                treeNode.Expand();
            foreach (TreeNode chNode in treeNode.Nodes)
            {
                RestoreExpand(chNode);
            }
        }
        private void MoveNode(int index)
        {

            TreeNode selectTreeNode = projectTreeView.SelectedNode;
            MarkExpandNodes(selectTreeNode);
            TreeNode ParentTreeNode = projectTreeView.SelectedNode.Parent;

            ParentTreeNode.Nodes.Insert(
                index,
                (projectTreeView.SelectedNode.Clone() as TreeNode)
                );
            projectTreeView.SelectedNode = ParentTreeNode.Nodes[index];

            selectTreeNode.Remove();
            RestoreExpand(projectTreeView.SelectedNode);


        }
        private void UpNode_Click(object sender, EventArgs e)
        {
            projectTreeView.Focus();
            if (projectTreeView.SelectedNode.Level == 0)
            {
                ThemedMessageBox.Show("Нельзя перемещать корневой элемент!");
                return;
            }
            if (projectTreeView.SelectedNode.Index == 0)
                return;
            int index = projectTreeView.SelectedNode.PrevNode.Index;
            MoveNode(index);
        }


        private void DownNode_Click(object sender, EventArgs e)
        {
            projectTreeView.Focus();
            if (projectTreeView.SelectedNode.Level == 0)
            {
                ThemedMessageBox.Show("Нельзя перемещать корневой элемент!");
                return;
            }
            if (
                projectTreeView.SelectedNode.Index ==
                projectTreeView.SelectedNode.Parent.Nodes.Count - 1
                )
                return;
            int index = projectTreeView.SelectedNode.NextNode.Index + 1;
            MoveNode(index);
        }

        private void ApllyCheckedToChilde(TreeNode node)
        {
            foreach (TreeNode chNode in node.Nodes)
            {
                chNode.Checked = node.Checked;
                ApllyCheckedToChilde(chNode);
            }
        }
        private void ApllyCheckedToParentIfAllChieldChecked(TreeNode node)
        {
            if (node.Parent == null)
                return;
            foreach (TreeNode chNode in node.Parent.Nodes)
            {
                if (!chNode.Checked)
                    return;
            }
            node.Parent.Checked = true;
            ApllyCheckedToParentIfAllChieldChecked(node.Parent);
        }
        private void ApllyCheckedToParent(TreeNode node)
        {
            if (node.Parent == null)
                return;
            if (!node.Checked)
                node.Parent.Checked = false;
            ApllyCheckedToParent(node.Parent);
        }

        private void projectTreeView_AfterCheck(object sender, TreeViewEventArgs node)
        {
            CheckChecked(node.Node);
            this.Enabled = true;
        }

        private void CheckChecked(TreeNode node)
        {
            if (HasLoad == HasLoad.No)
                return;
            if (ApllyingChaced == ApllyingChaced.Yes)
                return;
            ApllyingChaced = ApllyingChaced.Yes;
            if (!taskFilterMode) Thread.Sleep(300);
            ApllyCheckedToChilde(node);
            ApllyCheckedToParent(node);
            if (!taskFilterMode) ApllyCheckedToParentIfAllChieldChecked(node);
            ApllyingChaced = ApllyingChaced.No;
        }

        private void projectTreeView_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            //NodeMouseClick = NodeMouseClick.yes;
        }

        private void projectTreeView_BeforeCheck(object sender, TreeViewCancelEventArgs node)
        {

        }
        private void btnSave_Click(object sender, EventArgs e)
        {
            fmInpootText inpootText = new fmInpootText();
            inpootText.GetBtnYes().Text = "Ок";
            inpootText.GetLabel().Text = "Введите название";
            inpootText.Text = "Ввод имени для сохранения";
            TreeProjects treeProjects = new TreeProjects();
            treeProjects.SetTreeViewProjects(projectTreeView);
            string fileName = Dals.ProjectSelectionPath.Replace('\\', '_');
            fileName = fileName.Replace(':', '+');
            List<TreeProjects> ListTreeProjects = new List<TreeProjects>();
            if (File.Exists(Dals.TakeUserPath(fileName)))
            {
                ListTreeProjects = Dals.binReadUserPathFileToObject(ListTreeProjects, fileName);
            }
            List<string> listString = new List<string>();
            foreach (TreeProjects targetTreeProjects in ListTreeProjects)
            {
                listString.Add(targetTreeProjects.GetName());
            }
            bool isNameCorrecrt;
            do
            {
                isNameCorrecrt = false;
                inpootText.SetChoiceIsMade(ChoiceIsMade.no);
                inpootText.ShowDialog();
                if (inpootText.ChoiceIsMade == ChoiceIsMade.yes)
                {
                    isNameCorrecrt = IsNameCorrect(inpootText, listString);
                }
                else
                {
                    break;
                }
            } while (!isNameCorrecrt);
            if (inpootText.ChoiceIsMade == ChoiceIsMade.yes)
            {
                treeProjects.SetName(inpootText.GetTextBox().Text);
                ListTreeProjects.Add(treeProjects);
                Dals.WriteObjectToUserPathFile(fileName, ListTreeProjects);
            }
        }

        private static bool IsNameCorrect(fmInpootText inpootText, List<string> listString)
        {
            if (inpootText.GetTextBox().Text == "")
            {
                ThemedMessageBox.Show("Введите название");
                return false;
            }
            if (listString.Contains(inpootText.GetTextBox().Text))
            {
                ThemedMessageBox.Show("такое название уже существует");
                return false;
            }
            return true;
        }

        private void projectTreeView_BeforeExpand(object sender, TreeViewCancelEventArgs e)
        {
            e.Node.Tag = true;
        }

        private void projectTreeView_BeforeCollapse(object sender, TreeViewCancelEventArgs e)
        {
            e.Node.Tag = null;
        }

        private void projectTreeView_AfterSelect(object sender, TreeViewEventArgs e)
        {

        }
    }
}
