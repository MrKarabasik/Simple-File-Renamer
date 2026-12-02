using System.Globalization;

namespace SimpleFileRenamer;

internal sealed record UiString(string Russian, string English)
{
    internal static CultureInfo Culture { get; set; } = CultureInfo.CurrentUICulture;
    internal string Value => Culture.TwoLetterISOLanguageName == "ru" ? Russian : English;

    internal string Format(params object[] values) => string.Format(Culture, Value, values);
}

internal static class UiText
{
    internal static readonly UiString ChooseFolder = new("Выбрать папку…", "Choose folder…");
    internal static readonly UiString AddFiles = new("Добавить файлы…", "Add files…");
    internal static readonly UiString DropHint = new("Или перетащите папку и файлы в окно", "Or drop a folder or files here");
    internal static readonly UiString View = new("Вид", "View");
    internal static readonly UiString Language = new("Язык", "Language");
    internal static readonly UiString ExtraLargeTiles = new("Огромная плитка", "Extra large tiles");
    internal static readonly UiString LargeTiles = new("Крупная плитка", "Large tiles");
    internal static readonly UiString MediumTiles = new("Обычная плитка", "Medium tiles");
    internal static readonly UiString SmallTiles = new("Мелкая плитка", "Small tiles");
    internal static readonly UiString List = new("Таблица", "Table");
    internal static readonly UiString Files = new("Файлы", "Files");
    internal static readonly UiString CurrentName = new("Текущее имя", "Current name");
    internal static readonly UiString NewName = new("Новое имя", "New name");
    internal static readonly UiString Status = new("Состояние", "Status");
    internal static readonly UiString ToggleAllFiles = new("Отметить все файлы или снять отметки", "Check or uncheck all files");
    internal static readonly UiString SelectAll = new("Выбрать все", "Select all");
    internal static readonly UiString ClearSelection = new("Снять выбор", "Clear selection");
    internal static readonly UiString ClearList = new("Очистить список", "Clear list");
    internal static readonly UiString Preview = new("Просмотр", "Preview");
    internal static readonly UiString PreviewHint = new("Открыть выделенный файл. Двойной щелчок или Enter.", "Open the highlighted file. You can also double-click it or press Enter.");
    internal static readonly UiString Match = new("Совпадение", "Match");
    internal static readonly UiString MatchPlaceholder = new("Необязательно", "Optional");
    internal static readonly UiString FileName = new("Имя файла", "File name");
    internal static readonly UiString NamePlaceholder = new("Новое имя или шаблон", "New name or pattern");
    internal static readonly UiString ReplaceExtension = new("Замена расширения", "Replace extension");
    internal static readonly UiString InsertCurrentName = new("Текущее название", "Insert current name");
    internal static readonly UiString NumberDown = new("Нумерация сверху вниз", "Number from top to bottom");
    internal static readonly UiString NumberUp = new("Нумерация снизу вверх", "Number from bottom to top");
    internal static readonly UiString NumberDownHint = new("Сверху вниз ($NN). Число букв N задаёт разрядность.", "Number from top to bottom ($NN). Add more N letters for more digits.");
    internal static readonly UiString NumberUpHint = new("Снизу вверх ($nn). Число букв n задаёт разрядность.", "Number from bottom to top ($nn). Add more n letters for more digits.");
    internal static readonly UiString StartAt = new("Начать отсчёт с", "Start counting from");
    internal static readonly UiString NameTagHint = new("Если в поле «Имя файла» задан тег текущего значения ($&$&), то поле «Совпадение» не учитывается.", "When File name contains the current name tag ($&$&), the Match field is ignored.");
    internal static readonly UiString Rename = new("Переименовать", "Rename");

    internal static readonly UiString PickFolderTitle = new("Выберите папку с файлами", "Choose a folder containing files");
    internal static readonly UiString PickFilesTitle = new("Добавить файлы", "Add files");
    internal static readonly UiString AllFiles = new("Все файлы (*.*)", "All files (*.*)");
    internal static readonly UiString ImportFailed = new("Не удалось добавить файлы", "Could not add files");
    internal static readonly UiString SelectForPreview = new("Выделите файл для просмотра.", "Select a file to preview.");
    internal static readonly UiString PhotoTitle = new("Просмотр — {0}", "Preview — {0}");
    internal static readonly UiString LoadingImage = new("Загрузка изображения…", "Loading image…");
    internal static readonly UiString NoImage = new("Для этого файла нет изображения", "No preview available for this file");
    internal static readonly UiString ImageDescription = new("Превью {0}", "Preview of {0}");

    internal static readonly UiString Skipped = new("Пропуск", "Skipped");
    internal static readonly UiString Waiting = new("Введите шаблон", "Enter a pattern");
    internal static readonly UiString NoMatch = new("Нет совпадения", "No match");
    internal static readonly UiString Unchanged = new("Без изменений", "Unchanged");
    internal static readonly UiString Ready = new("К переименованию", "Ready to rename");
    internal static readonly UiString SelectedCount = new("Выбрано {0} из {1}", "{0} of {1} selected");
    internal static readonly UiString InvalidCount = new("Исправьте имена: {0}", "Names to fix: {0}");
    internal static readonly UiString ReadyCount = new("К переименованию: {0}", "Ready to rename: {0}");
    internal static readonly UiString RenameCount = new("Переименовано файлов: {0}", "Files renamed: {0}");
    internal static readonly UiString NothingToRename = new("Нет файлов для переименования.", "No files to rename.");
    internal static readonly UiString FixStatus = new("Исправьте ошибки, указанные в столбце «Состояние».", "Fix the errors shown in the Status column.");
    internal static readonly UiString FixNames = new("Исправьте имена, отмеченные в списке.", "Fix the names marked in the list.");
    internal static readonly UiString RenameFailed = new("Не удалось завершить переименование", "Could not finish renaming");
    internal static readonly UiString EmptyName = new("Пустое имя файла", "File name is empty");
    internal static readonly UiString LongName = new("Слишком длинное имя файла", "File name is too long");
    internal static readonly UiString InvalidCharacter = new("Недопустимый символ в имени", "Invalid character in file name");
    internal static readonly UiString InvalidEnding = new("Точка или пробел в конце имени", "File name ends with a period or space");
    internal static readonly UiString ReservedName = new("Служебное имя Windows", "Reserved Windows file name");
    internal static readonly UiString Options = new("Параметры", "Options");
    internal static readonly UiString Theme = new("Тема", "Theme");
    internal static readonly UiString SystemTheme = new("Системная", "System");
    internal static readonly UiString LightTheme = new("Светлая", "Light");
    internal static readonly UiString DarkTheme = new("Тёмная", "Dark");
    internal static readonly UiString About = new("О программе", "About");
    internal static readonly UiString VersionLabel = new("Версия {0}", "Version {0}");
    internal static readonly UiString Summary = new("Групповое переименование файлов с предпросмотром. Выберите файлы, задайте шаблон имени или нумерацию и проверьте результат.", "Batch rename files with a preview. Select files, enter a name pattern or counter, and review the result.");
    internal static readonly UiString Numbering = new("Нумерация", "Numbering");
    internal static readonly UiString TagGuide = new("Теги в поле «Имя файла»", "Tags in the File name field");
    internal static readonly UiString TagName = new("Подставляет текущее имя без расширения. Тег можно повторять. Если он есть в шаблоне, поле «Совпадение» игнорируется.", "Inserts the current name without its extension. You can repeat this tag. When present, it overrides Match.");
    internal static readonly UiString TagDown = new("Нумерует выбранные файлы сверху вниз.", "Numbers the selected files from top to bottom.");
    internal static readonly UiString TagUp = new("Нумерует выбранные файлы снизу вверх.", "Numbers the selected files from bottom to top.");
    internal static readonly UiString Digits = new("Число букв задаёт минимум цифр. При старте с 1 получатся $N → 1, $NN → 01, $NNN → 001. Для n правило такое же.", "The number of letters sets the minimum width. Starting at 1 gives $N → 1, $NN → 01, $NNN → 001. Lowercase n works the same way.");
    internal static readonly UiString StartAndMatch = new("Начало отсчёта задаётся в поле «Начать отсчёт с». В поле «Совпадение» теги считаются обычным текстом.", "Choose the first number in Start counting from. Tags in Match are treated as plain text.");
    internal static readonly UiString Repository = new("Репозиторий на GitHub", "GitHub repository");
    internal static readonly UiString Close = new("Закрыть", "Close");
    internal static readonly UiString EmptyTitle = new("Перетащите файлы или папку сюда", "Drop files or a folder here");
    internal static readonly UiString EmptyHint = new("или нажмите «Добавить файлы»", "or click Add files");
    internal static readonly UiString Splitter = new("Ширина панелей. Двойной щелчок — исходная ширина.", "Pane width. Double-click to restore the default width.");
}
