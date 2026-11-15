using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskbarFold.App.Services;
using TaskbarFold.Core.Models;
using TaskbarFold.Core.Services;
using TaskbarFold.Core.Localization;

namespace TaskbarFold.App.ViewModels;

/// <summary>Backs one group's flyout. Kept alive between showings so opening is instant.</summary>
public sealed partial class FlyoutViewModel : ObservableObject
{
    private readonly IconCache _iconCache;
    private readonly ShortcutResolver _resolver;
    private readonly Launcher _launcher;
    private readonly Action _requestClose;
    private readonly Action _persistOrder;

    /// <summary>Searches for moved applications still under way, by shortcut id.</summary>
    private readonly Dictionary<Guid, Task<bool>> _repairs = [];

    /// <summary>
    /// How long built tiles are reused. Past this they are rebuilt once, which is how an
    /// application update that changed its icon eventually shows up.
    /// </summary>
    private static readonly TimeSpan TileReuseLimit = TimeSpan.FromMinutes(5);

    /// <summary>What the current tiles were built from; see <see cref="TileKey"/>.</summary>
    private string? _tilesBuiltFrom;

    private long _tilesBuiltAt;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private int _columns = 5;

    [ObservableProperty]
    private double _iconSize = 48;

    [ObservableProperty]
    private bool _showLabels = true;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private Brush _background = Brushes.Transparent;

    public FlyoutViewModel(
        Group group,
        IconCache iconCache,
        ShortcutResolver resolver,
        Launcher launcher,
        Action requestClose,
        Action persistOrder)
    {
        Group = group ?? throw new ArgumentNullException(nameof(group));
        _iconCache = iconCache ?? throw new ArgumentNullException(nameof(iconCache));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _requestClose = requestClose ?? throw new ArgumentNullException(nameof(requestClose));
        _persistOrder = persistOrder ?? throw new ArgumentNullException(nameof(persistOrder));
    }

    public Group Group { get; private set; }

    /// <summary>Tiles currently on screen, already filtered by the search text.</summary>
    public ObservableCollection<ShortcutItemViewModel> VisibleItems { get; } = [];

    /// <summary>Every tile, in the group's own order.</summary>
    public List<ShortcutItemViewModel> AllItems { get; } = [];

    /// <summary>Whether launching an application also dismisses the flyout.</summary>
    public bool CloseOnLaunch { get; set; } = true;

    /// <summary>Whether typing a letter opens the filter box.</summary>
    public bool TypeToSearch { get; set; } = true;

    /// <summary>Raised when a launch failed after the flyout had already been dismissed for it.</summary>
    public event EventHandler? LaunchFailed;

    /// <summary>
    /// Prepares the tiles for showing. When the group has not changed since the last time,
    /// the existing tiles and their decoded icons are kept: rebuilding them on every opening
    /// cost most of the time between the click and the flyout.
    /// </summary>
    public void Load(Group group, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(settings);

        var sameShortcuts = ReferenceEquals(group, Group) &&
                            AllItems.Select(i => i.Model).SequenceEqual(group.Shortcuts);

        Group = group;
        Title = group.Name;
        Columns = group.Columns;
        IconSize = settings.IconSize;
        ShowLabels = settings.ShowLabels;
        CloseOnLaunch = settings.CloseOnLaunch;
        TypeToSearch = settings.TypeToSearch;
        Background = BuildBackground(group);
        ErrorMessage = null;
        SearchText = string.Empty;

        var key = TileKey(group);
        var reusable = sameShortcuts &&
                       key == _tilesBuiltFrom &&
                       Environment.TickCount64 - _tilesBuiltAt < TileReuseLimit.TotalMilliseconds;

        if (!reusable)
        {
            AllItems.Clear();

            foreach (var shortcut in group.Shortcuts)
            {
                var item = new ShortcutItemViewModel(shortcut);
                item.LoadIcon(_iconCache.GetOrCreate(group.Id, shortcut));
                AllItems.Add(item);
            }

            _tilesBuiltFrom = key;
            _tilesBuiltAt = Environment.TickCount64;
        }

        // Whether a target still exists can change between openings without the group
        // changing, so this part is redone every time. It is a file check per tile.
        foreach (var item in AllItems)
        {
            var resolution = _resolver.Check(item.Model);
            item.ApplyResolution(resolution);

            if (resolution.State == ShortcutState.Missing && !_resolver.RecentlyMissed(item.Model))
            {
                _ = RepairAsync(item.Model, ignoreRecentMiss: false);
            }
        }

        ApplyFilter();
    }

    /// <summary>Everything about the shortcuts that a tile displays or launches.</summary>
    private static string TileKey(Group group) => string.Join(
        '\u001f',
        group.Shortcuts.Select(s => $"{s.Id}|{s.DisplayName}|{s.Target}|{s.AppUserModelId}|{s.IconPath}"));

    /// <summary>
    /// Looks for a moved application off the UI thread and, when it turns up, records the
    /// new path. An update that moves an executable therefore costs one search rather
    /// than one on every opening of the flyout. Returns true when the shortcut was repaired.
    /// </summary>
    private Task<bool> RepairAsync(Shortcut shortcut, bool ignoreRecentMiss)
    {
        if (_repairs.TryGetValue(shortcut.Id, out var running))
        {
            return running;
        }

        var repair = SearchAndRebindAsync(shortcut, ignoreRecentMiss);
        if (!repair.IsCompleted)
        {
            _repairs[shortcut.Id] = repair;
        }

        return repair;
    }

    private async Task<bool> SearchAndRebindAsync(Shortcut shortcut, bool ignoreRecentMiss)
    {
        try
        {
            var resolution = await Task.Run(() => _resolver.Resolve(shortcut, ignoreRecentMiss));

            // The search can take a while, and the group is not frozen in the meantime:
            // don't overwrite a path the user has just edited, or resurrect a removed entry.
            if (!Group.Shortcuts.Contains(shortcut) ||
                _resolver.Check(shortcut).State != ShortcutState.Missing ||
                !ShortcutResolver.TryRebind(shortcut, resolution))
            {
                return false;
            }

            Log.Info($"'{shortcut.DisplayName}' was found at its new location: {shortcut.Target}");
            _persistOrder();

            var icon = await Task.Run(() => _iconCache.GetOrCreate(Group.Id, shortcut));

            // Look the tile up only now: the flyout may have been reopened during the search,
            // and every opening builds new tiles.
            if (AllItems.Find(i => i.Model == shortcut) is { } item)
            {
                item.ApplyResolution(_resolver.Check(shortcut));
                item.LoadIcon(icon);
                ErrorMessage = null;
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not search for '{shortcut.DisplayName}': {ex.Message}");
            return false;
        }
        finally
        {
            _repairs.Remove(shortcut.Id);
        }
    }

    private static Brush BuildBackground(Group group)
    {
        try
        {
            var converted = ColorConverter.ConvertFromString(group.Background);
            if (converted is Color color)
            {
                var brush = new SolidColorBrush(
                    Color.FromArgb((byte)Math.Round(group.Opacity * 255), color.R, color.G, color.B));
                brush.Freeze();
                return brush;
            }
        }
        catch (FormatException)
        {
        }

        var fallback = new SolidColorBrush(Color.FromArgb(235, 31, 31, 31));
        fallback.Freeze();
        return fallback;
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var visible = new List<ShortcutItemViewModel>(AllItems.Count);

        var ordinal = 1;
        foreach (var item in AllItems)
        {
            item.IsVisible = item.Matches(SearchText);
            if (!item.IsVisible)
            {
                continue;
            }

            // Numbering follows what is on screen, so pressing 2 after typing always
            // launches the second tile the user can actually see.
            item.Ordinal = ordinal++;
            item.IsSelected = false;
            visible.Add(item);
        }

        // Clearing and refilling the collection makes the ItemsControl throw away and
        // recreate every tile's visuals, so leave it alone when nothing would change.
        if (!VisibleItems.SequenceEqual(visible))
        {
            VisibleItems.Clear();
            foreach (var item in visible)
            {
                VisibleItems.Add(item);
            }
        }

        if (VisibleItems.Count > 0)
        {
            VisibleItems[0].IsSelected = true;
        }

        IsEmpty = AllItems.Count == 0;
    }

    /// <summary>Moves selection by a grid step. Returns the newly selected tile.</summary>
    public ShortcutItemViewModel? MoveSelection(int delta)
    {
        if (VisibleItems.Count == 0)
        {
            return null;
        }

        var current = VisibleItems.ToList().FindIndex(i => i.IsSelected);
        if (current < 0)
        {
            current = 0;
        }

        var next = Math.Clamp(current + delta, 0, VisibleItems.Count - 1);

        foreach (var item in VisibleItems)
        {
            item.IsSelected = false;
        }

        VisibleItems[next].IsSelected = true;
        return VisibleItems[next];
    }

    public ShortcutItemViewModel? SelectedItem => VisibleItems.FirstOrDefault(i => i.IsSelected);

    [RelayCommand]
    public void Launch(ShortcutItemViewModel? item) => LaunchWhenReady(item, forceAsAdmin: false);

    /// <summary>
    /// Async void so that an unexpected failure still reaches the application's dispatcher
    /// handler and the log. With nothing to wait for it finishes before returning.
    /// </summary>
    private async void LaunchWhenReady(ShortcutItemViewModel? item, bool forceAsAdmin)
    {
        if (item is null)
        {
            return;
        }

        // Clicked while its new location is still being looked for: wait for the answer
        // instead of reporting as gone an application that is about to be found.
        if (_repairs.TryGetValue(item.Id, out var repair))
        {
            await repair;
        }

        // Get out of the way first: starting a process through the shell can take a good
        // fraction of a second, and the flyout lingering on screen for it reads as lag.
        var closeFirst = CloseOnLaunch;
        if (closeFirst)
        {
            _requestClose();
        }

        var result = _launcher.Launch(item.Model, forceAsAdmin);

        if (!result.Success)
        {
            // Come back and explain, rather than vanishing and leaving the user guessing.
            if (closeFirst)
            {
                LaunchFailed?.Invoke(this, EventArgs.Empty);
            }

            ErrorMessage = result.Message;
            item.ApplyResolution(_resolver.Check(item.Model));
        }
    }

    /// <summary>Launches the tile carrying the given on-screen number, if there is one.</summary>
    public bool LaunchByOrdinal(int ordinal)
    {
        var item = VisibleItems.FirstOrDefault(i => i.Ordinal == ordinal);
        if (item is null)
        {
            return false;
        }

        Launch(item);
        return true;
    }

    [RelayCommand]
    private void Close() => _requestClose();

    /// <summary>
    /// Reorders a tile by drag and drop and writes the new order back to the model.
    /// Reordering in the flyout itself is the whole reason this exists — going through a
    /// settings window to move an icon one place left is the kind of friction that stops
    /// people from curating their groups at all.
    /// </summary>
    public void Reorder(ShortcutItemViewModel moved, int targetIndex)
    {
        ArgumentNullException.ThrowIfNull(moved);

        var from = AllItems.IndexOf(moved);
        if (from < 0)
        {
            return;
        }

        var to = Math.Clamp(targetIndex, 0, AllItems.Count - 1);
        if (from == to)
        {
            return;
        }

        AllItems.RemoveAt(from);
        AllItems.Insert(to, moved);

        Group.Shortcuts.Clear();
        Group.Shortcuts.AddRange(AllItems.Select(i => i.Model));

        ApplyFilter();
        _persistOrder();
    }

    /// <summary>Re-resolves a broken shortcut and keeps the fix if one was found.</summary>
    [RelayCommand]
    public async Task Rebind(ShortcutItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        if (!await RepairAsync(item.Model, ignoreRecentMiss: true))
        {
            ErrorMessage = Text.NotFoundAnywhere(item.DisplayName);
        }
    }

    [RelayCommand]
    public void RunAsAdmin(ShortcutItemViewModel? item) => LaunchWhenReady(item, forceAsAdmin: true);

    [RelayCommand]
    public void OpenFileLocation(ShortcutItemViewModel? item)
    {
        if (item?.Model.Target is not { Length: > 0 } target)
        {
            return;
        }

        Launcher.RevealInExplorer(target);
        _requestClose();
    }

    [RelayCommand]
    public void ShowProperties(ShortcutItemViewModel? item)
    {
        if (item?.Model.Target is not { Length: > 0 } target)
        {
            return;
        }

        Launcher.ShowFileProperties(target);
        _requestClose();
    }

    [RelayCommand]
    public void RemoveFromGroup(ShortcutItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        AllItems.Remove(item);
        Group.Shortcuts.Remove(item.Model);
        _iconCache.Evict(Group.Id, item.Id);
        ApplyFilter();
        _persistOrder();
    }
}
