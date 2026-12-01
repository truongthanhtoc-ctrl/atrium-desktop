using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Atrium.Settings;

public sealed partial class MainWindow
{
    private ComboBox? _stackGroupPicker;
    private Button? _stackGroupAdd, _stackGroupRename, _stackGroupRemove;
    private int _selectedStackGroup = -1;
    private bool _refreshingStackGroups;

    // The selected stack owns the lists below. Creating a group never moves files on disk.
    private StackPanel BuildStackGroupsEditor()
    {
        _stackGroupPicker = new ComboBox { MinWidth = 180, Header = Loc.T("Stack group") };
        _stackGroupPicker.SelectionChanged += (_, _) =>
        {
            if (_refreshingStackGroups) return;
            _selectedStackGroup = _stackGroupPicker.SelectedIndex - 1;
            RefreshStackGroups();
            RefreshStackContents();
        };
        _stackGroupAdd = new Button { Content = Loc.T("New stack…") };
        _stackGroupRename = new Button { Content = Loc.T("Rename…") };
        _stackGroupRemove = new Button { Content = Loc.T("Remove group…") };
        _stackGroupAdd.Click += async (_, _) => await NameStackGroupAsync(create: true);
        _stackGroupRename.Click += async (_, _) => await NameStackGroupAsync(create: false);
        _stackGroupRemove.Click += async (_, _) => await RemoveStackGroupAsync();
        return new StackPanel
        {
            Margin = new Thickness(0, 16, 0, 0),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T("Give each category its own taskbar icon. Choose a group to manage its folders and files."),
                    TextWrapping = TextWrapping.Wrap,
                },
                _stackGroupPicker,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _stackGroupAdd, _stackGroupRename, _stackGroupRemove } },
            },
        };
    }

    private void RefreshStackGroups()
    {
        if (_stackGroupPicker == null) return;
        _refreshingStackGroups = true;
        _selectedStackGroup = Math.Clamp(_selectedStackGroup, -1, CurrentSettings.FolderStackGroups.Count - 1);
        _stackGroupPicker.Items.Clear();
        _stackGroupPicker.Items.Add(Loc.T("Ungrouped"));
        for (int i = 0; i < CurrentSettings.FolderStackGroups.Count; i++)
            _stackGroupPicker.Items.Add($"{i + 1} · {CurrentSettings.FolderStackGroups[i].Name}");
        _stackGroupPicker.SelectedIndex = _selectedStackGroup + 1;
        _stackGroupAdd!.IsEnabled = CurrentSettings.FolderStackGroups.Count < 5;
        _stackGroupRename!.IsEnabled = _stackGroupRemove!.IsEnabled = _selectedStackGroup >= 0;
        _refreshingStackGroups = false;
    }

    private void RefreshStackContents()
    {
        FillStackList(isFile: false);
        FillStackList(isFile: true);
        _stScene?.Refresh();
    }

    private async Task NameStackGroupAsync(bool create)
    {
        var groups = CurrentSettings.FolderStackGroups;
        if ((create && groups.Count >= 5) || (!create && (_selectedStackGroup < 0 || _selectedStackGroup >= groups.Count))) return;
        var input = new TextBox { Header = Loc.T("Group name"), MaxLength = 64, Text = create ? "" : groups[_selectedStackGroup].Name };
        var dialog = new ContentDialog
        {
            Title = Loc.T(create ? "New stack…" : "Rename…"),
            Content = input,
            PrimaryButtonText = Loc.T("Save"),
            CloseButtonText = Loc.T("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = input.Text.Trim().Length > 0,
        };
        input.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = input.Text.Trim().Length > 0;
        if (await AskAsync(dialog) != ContentDialogResult.Primary) return;
        if (create)
        {
            groups.Add(new FolderStackGroup { Name = input.Text.Trim() });
            _selectedStackGroup = groups.Count - 1;
            CurrentSettings.ShowFolderStacks = true;
        }
        else
        {
            groups[_selectedStackGroup].Name = input.Text.Trim();
        }

        RefreshStackGroups();
        RefreshStackContents();
        Changed();
    }

    private async Task RemoveStackGroupAsync()
    {
        var groups = CurrentSettings.FolderStackGroups;
        if (_selectedStackGroup < 0 || _selectedStackGroup >= groups.Count) return;
        var group = groups[_selectedStackGroup];
        var folders = CurrentSettings.FolderStacks.Union(group.Folders, StringComparer.OrdinalIgnoreCase).ToList();
        var files = CurrentSettings.FolderStackFiles.Union(group.Files, StringComparer.OrdinalIgnoreCase).ToList();
        bool room = folders.Count <= 32 && files.Count <= 32;
        var dialog = new ContentDialog
        {
            Title = Loc.T("Remove group…"),
            Content = Loc.T(room ? "Its items will return to Ungrouped. Files on disk stay in place."
                : "Ungrouped is full. Move some items to another group first."),
            PrimaryButtonText = room ? Loc.T("Remove") : "",
            CloseButtonText = Loc.T("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await AskAsync(dialog) != ContentDialogResult.Primary || !room) return;
        CurrentSettings.FolderStacks = folders;
        CurrentSettings.FolderStackFiles = files;
        groups.RemoveAt(_selectedStackGroup);
        _selectedStackGroup = -1;
        RefreshStackGroups();
        RefreshStackContents();
        Changed();
    }

    private DropDownButton StackMoveButton(int index, bool isFile)
    {
        var menu = new MenuFlyout();
        for (int target = -1; target < CurrentSettings.FolderStackGroups.Count; target++)
        {
            if (target == _selectedStackGroup) continue;
            int destination = target;
            var item = new MenuFlyoutItem { Text = target < 0 ? Loc.T("Ungrouped") : CurrentSettings.FolderStackGroups[target].Name };
            var paths = target < 0
                ? (isFile ? CurrentSettings.FolderStackFiles : CurrentSettings.FolderStacks)
                : (isFile ? CurrentSettings.FolderStackGroups[target].Files : CurrentSettings.FolderStackGroups[target].Folders);
            item.IsEnabled = paths.Count < 32 || paths.Contains(StackItems(isFile)[index], StringComparer.OrdinalIgnoreCase);
            item.Click += (_, _) => MoveStackItem(index, isFile, destination);
            menu.Items.Add(item);
        }
        return new DropDownButton { Content = Loc.T("Move to"), Flyout = menu, IsEnabled = menu.Items.Count > 0 };
    }

    private void MoveStackItem(int index, bool isFile, int target)
    {
        var source = StackItems(isFile);
        if (index < 0 || index >= source.Count || target >= CurrentSettings.FolderStackGroups.Count) return;
        var destination = target < 0
            ? (isFile ? CurrentSettings.FolderStackFiles : CurrentSettings.FolderStacks)
            : (isFile ? CurrentSettings.FolderStackGroups[target].Files : CurrentSettings.FolderStackGroups[target].Folders);
        string path = source[index];
        bool exists = destination.Contains(path, StringComparer.OrdinalIgnoreCase);
        if (destination.Count >= 32 && !exists) return;
        if (!exists) destination.Add(path);
        source.RemoveAt(index);
        RefreshStackContents();
        Changed();
    }
}
