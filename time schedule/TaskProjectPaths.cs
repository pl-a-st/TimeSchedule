using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace time_schedule
{
    /// <summary>Обратимое представление отмеченных ветвей штатного дерева для таблицы и Excel.</summary>
    internal static class TaskProjectPaths
    {
        /// <summary>Экспортирует полные пути; разделители внутри имени экранируются обратной косой чертой.</summary>
        internal static string Format(TreeProjects tree)
        {
            var paths = new List<string>();
            if (tree != null) Collect(tree.ListTreeNode, "", paths);
            return string.Join(";", paths);
        }

        /// <summary>Добавляет отмеченные ветви, не дублируя потомков отмеченного родителя.</summary>
        /// <param name="nodes">Текущий уровень дерева.</param>
        /// <param name="parent">Экранированный путь родителей.</param>
        /// <param name="paths">Накопитель отмеченных ветвей.</param>
        private static void Collect(IEnumerable<TreeNode> nodes, string parent, List<string> paths)
        {
            foreach (TreeNode node in nodes)
            {
                string path = parent + Escape(node.Text);
                if (node.Checked) paths.Add(path);
                else Collect(node.Nodes.Cast<TreeNode>(), path + "/", paths);
            }
        }

        /// <summary>Защищает разделители путей и ветвей от неоднозначного разбора.</summary>
        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("/", "\\/").Replace(";", "\\;");

        /// <summary>Читает полные пути с экранированием; пустой текст означает отсутствие отметок.</summary>
        internal static IEnumerable<string[]> Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) yield break;
            var part = new StringBuilder();
            var path = new List<string>();
            bool escaped = false;
            foreach (char c in text)
            {
                if (escaped) { part.Append(c); escaped = false; }
                else if (c == '\\') escaped = true;
                else if (c == '/' || c == ';')
                {
                    if (part.Length == 0) throw new InvalidDataException("Пустой элемент пути проекта.");
                    path.Add(part.ToString()); part.Clear();
                    if (c == ';') { yield return path.ToArray(); path.Clear(); }
                }
                else part.Append(c);
            }
            if (escaped || part.Length == 0) throw new InvalidDataException("Незавершённый путь проекта.");
            path.Add(part.ToString());
            yield return path.ToArray();
        }

        /// <summary>Восстанавливает отметки на копии существующего дерева, не создавая общих ветвей.</summary>
        /// <param name="source">Снимок общего дерева.</param>
        /// <param name="text">Экранированные полные пути отмеченных ветвей.</param>
        internal static TreeProjects Build(TreeProjects source, string text)
        {
            var tree = new TreeProjects();
            tree.SetTreeViewProjects(source.ListTreeNode);
            foreach (TreeNode node in tree.ListTreeNode) Mark(node, false);
            foreach (string[] path in Parse(text))
            {
                IEnumerable<TreeNode> nodes = tree.ListTreeNode;
                TreeNode match = null;
                foreach (string name in path)
                {
                    var matches = nodes.Where(n => n.Text == name).ToList();
                    if (matches.Count != 1) throw new InvalidDataException("Не найдена однозначная ветвь: " + string.Join("/", path));
                    match = matches[0]; nodes = match.Nodes.Cast<TreeNode>();
                }
                Mark(match, true);
            }
            return tree;
        }

        /// <summary>Отметка ветви распространяется на её потомков по штатным правилам.</summary>
        private static void Mark(TreeNode node, bool value)
        {
            node.Checked = value;
            foreach (TreeNode child in node.Nodes) Mark(child, value);
        }

        /// <summary>Независимый от общего дерева критерий отбора по выбранным ветвям.</summary>
        internal sealed class FilterCriterion
        {
            /// <summary>Полные пути выбранных ветвей для восстановления отметок при повторном открытии.</summary>
            internal string SelectedPaths { get; }
            /// <summary>Включаются задачи без проектной принадлежности.</summary>
            internal bool IncludeEmpty { get; }
            /// <summary>Включаются строки с некорректным форматом проектного пути.</summary>
            internal bool IncludeInvalid { get; }
            /// <summary>Разобранные ветви; каждая задаёт поддерево.</summary>
            private readonly string[][] branches;
            /// <summary>Результаты для уже разобранных текстов; действуют до изменения самого критерия.</summary>
            private readonly Dictionary<string, bool> matches = new Dictionary<string, bool>();

            /// <summary>Фиксирует выбор, не сохраняя ссылок на элементы управления или дерево хранилища.</summary>
            /// <param name="selectedPaths">Экранированные пути отмеченных ветвей.</param>
            /// <param name="includeEmpty">Включать задачи без проекта.</param>
            /// <param name="includeInvalid">Включать некорректные пути.</param>
            internal FilterCriterion(string selectedPaths, bool includeEmpty, bool includeInvalid)
            {
                SelectedPaths = selectedPaths; IncludeEmpty = includeEmpty; IncludeInvalid = includeInvalid;
                branches = Parse(selectedPaths).ToArray();
            }

            /// <summary>Проверяет пересечение поддеревьев: отмеченная родительская ветвь охватывает её потомков.</summary>
            /// <param name="value">Подготовленная проектная принадлежность строки.</param>
            internal bool Matches(string value)
            {
                value = value ?? "";
                if (matches.TryGetValue(value, out bool match)) return match;
                if (!TryParsePaths(value, out var paths)) match = IncludeInvalid;
                else if (paths.Length == 0) match = IncludeEmpty;
                else match = paths.Any(path => branches.Any(branch => IsPrefix(branch, path) || IsPrefix(path, branch)));
                matches.Add(value, match);
                return match;
            }
        }

        /// <summary>Проверяет совпадение полного префикса по компонентам, а не по текстовой подстроке.</summary>
        /// <param name="prefix">Предполагаемый родительский путь.</param>
        /// <param name="path">Проверяемый путь.</param>
        private static bool IsPrefix(string[] prefix, string[] path)
        {
            if (prefix.Length > path.Length) return false;
            for (int i = 0; i < prefix.Length; i++)
                if (!string.Equals(prefix[i], path[i], StringComparison.Ordinal)) return false;
            return true;
        }

        /// <summary>Отличает некорректную запись пути от пустой проектной принадлежности, не прерывая фильтрацию.</summary>
        /// <param name="text">Исходные пути из таблицы.</param>
        /// <param name="paths">Полностью разобранные пути либо пустой массив при ошибке формата.</param>
        private static bool TryParsePaths(string text, out string[][] paths)
        {
            try { paths = Parse(text).ToArray(); return true; }
            catch (InvalidDataException) { paths = Array.Empty<string[]>(); return false; }
        }

        /// <summary>Добавляет отсутствующие ветви только во временную копию фильтра.</summary>
        /// <param name="tree">Независимая копия дерева.</param>
        /// <param name="path">Компоненты полного пути.</param>
        /// <returns>Конечный узел найденной или добавленной ветви.</returns>
        private static TreeNode EnsureFilterPath(TreeProjects tree, string[] path)
        {
            TreeNode parent = null;
            foreach (string name in path)
            {
                IEnumerable<TreeNode> nodes = parent == null ? (IEnumerable<TreeNode>)tree.ListTreeNode : parent.Nodes.Cast<TreeNode>();
                var node = nodes.FirstOrDefault(n => n.Text == name);
                if (node == null)
                {
                    node = new TreeNode(name) { ToolTipText = "Временная ветвь: отсутствует в общем дереве проектов." };
                    if (parent == null) tree.ListTreeNode.Add(node); else parent.Nodes.Add(node);
                }
                parent = node;
            }
            return parent;
        }

        /// <summary>Строит дерево фильтра, объединяя штатный справочник, пути строк и прежний выбор.</summary>
        /// <param name="source">Снимок общего дерева; не изменяется.</param>
        /// <param name="values">Проектная принадлежность всех строк, включая скрытые.</param>
        /// <param name="previous">Ранее применённый критерий либо null.</param>
        /// <param name="hasInvalid">Есть ли строки с некорректным форматом пути.</param>
        internal static TreeProjects BuildFilterTree(TreeProjects source, IEnumerable<string> values,
            FilterCriterion previous, out bool hasInvalid)
        {
            var tree = new TreeProjects();
            if (source != null) tree.SetTreeViewProjects(source.ListTreeNode);
            foreach (var node in tree.ListTreeNode) Mark(node, false);
            hasInvalid = false;
            foreach (var value in values.Distinct())
            {
                if (!TryParsePaths(value, out var paths)) { hasInvalid = true; continue; }
                foreach (var path in paths) EnsureFilterPath(tree, path);
            }
            if (previous != null)
                foreach (var path in Parse(previous.SelectedPaths)) Mark(EnsureFilterPath(tree, path), true);
            return tree;
        }

        /// <summary>Открывает штатное дерево только для фильтрации; временные ветви не допускаются к сохранению в справочник.</summary>
        /// <param name="owner">Владелец окна.</param>
        /// <param name="source">Согласованный снимок общего дерева.</param>
        /// <param name="values">Проектные принадлежности всех строк.</param>
        /// <param name="previous">Предыдущий фильтр.</param>
        /// <param name="result">Новый фильтр, null при сбросе или прежний при отмене.</param>
        internal static bool ChooseFilter(IWin32Window owner, TreeProjects source, IEnumerable<string> values,
            FilterCriterion previous, out FilterCriterion result)
        {
            result = previous;
            var tree = BuildFilterTree(source, values, previous, out bool hasInvalid);
            using (var dialog = new fmProjectTree())
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ConfigureTaskFilter(previous?.IncludeEmpty == true, hasInvalid || previous?.IncludeInvalid == true,
                    previous?.IncludeInvalid == true);
                dialog.SetTreeView(tree);
                dialog.ShowDialog(owner);
                if (dialog.ClickButton != ClickButton.Aplly) return false;
                if (dialog.FilterResetRequested) { result = null; return true; }
                tree.SetTreeViewProjects(dialog.GetTreeView());
                result = new FilterCriterion(Format(tree), dialog.FilterWithoutProject, dialog.FilterInvalidProject);
                return true;
            }
        }

        /// <summary>Выбор в существующей форме; изменения общего дерева из предпросмотра не допускаются.</summary>
        /// <param name="owner">Владелец модального окна.</param>
        /// <param name="source">Существующее общее дерево хранилища.</param>
        /// <param name="initial">Исходные отметки черновика.</param>
        /// <param name="value">Подтверждённые пути или исходный текст при отмене.</param>
        internal static bool Choose(IWin32Window owner, TreeProjects source, string initial, out string value)
        {
            value = initial;
            if (source.ListTreeNode.Count == 0)
            {
                ThemedMessageBox.Show(owner, "В общем дереве нет доступных ветвей. Проектная принадлежность будет пустой.");
                value = ""; return true;
            }
            TreeProjects prepared;
            try { prepared = Build(source, initial); }
            catch (InvalidDataException) { prepared = Build(source, ""); }
            using (var dialog = new fmProjectTree())
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.SetSelectionOnly();
                dialog.SetTreeView(prepared);
                dialog.SetHasLoad(HasLoad.Yes);
                dialog.ShowDialog(owner);
                if (dialog.ClickButton != ClickButton.Aplly) return false;
                prepared.SetTreeViewProjects(dialog.GetTreeView());
                value = Format(prepared);
                Build(source, value);
                return true;
            }
        }
    }
}
