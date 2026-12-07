# TimeSchedule — использование тем и контролов

Краткое руководство разработчика · TS-04 · 07.12.2026  
Среда: WinForms / .NET Framework 4.7.2. Имена классов и свойств относятся к текущей реализации.

## 1. Как создавать форму

Для обычных окон используйте базовый класс `UnifiedWindowForm` (namespace `time_schedule`).

```csharp
public partial class fmExample : UnifiedWindowForm
{
    /// <summary>Создаёт окно с общей системой оформления.</summary>
    public fmExample()
    {
        InitializeComponent();
    }
}
```

1. Размещайте стандартные WinForms-контролы в Designer. Задавайте `Location`, `Size`, `Font`, `Anchor`, `Dock`, `Margin`, `Padding`, порядок и события там же.
2. Для адаптивной компоновки используйте `TableLayoutPanel` и `FlowLayoutPanel`. Рабочее оформление подключится автоматически.
3. Для диалогов задавайте `StartPosition = CenterParent` и показывайте их через `ShowDialog(this)`. Не переустанавливайте координаты в `Shown`.
4. В конструкторе и обработчиках формы не задавайте заново геометрию статических элементов и не перекрашивайте обычные контролы по отдельности.

`StyledWindowForm` (базовый класс `UnifiedWindowForm`) формирует общую рамку и заголовок до первого показа, оформляет существующие контролы, реагирует на смену темы и оформляет добавленные в наблюдаемые контейнеры элементы после показа. Рабочая клиентская область может быть вложена во внутренний контейнер.

Для программного добавления контролов в корень формы после начала её работы используйте `WindowContentControls`, а в существующую панель — обычный `panel.Controls.Add(control)`. Не вызывайте повторно все оформители для каждого нового элемента. В исключительном случае для повторного общего оформления обычной формы предусмотрен защищённый метод `RefreshStandardControlTheme()`.

В Designer рабочая тема не активируется; предварительные цвета и рамки могут отличаться от runtime.

## 2. Какие контролы использовать

После сборки проекта используйте публичные контролы и компоненты из Toolbox.

| Задача | Контрол / подход |
|---|---|
| Обычная кнопка | `Button`; также доступны `StyledButton` и существующий `ButtonForShedule`. Не заменяйте работающие кнопки без необходимости. |
| Текст, число, выбор | Штатные `TextBox`, `NumericUpDown`, `ComboBox`, `CheckBox`, `RadioButton`, `Label`. Общий оформитель подключает рамки, стрелки, состояния и цвета. |
| Дата | `StyledDateTimePicker` — редактор даты со своим тематическим выпадающим календарём. Обычный `DateTimePicker` также оформляется; специальные режимы сохраняют нативную семантику. |
| Группировка | `GroupBox` либо `StyledGroupBox`; стандартные `Panel`, `TableLayoutPanel`, `FlowLayoutPanel`, `SplitContainer`, `TabControl`. |
| Списки и таблицы | `ListBox`, `TreeView`, `ListView`, `DataGridView`. Поддерживаемые штатные режимы получают оформление и прокрутки. Собственные OwnerDraw/CellPainting требуют согласования с общей отрисовкой. |
| Меню | `MenuStrip`, `ContextMenuStrip`; `StyledToolStripComboBox` — поле выбора в ToolStrip (свойства `Items`, `Text`, событие `SelectedIndexChanged`, исходный `ComboBox`). |
| Разделительная линия | `StyledSeparator` — свободная или привязанная к геометрии контрола. |
| Индикаторы | Штатные `ProgressBar`, `TrackBar`, `MonthCalendar`, `ToolTip` получают оформление в поддерживаемых режимах. `StyledMarqueeProgressIndicator` — специальная индикация неопределённого прогресса; пример в `fmProgressBar`. |
| Специальные элементы календаря | `StyledCalendarDateTextBox` — ячейка шапки календаря; `DateTimePickerAccess`, `NudAccess` — существующие специализированные типы. Не применять их вместо обычных полей без необходимости. |

Внутренние `StyledInputFrame`, `StyledFieldAdornment`, `StyledDatePickerSkin`, `StyledComboBoxSkin`, адаптеры прокруток, `StyledTitleBar` и `StyledThemeSwitch` вручную на форму не добавляются. Ими управляет общая архитектура.

## 3. Настройка внешнего вида через Designer

### Кнопка: цветовая роль и форма

Добавьте на форму не визуальные компоненты:

- `ThemeControlAppearance` — свойство кнопок `ButtonColorRole`: `Default`, `Normal`, `Accent`.
- `ThemeButtonGeometry` — свойство кнопок `ButtonGeometry`: `Default`, `Square`, `Rounded`.

Выберите кнопку в Properties и установите нужные расширяемые свойства (они отображаются с именем компонента-владельца, например `ButtonColorRole on themeControlAppearance`). Не нужно задавать `BackColor` для акцентной кнопки.

Пример эквивалентных строк, которые сохраняет Designer:

```csharp
this.themeControlAppearance.SetButtonColorRole(
    this.btnSave, time_schedule.ButtonColorRole.Accent);
this.themeButtonGeometry.SetButtonGeometry(
    this.btnSave, time_schedule.ButtonGeometry.Rounded);
```

`Default` сохраняет поведение типа контрола. Пример из Form1: «Сегодня» — Accent, «Проекты» и «...» — Square. Размер кнопки, подпись, доступность и событие Click остаются обычными свойствами WinForms.

### Поле даты: визуальная высота

У обычного поля даты с выпадающим календарём задайте расширяемое свойство `DatePickerVisualHeight` через `ThemeControlAppearance`.

```csharp
this.themeControlAppearance.SetDatePickerVisualHeight(
    this.dateTimePicker1, 34);
```

Поле сохраняет нативную высоту редактора и значения `Value`, `MinDate`, `MaxDate`, события. `34` — желаемая визуальная высота, `0` — обычная. В Designer увеличенная область отмечается контуром. Не применяйте это свойство к специальным режимам `ShowCheckBox` / `ShowUpDown`: они обслуживаются отдельно.

Если поле размещено в FlowLayoutPanel, используйте штатную панель-ячейку необходимой высоты, внутри которой находится поле даты. Тогда накладная поверхность не станет самостоятельным элементом поточной компоновки. Пример: `mainDateSlot` в Form1.

### Линия-разделитель

Добавьте `StyledSeparator` на форму. Настройте в Properties:

| Свойство | Назначение |
|---|---|
| `TargetControl` | Контрол или контейнер группы, за геометрией которого следует линия. Цель должна находиться в том же родителе линии либо внутри него. |
| `TargetOffset` | Расстояние вверх в пикселях от верхней границы цели до верхней границы линии. |
| `TargetInset` | Отступ от обоих горизонтальных краёв цели. Отрицательное значение расширяет линию. |
| `Height` | Толщина линии в пикселях. |

Пример из Form1: линия над нижней группой команд.

```csharp
this.mainToolbarSeparator.TargetControl = this.mainToolbarGroup;
this.mainToolbarSeparator.TargetOffset = 15;
this.mainToolbarSeparator.TargetInset = 4;
this.mainToolbarSeparator.Height = 1;
```

Группа меняет ширину при появлении/скрытии кнопок, линия следует за ней, но не перемещает сами кнопки. Без `TargetControl` задавайте `Location` и `Size` самостоятельно. Цвет линии — `ThemeManager.Palette.Grid` в приложении, контрастный к фону в Designer (последнее исправление TS-04).

## 4. Как управляется тема

**Единственный источник активной темы — `ThemeManager`** (`Theme/ThemeManager.cs`).

- `ThemeKind.Light` / `ThemeKind.Dark` — две темы.
- `ThemeManager.Current` — текущая тема, `ThemeManager.Palette` — активная палитра.
- `ThemeManager.SetTheme(kind)` — меняет тему и вызывает `Changed`, если значение изменилось.
- `ThemeApplication.Start()` вызывается из `Program.Main` до создания рабочих окон. Признак `IsStarted` отделяет запуск приложения от Designer.
- При обычном старте Form1 читает `ThemePreferenceStore.Load()` и передаёт значение в ThemeManager. При отсутствии/ошибке настройки используется светлая тема.

Пользователь переключает тему кнопкой в заголовке главного окна: `StyledThemeSwitch` вызывает `SetTheme` и `ThemePreferenceStore.Save`. Выбор хранится локально:

```text
%LOCALAPPDATA%\TimeSchedule\theme.txt
```

Файл содержит Light или Dark; общие проектные данные не затрагиваются. Программный эквивалент действия пользователя (из UI-потока):

```csharp
ThemeManager.SetTheme(ThemeKind.Dark);
ThemePreferenceStore.Save(ThemeKind.Dark);
```

Для временного предпросмотра не вызывайте Save. В обычных окнах повторно загружать или сохранять тему не нужно.

Для изменения общего дизайна:

| Что менять | Где |
|---|---|
| Глобальные цвета фона/текста/кнопок/фокуса/границ | `Theme/ThemeManager.cs`, `ThemePalette.For(ThemeKind)` |
| Общие радиусы, границы, вычисляемые цвета календаря | `Theme/ThemeVisuals.cs` |
| Оформление конкретной категории штатных контролов | `Theme/ThemeBasicControls.cs`, `ThemeDataControls.cs`, `ThemeContainerControls.cs`, `ThemeIndicatorControls.cs` и специализированные адаптеры |
| Геометрия конкретной формы | Её Designer, а не ThemeManager |
| Специальный холст календаря | `Forms/Form1.Theme.cs` и `ThemeVisuals` — только динамика сетки |

Если нужен собственный цвет в Paint, берите его из активной палитры, например `ThemeManager.Palette.Text`, `Surface`, `Grid`, `Accent`. Для собственной отрисовки, не обслуживаемой базовой формой, подписка на `ThemeManager.Changed` должна приводить только к обновлению вида и сниматься при Dispose (или при уничтожении HWND). Не запускайте загрузку данных при переключении темы. Обычное оформление управляется общей темой, а не настройками отдельной формы.

**Важно:** RGB задачи — данные проекта, не цвет интерфейса. Для её изображения используйте `ThemeVisuals.TaskDisplayColor(originalColor)`; не записывайте преобразованный цвет обратно в задачу.

## 5. Тематические диалоги

Обычное сообщение вместо стандартного MessageBox (в UI-потоке):

```csharp
ThemedMessageBox.Show(this, "Укажите имя проекта.", "TimeSchedule",
    MessageBoxButtons.OK, MessageBoxIcon.Information);
```

Выбор каталога:

```csharp
using (var dialog = new fmFolderChoice())
{
    if (dialog.ShowDialog(this) == DialogResult.OK)
    {
        string folder = dialog.SelectedPath;
    }
}
```

При необходимости задайте `InitialDirectory`. Для диалога сообщения сохранены DialogResult и выбор кнопок; отдельные служебные режимы используют нативный MessageBox.

## 6. Контроль перед публикацией изменений

- Сохранить и повторно открыть Designer; изменение геометрии должно проявиться в приложении.
- Проверить светлую/тёмную темы, состояния disabled/focus, ввод и клавиатуру, модальные окна.
- Для новых контролов проверить изменение размера и освобождение ресурсов.
- Не менять бизнес-события, значения, формат файлов и работающие семантические цвета ради оформления.

Для примеров используйте `fmTestControls`, `fmTestLayout`, `fmTestDialog`, доступные через испытательное меню Debug, и Form1 для нижней компоновки. Специальные исключения (главный календарь, окно прогресса, палитра цветов задачи) не следует копировать как шаблон обычной формы.

Рекомендуемое место этого файла: `docs/ThemeControlsGuide.md` в корне репозитория рядом с каталогом `time schedule` и решением `time schedule.sln`. Добавьте ссылку в корневой README.md, если он используется. Руководство храните с кодом и актуализируйте в той же правке, которая меняет описанный API.
