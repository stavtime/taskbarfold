using System.Globalization;
using TaskbarFold.Core.Models;

namespace TaskbarFold.Core.Localization;

/// <summary>
/// Every string the user sees, in English and Russian.
///
/// Plain properties rather than .resx satellites: the application is one self-contained
/// executable with two languages, and a property is free to read, checked by the compiler
/// and usable from XAML through <c>x:Static</c>. Log messages stay in English on purpose,
/// so a log attached to a bug report reads the same whoever sends it.
/// </summary>
public static class Text
{
    /// <summary>
    /// Whether the interface is in Russian. Follows the Windows display language; settable
    /// so tests can pin it.
    /// </summary>
    public static bool IsRussian { get; set; } =
        string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "ru", StringComparison.OrdinalIgnoreCase);

    private static string T(string english, string russian) => IsRussian ? russian : english;

    /// <summary>Picks the Russian plural form: 1 ярлык, 2 ярлыка, 5 ярлыков, 21 ярлык.</summary>
    public static string RussianPlural(int count, string one, string few, string many)
    {
        var lastTwo = Math.Abs(count) % 100;
        var last = lastTwo % 10;

        if (lastTwo is >= 11 and <= 14)
        {
            return many;
        }

        return last switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many,
        };
    }

    private static string Format(string english, string russian, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, T(english, russian), values);

    // -- General ---------------------------------------------------------------------------

    public static string AppName => "TaskbarFold";

    public static string On => T("On", "Вкл.");

    public static string Off => T("Off", "Откл.");

    public static string Clear => T("Clear", "Очистить");

    public static string Reset => T("Reset", "Сбросить");

    public static string Close => T("Close", "Закрыть");

    public static string Search => T("Search", "Поиск");

    // -- Navigation ------------------------------------------------------------------------

    public static string Groups => T("Groups", "Группы");

    public static string NewGroup => T("New group", "Новая группа");

    public static string DuplicateGroup => T("Duplicate group", "Дублировать группу");

    public static string DeleteGroup => T("Delete group", "Удалить группу");

    public static string Preferences => T("Preferences", "Параметры");

    public static string GroupName(int number) => Format("Group {0}", "Группа {0}", number);

    public static string NoGroupsTitle => T("No groups yet", "Групп пока нет");

    public static string NoGroupsBody => T(
        "A group collects several applications behind one taskbar button.",
        "Группа собирает несколько приложений под одной кнопкой на панели задач.");

    public static string CreateFirstGroup => T("Create a group", "Создать группу");

    // -- Group editor ----------------------------------------------------------------------

    public static string GroupNamePlaceholder => T("Group name", "Название группы");

    public static string PinToTaskbar => T("Pin to taskbar", "Закрепить на панели задач");

    public static string PinExplanation => T(
        "Windows does not let applications pin themselves. TaskbarFold prepares the shortcut and opens Explorer with it selected: drag it onto the taskbar, or right-click it and choose Pin to taskbar.",
        "Windows не даёт программам закрепляться самостоятельно. TaskbarFold подготовит ярлык и откроет Проводник с ним: перетащите его на панель задач или нажмите на нём правой кнопкой и выберите «Закрепить на панели задач».");

    public static string Appearance => T("Appearance", "Внешний вид");

    public static string Icon => T("Icon", "Значок");

    public static string EmojiPlaceholder => T("Emoji", "Эмодзи");

    public static string EmojiTooltip => T(
        "Type or paste an emoji. Win + . opens the Windows emoji panel.",
        "Введите или вставьте эмодзи. Win + . открывает панель эмодзи Windows.");

    public static string EmojiHint => T(
        "Pick an emoji, type your own (Win + .), or use an image.",
        "Выберите эмодзи, введите свой (Win + .) или возьмите картинку.");

    public static string ChooseImage => T("Choose image…", "Выбрать картинку…");

    public static string Colour => T("Colour", "Цвет");

    public static string Columns => T("Columns", "Колонки");

    public static string BackgroundOpacity => T("Background opacity", "Непрозрачность фона");

    public static string Preview => T("Preview", "Предпросмотр");

    public static string PreviewEmpty => T("Add a shortcut to see the preview", "Добавьте ярлык, чтобы увидеть предпросмотр");

    public static string Shortcuts => T("Shortcuts", "Ярлыки");

    public static string AddFile => T("Add file…", "Добавить файл…");

    public static string MoveUp => T("Move up", "Выше");

    public static string MoveDown => T("Move down", "Ниже");

    public static string RemoveShortcut => T("Remove from group", "Убрать из группы");

    public static string DropHint => T(
        "Drop programs and shortcuts here from Explorer",
        "Перетащите сюда программы и ярлыки из Проводника");

    public static string AddApplications => T("Installed applications", "Установленные приложения");

    public static string SearchApplications => T("Search applications", "Поиск приложений");

    public static string LoadingApplications => T("Reading the list of installed applications…", "Читаю список установленных приложений…");

    public static string StoreApp => T("Store app", "Приложение из Store");

    public static string DoubleClickToAdd => T("Double-click to add to the group", "Дважды щёлкните, чтобы добавить в группу");

    public static string SelectedShortcut => T("Selected shortcut", "Выбранный ярлык");

    public static string DisplayName => T("Name", "Название");

    public static string Target => T("Target", "Путь");

    public static string Arguments => T("Arguments", "Аргументы");

    public static string WorkingFolder => T("Working folder", "Рабочая папка");

    public static string RunAsAdministrator => T("Run as administrator", "Запускать от имени администратора");

    public static string Hotkey => T("Global hotkey", "Горячая клавиша");

    public static string HotkeyDescription => T(
        "Opens this group anywhere. Click the field and press the combination.",
        "Открывает группу из любого места. Щёлкните поле и нажмите сочетание.");

    public static string HotkeyNotSet => T("Not set", "Не задана");

    public static string NoShortcutsYet => T("No shortcuts yet", "Ярлыков пока нет");

    public static string ShortcutCount(int count) => IsRussian
        ? $"{count} {RussianPlural(count, "ярлык", "ярлыка", "ярлыков")}"
        : count == 1 ? "1 shortcut" : $"{count} shortcuts";

    // -- Preferences -----------------------------------------------------------------------

    public static string SupportDeveloper => T("Support the developer", "Поддержать разработчика");

    public static string SupportDeveloperHint => T(
        "Open the T-Bank donation page in your browser",
        "В браузере откроется страница Т-Банка для донатов");

    public static string Theme => T("Theme", "Тема");

    public static string ThemeDescription => T("Colours of the flyout and this window", "Цвета всплывающего окна и параметров");

    public static string ThemeName(AppTheme theme) => theme switch
    {
        AppTheme.Light => T("Light", "Светлая"),
        AppTheme.Dark => T("Dark", "Тёмная"),
        _ => T("Use system setting", "Как в системе"),
    };

    public static string IconSize => T("Icon size", "Размер значков");

    public static string IconSizeDescription => T("Size of the icons in the flyout", "Размер значков во всплывающем окне");

    public static string ShowLabels => T("Show names under icons", "Подписи под значками");

    public static string CloseOnLaunch => T("Close the flyout after launching", "Закрывать окно после запуска");

    public static string TypeToSearch => T("Type to search inside a group", "Поиск при наборе текста");

    public static string TypeToSearchDescription => T(
        "Typing filters the icons; digits 1–9 launch by position",
        "Набор текста фильтрует значки; цифры 1–9 запускают по порядку");

    public static string StartWithWindows => T("Start with Windows", "Запускать вместе с Windows");

    public static string StartWithWindowsDescription => T(
        "Keeps the first click on a pinned group instant",
        "Чтобы первый щелчок по группе срабатывал сразу");

    public static string Privacy => T("Privacy", "Конфиденциальность");

    public static string UsagePrompt => T("Share usage statistics?", "Отправлять статистику использования?");

    public static string UsageChoiceHint => T(
        "You can change your choice in Preferences.",
        "Выбор можно изменить в параметрах.");

    public static string ShareUsage => T("Share usage statistics", "Отправлять статистику использования");

    public static string UsageDescription => T(
        "With your permission, TaskbarFold sends MindSell its version, installation type, random installation and session IDs, action counts and periodic signals while running. App names, file paths and search text stay on your PC.",
        "С вашего разрешения TaskbarFold передаёт в MindSell версию, тип установки, случайные коды установки и сеанса, счётчики действий и периодический сигнал о работе. Названия приложений, пути к файлам и текст поиска остаются на компьютере.");

    public static string UsageDetails => T("How we use this data", "Как используются данные");

    public static string AllowUsage => T("Allow", "Разрешить");

    public static string DeclineUsage => T("Decline", "Отказаться");

    public static string UsageSaveFailed => T(
        "Could not save your choice. Usage statistics are off for this session. Please try again.",
        "Не удалось сохранить выбор. Отправка статистики отключена до перезапуска. Попробуйте ещё раз.");

    public static string Updates => T("Updates", "Обновления");

    public static string CheckForUpdates => T("Check for updates", "Проверять обновления");

    public static string CheckNow => T("Check now", "Проверить");

    public static string OpenDownloadPage => T("Open the download page", "Открыть страницу загрузки");

    public static string UpdatesManagedByAdministrator => T(
        "Update checking is managed by your administrator.",
        "Проверкой обновлений управляет администратор.");

    public static string VersionLabel(string version) => Format("Version {0}", "Версия {0}", version);

    public static string Checking => T("Checking…", "Проверяю…");

    public static string UpdateAvailable(string version) => Format("Version {0} is available.", "Доступна версия {0}.", version);

    public static string UpToDate => T("You have the latest version.", "У вас последняя версия.");

    public static string UpdateServerUnreachable => T("Could not reach the update server.", "Не удалось связаться с сервером обновлений.");

    // -- Status messages -------------------------------------------------------------------

    public static string SelectGroupFirst => T("Select a group first.", "Сначала выберите группу.");

    public static string AddedShortcuts(int count) => IsRussian
        ? $"{RussianPlural(count, "Добавлен", "Добавлено", "Добавлено")} {ShortcutCount(count)}."
        : count == 1 ? "Added 1 shortcut." : $"Added {count} shortcuts.";

    public static string AddedApplication(string name) => Format("Added {0}.", "Добавлено: {0}.", name);

    public static string InstalledAppsFailed => T(
        "The list of installed applications could not be read.",
        "Не удалось прочитать список установленных приложений.");

    public static string StartupEntryRefused => T(
        "Windows refused to change the startup entry.",
        "Windows не дала изменить автозапуск.");

    public static string SaveFailed => T(
        "Settings could not be saved. Check that %APPDATA% is writable.",
        "Не удалось сохранить настройки. Проверьте, что в %APPDATA% можно писать.");

    public static string ConfigReadOnly => T(
        "Settings cannot be saved because the configuration was written by a newer version of TaskbarFold. Update TaskbarFold to edit it.",
        "Настройки нельзя сохранить: конфигурацию записала более новая версия TaskbarFold. Обновите программу, чтобы её изменить.");

    public static string IconUpdated => T("Icon updated.", "Значок обновлён.");

    public static string HotkeyNeedsModifier => T(
        "A hotkey needs at least one of Ctrl, Alt, Shift or Win.",
        "Сочетание должно включать Ctrl, Alt, Shift или Win.");

    public static string HotkeySet(string gesture) => Format("Hotkey set to {0}.", "Горячая клавиша: {0}.", gesture);

    public static string ChooseIconTitle => T("Choose a group icon", "Выберите значок группы");

    public static string ImageFilter => T("Images|*.png;*.jpg;*.jpeg;*.bmp;*.ico|All files|*.*", "Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.ico|Все файлы|*.*");

    public static string AddShortcutsTitle => T("Add shortcuts", "Добавить ярлыки");

    public static string ProgramsFilter => T(
        "Programs and shortcuts|*.exe;*.lnk;*.url;*.bat;*.cmd|All files|*.*",
        "Программы и ярлыки|*.exe;*.lnk;*.url;*.bat;*.cmd|Все файлы|*.*");

    // -- Pinning ---------------------------------------------------------------------------

    public static string PinReady => T(
        "Drag the highlighted shortcut onto the taskbar, or right-click it and choose “Pin to taskbar”.",
        "Перетащите выделенный ярлык на панель задач или нажмите на нём правой кнопкой и выберите «Закрепить на панели задач».");

    public static string PinOwnLocationUnknown => T(
        "TaskbarFold could not determine its own location.",
        "TaskbarFold не смогла определить, где находится.");

    public static string PinLinkFailed => T("The shortcut file could not be created.", "Не удалось создать файл ярлыка.");

    // -- Flyout ----------------------------------------------------------------------------

    public static string Open => T("Open", "Открыть");

    public static string OpenFileLocation => T("Open file location", "Открыть расположение файла");

    public static string Properties => T("Properties", "Свойства");

    public static string FindAgain => T("Find it again", "Найти заново");

    public static string EmptyGroup => T(
        "This group is empty. Add shortcuts in settings.",
        "Группа пуста. Добавьте ярлыки в параметрах.");

    public static string NotFoundAnywhere(string name) => Format(
        "{0} could not be found anywhere on this PC.", "{0} не найдено на этом компьютере.", name);

    // -- Launching -------------------------------------------------------------------------

    public static string CannotOpenShortcut => T("This shortcut cannot be opened.", "Этот ярлык не открывается.");

    public static string ThisApplication => T("This application", "Это приложение");

    public static string NoLongerInstalled(string name) => Format(
        "{0} is no longer installed at that location.", "{0} больше не установлено по этому пути.", name);

    public static string RefusedToStart(string name) => Format(
        "Windows refused to start {0}. It may need administrator rights.",
        "Windows не дала запустить {0}. Возможно, нужны права администратора.", name);

    public static string NoAssociation(string name) => Format(
        "Windows has no application registered to open {0}.",
        "В Windows нет программы, которая открывает {0}.", name);

    public static string CouldNotStart(string name) => Format("{0} could not be started.", "Не удалось запустить {0}.", name);

    public static string ShortcutHasNoTarget => T(
        "The shortcut has no target and no application ID.",
        "У ярлыка нет ни пути, ни идентификатора приложения.");

    public static string MovedTo(string path) => Format("Moved to {0}.", "Перемещено в {0}.", path);

    public static string NoLongerExists(string path) => Format("{0} no longer exists.", "{0} больше не существует.", path);

    // -- Tray ------------------------------------------------------------------------------

    public static string TraySettings => T("Settings", "Параметры");

    public static string TrayOpenLinksFolder => T("Open the shortcuts folder", "Открыть папку ярлыков");

    public static string TrayRefreshIcons => T("Refresh pinned taskbar icons", "Обновить значки на панели задач");

    public static string TrayExit => T("Exit", "Выход");

    public static string ConfigRecovered => T(
        "Your configuration could not be read and has been reset. The damaged file was kept as a backup.",
        "Не удалось прочитать конфигурацию, она сброшена. Повреждённый файл сохранён как резервная копия.");

    public static string ConfigTooNew => T(
        "This configuration was written by a newer version of TaskbarFold. It has been left untouched.",
        "Конфигурацию записала более новая версия TaskbarFold. Она оставлена без изменений.");

    public static string HotkeysInUse(string names) => Format(
        "These hotkeys are already in use: {0}", "Эти горячие клавиши уже заняты: {0}", names);

    public static string RefreshIconsPrompt => T(
        "Group icons have been rebuilt.\n\nWindows keeps the picture of a button that is already pinned to the taskbar in its own cache and will not reload it on its own. Restarting Explorer applies the new icons immediately; it closes any open Explorer windows.\n\nRestart Explorer now?",
        "Значки групп пересобраны.\n\nWindows хранит картинку уже закреплённой кнопки в своём кэше и сама её не обновляет. Перезапуск Проводника сразу применит новые значки, но закроет открытые окна Проводника.\n\nПерезапустить Проводник сейчас?");

    public static string ExplorerRestartFailed => T(
        "Explorer could not be restarted. Signing out and back in also works.",
        "Не удалось перезапустить Проводник. Можно также выйти из системы и войти снова.");

    public static string UpdateNotification(string version, string? notes, bool clickable)
    {
        var text = UpdateAvailable(version);
        if (!string.IsNullOrWhiteSpace(notes))
        {
            text += " " + notes;
        }

        return clickable ? text + T(" Click to open the download page.", " Нажмите, чтобы открыть страницу загрузки.") : text;
    }

    // -- Emoji palette ---------------------------------------------------------------------

    public static string EmojiName(string key) => key switch
    {
        "Work" => T("Work", "Работа"),
        "Design" => T("Design", "Дизайн"),
        "Games" => T("Games", "Игры"),
        "Tools" => T("Tools", "Инструменты"),
        "Development" => T("Development", "Разработка"),
        "Chat" => T("Chat", "Общение"),
        "Music" => T("Music", "Музыка"),
        "Video" => T("Video", "Видео"),
        "Files" => T("Files", "Файлы"),
        "Photos" => T("Photos", "Фото"),
        "Office" => T("Office", "Офис"),
        "Internet" => T("Internet", "Интернет"),
        "Reading" => T("Reading", "Чтение"),
        "Launch" => T("Launch", "Запуск"),
        "System" => T("System", "Система"),
        "Security" => T("Security", "Безопасность"),
        "Shopping" => T("Shopping", "Покупки"),
        "Favourites" => T("Favourites", "Избранное"),
        "Starred" => T("Starred", "Отмеченное"),
        "Hot" => T("Hot", "Горячее"),
        _ => key,
    };
}
