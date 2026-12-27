using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.App.Views;

public sealed partial class ProductivityPage : Page
{
    private readonly ICommandPaletteService? _commandPalette;
    private readonly IQuickNotesService? _quickNotes;
    private readonly IWorkspaceManager? _workspaceManager;
    private readonly IAppDockService? _appDockService;

    private readonly DispatcherQueueTimer _noteAutosaveTimer;

    private IReadOnlyList<CommandPaletteEntry> _currentCommandResults = [];
    private IReadOnlyList<QuickNoteItem> _visibleNotes = [];
    private IReadOnlyList<WorkspaceDefinition> _visibleWorkspaces = [];
    private IReadOnlyList<ThemeManifest> _themes = [];

    private QuickNoteItem? _activeNote;
    private string? _editingWorkspaceId;
    private bool _isBinding;
    private bool _isNoteDirty;

    public ProductivityPage()
    {
        _commandPalette = App.Services.ResolvePhaseService<ICommandPaletteService>();
        _quickNotes = App.Services.ResolvePhaseService<IQuickNotesService>();
        _workspaceManager = App.Services.ResolvePhaseService<IWorkspaceManager>();
        _appDockService = App.Services.ResolvePhaseService<IAppDockService>();

        InitializeComponent();

        _noteAutosaveTimer = DispatcherQueue.CreateTimer();
        _noteAutosaveTimer.Interval = TimeSpan.FromMilliseconds(450);
        _noteAutosaveTimer.IsRepeating = false;
        _noteAutosaveTimer.Tick += async (_, _) => await SaveActiveNoteAsync(isAutosave: true);

        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        SubscribeEvents();
        await InitializePageDataAsync();
    }

    private async void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        _noteAutosaveTimer.Stop();
        if (_isNoteDirty && _activeNote is not null && _quickNotes is not null)
        {
            await SaveActiveNoteAsync(isAutosave: true);
        }

        UnsubscribeEvents();
    }

    private void SubscribeEvents()
    {
        if (_quickNotes is not null)
        {
            _quickNotes.NotesChanged += OnQuickNotesChanged;
        }

        if (_appDockService is not null)
        {
            _appDockService.ConfigChanged += OnDockConfigChanged;
        }

        App.Services.DynamicIslandService.ClipboardMonitor.HistoryChanged += OnExternalDataChanged;
        App.Services.ActivityEngine.ActivitiesChanged += OnExternalDataChanged;
        App.Services.ThemeEngine.ActiveThemeChanged += OnThemeChanged;
    }

    private void UnsubscribeEvents()
    {
        if (_quickNotes is not null)
        {
            _quickNotes.NotesChanged -= OnQuickNotesChanged;
        }

        if (_appDockService is not null)
        {
            _appDockService.ConfigChanged -= OnDockConfigChanged;
        }

        App.Services.DynamicIslandService.ClipboardMonitor.HistoryChanged -= OnExternalDataChanged;
        App.Services.ActivityEngine.ActivitiesChanged -= OnExternalDataChanged;
        App.Services.ThemeEngine.ActiveThemeChanged -= OnThemeChanged;
    }

    private void OnQuickNotesChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            RefreshNotesList(preserveEditorIfSameId: true);
            RefreshCommandPaletteResults();
        });
    }

    private void OnDockConfigChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            BindDockConfig();
            RefreshCommandPaletteResults();
        });
    }

    private void OnExternalDataChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(RefreshCommandPaletteResults);

    private void OnThemeChanged(object? sender, ThemeManifest e) =>
        DispatcherQueue.TryEnqueue(RefreshCommandPaletteResults);

    private async Task InitializePageDataAsync()
    {
        UpdateServiceRegistrationBanner();

        _themes = await App.Services.ThemeEngine.GetAllThemesAsync();
        _isBinding = true;
        try
        {
            WorkspaceThemeCombo.ItemsSource = _themes;
            WorkspaceThemeCombo.SelectedItem = _themes.FirstOrDefault(t =>
                string.Equals(t.Id, App.Services.ThemeEngine.ActiveTheme.Id, StringComparison.OrdinalIgnoreCase))
                ?? _themes.FirstOrDefault();
        }
        finally
        {
            _isBinding = false;
        }

        if (_quickNotes is not null)
        {
            await _quickNotes.LoadAsync();
            RefreshNotesList(preserveEditorIfSameId: false);
        }
        else
        {
            SetNotesSectionEnabled(false);
        }

        if (_workspaceManager is not null)
        {
            await _workspaceManager.LoadAsync();
            RefreshWorkspacesList();
        }
        else
        {
            SetWorkspacesSectionEnabled(false);
        }

        if (_appDockService is not null)
        {
            await _appDockService.LoadAsync();
            BindDockConfig();
            SyncDockWindowVisibility(_appDockService.Config.IsEnabled);
        }
        else
        {
            SetDockSectionEnabled(false);
        }

        if (_commandPalette is not null)
        {
            RefreshCommandPaletteResults();
        }
        else
        {
            SetCommandPaletteEnabled(false);
        }
    }

    private void UpdateServiceRegistrationBanner()
    {
        var missing = new List<string>();
        if (_commandPalette is null) missing.Add(nameof(ICommandPaletteService));
        if (_quickNotes is null) missing.Add(nameof(IQuickNotesService));
        if (_workspaceManager is null) missing.Add(nameof(IWorkspaceManager));
        if (_appDockService is null) missing.Add(nameof(IAppDockService));

        if (missing.Count == 0)
        {
            ServiceUnavailableBanner.IsOpen = false;
        }
        else
        {
            ServiceUnavailableBanner.IsOpen = true;
            ServiceUnavailableBanner.Message =
                $"Unregistered service(s): {string.Join(", ", missing)}. Controls for unavailable services are disabled gracefully.";
        }
    }

    private void SetCommandPaletteEnabled(bool enabled)
    {
        CommandSearchBox.IsEnabled = enabled;
        CommandCategoryFilterCombo.IsEnabled = enabled;
        RunTopCommandButton.IsEnabled = enabled;
        CommandStatusText.Text = enabled ? string.Empty : "ICommandPaletteService is not registered.";
    }

    private void SetNotesSectionEnabled(bool enabled)
    {
        NewNoteButton.IsEnabled = enabled;
        NotesSearchBox.IsEnabled = enabled;
        NoteTitleBox.IsEnabled = enabled;
        NoteCategoryBox.IsEnabled = enabled;
        NotePinToggle.IsEnabled = enabled;
        NoteContentBox.IsEnabled = enabled;
        SaveNoteNowButton.IsEnabled = enabled;
        DeleteSelectedNoteButton.IsEnabled = enabled;
        NoteStatusText.Text = enabled ? string.Empty : "IQuickNotesService is not registered.";
    }

    private void SetWorkspacesSectionEnabled(bool enabled)
    {
        NewWorkspaceButton.IsEnabled = enabled;
        WorkspaceNameBox.IsEnabled = enabled;
        WorkspaceThemeCombo.IsEnabled = enabled;
        WorkspaceDescBox.IsEnabled = enabled;
        WorkspaceTargetsBox.IsEnabled = enabled;
        WorkspaceFoldersBox.IsEnabled = enabled;
        SaveWorkspaceButton.IsEnabled = enabled;
        ActivateSelectedWorkspaceButton.IsEnabled = enabled;
        WorkspaceStatusText.Text = enabled ? string.Empty : "IWorkspaceManager is not registered.";
    }

    private void SetDockSectionEnabled(bool enabled)
    {
        DockEnabledToggle.IsEnabled = enabled;
        DockPositionCombo.IsEnabled = enabled;
        DockIconSizeSlider.IsEnabled = enabled;
        DockOpacitySlider.IsEnabled = enabled;
        DockRunningIndicatorsToggle.IsEnabled = enabled;
        DockAppLabelBox.IsEnabled = enabled;
        DockAppTargetBox.IsEnabled = enabled;
        DockAppGlyphCombo.IsEnabled = enabled;
        PinDockAppButton.IsEnabled = enabled;
        DockStatusText.Text = enabled ? string.Empty : "IAppDockService is not registered.";
    }

    // ─── Command Palette ────────────────────────────────────────────────────────────────────────

    private void RefreshCommandPaletteResults()
    {
        if (_commandPalette is null)
        {
            return;
        }

        var query = CommandSearchBox.Text ?? string.Empty;
        var rawResults = _commandPalette.Search(query, 40);

        var selectedTag = (CommandCategoryFilterCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "All";
        if (!string.Equals(selectedTag, "All", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse<CommandItemCategory>(selectedTag, out var category))
        {
            rawResults = rawResults.Where(r => r.Category == category).ToList();
        }

        _currentCommandResults = rawResults.Take(25).ToList();
        CommandResultsList.ItemsSource = _currentCommandResults;
        RenderRecentQueryChips();

        if (_currentCommandResults.Count == 0)
        {
            CommandStatusText.Text = "No matching commands found.";
        }
        else if (string.IsNullOrWhiteSpace(CommandStatusText.Text) || CommandStatusText.Text.EndsWith("result(s).", StringComparison.Ordinal) || CommandStatusText.Text == "No matching commands found.")
        {
            CommandStatusText.Text = $"Showing {_currentCommandResults.Count} result(s).";
        }
    }

    private void RenderRecentQueryChips()
    {
        RecentQueriesPanel.Children.Clear();
        if (_commandPalette is null)
        {
            return;
        }

        var recent = _commandPalette.RecentQueries.Take(6).ToList();
        if (recent.Count == 0)
        {
            RecentQueriesPanel.Children.Add(new TextBlock
            {
                Text = "None yet",
                Style = (Style)Application.Current.Resources["StudioCaptionStyle"]
            });
            return;
        }

        foreach (var q in recent)
        {
            var btn = new Button
            {
                Content = q,
                Padding = new Thickness(8, 2, 8, 2),
                FontSize = 11.5
            };
            btn.Click += (_, _) =>
            {
                CommandSearchBox.Text = q;
                CommandSearchBox.SelectionStart = q.Length;
            };
            RecentQueriesPanel.Children.Add(btn);
        }
    }

    private void CommandSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        RefreshCommandPaletteResults();
    }

    private void CommandCategoryFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        RefreshCommandPaletteResults();
    }

    private async void CommandSearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            var target = CommandResultsList.SelectedItem as CommandPaletteEntry ?? _currentCommandResults.FirstOrDefault();
            if (target is not null)
            {
                await ExecuteCommandEntryAsync(target);
            }
        }
    }

    private async void RunTopCommand_Click(object sender, RoutedEventArgs e)
    {
        var target = CommandResultsList.SelectedItem as CommandPaletteEntry ?? _currentCommandResults.FirstOrDefault();
        if (target is not null)
        {
            await ExecuteCommandEntryAsync(target);
        }
    }

    private async void CommandResultsList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (CommandResultsList.SelectedItem is CommandPaletteEntry entry)
        {
            await ExecuteCommandEntryAsync(entry);
        }
    }

    private async void RunCommandItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            var entry = fe.DataContext as CommandPaletteEntry
                        ?? (fe.Tag is string id ? _currentCommandResults.FirstOrDefault(r => r.Id == id) : null);
            if (entry is not null)
            {
                await ExecuteCommandEntryAsync(entry);
            }
        }
    }

    private async Task ExecuteCommandEntryAsync(CommandPaletteEntry entry)
    {
        if (_commandPalette is null)
        {
            return;
        }

        if (entry.Category == CommandItemCategory.Clipboard && !string.IsNullOrEmpty(entry.ExecutionTarget))
        {
            try
            {
                var pkg = new DataPackage();
                pkg.SetText(entry.ExecutionTarget);
                Clipboard.SetContent(pkg);
            }
            catch
            {
                // Ignore clipboard lock errors; service still promotes snippet.
            }
        }

        var (success, message) = await _commandPalette.ExecuteCommandAsync(entry);
        CommandStatusText.Text = success ? $"✓ {message}" : $"⚠ {message}";

        if (success && entry.Category == CommandItemCategory.Note)
        {
            var noteId = entry.ExecutionTarget ?? entry.Id.Replace("note:", string.Empty, StringComparison.OrdinalIgnoreCase);
            var matchedNote = _visibleNotes.FirstOrDefault(n => string.Equals(n.Id, noteId, StringComparison.OrdinalIgnoreCase));
            if (matchedNote is not null)
            {
                NotesListView.SelectedItem = matchedNote;
            }
        }

        RefreshCommandPaletteResults();
    }

    // ─── Quick Notes ────────────────────────────────────────────────────────────────────────────

    private void RefreshNotesList(bool preserveEditorIfSameId)
    {
        if (_quickNotes is null)
        {
            return;
        }

        var prevId = _activeNote?.Id;
        var query = NotesSearchBox.Text ?? string.Empty;
        _visibleNotes = _quickNotes.Search(query);

        _isBinding = true;
        try
        {
            NotesListView.ItemsSource = _visibleNotes;

            QuickNoteItem? toSelect = null;
            if (!string.IsNullOrWhiteSpace(prevId))
            {
                toSelect = _visibleNotes.FirstOrDefault(n => string.Equals(n.Id, prevId, StringComparison.OrdinalIgnoreCase));
            }

            toSelect ??= _visibleNotes.FirstOrDefault();
            NotesListView.SelectedItem = toSelect;

            if (!preserveEditorIfSameId || !string.Equals(prevId, toSelect?.Id, StringComparison.OrdinalIgnoreCase))
            {
                LoadNoteIntoEditor(toSelect);
            }
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void LoadNoteIntoEditor(QuickNoteItem? note)
    {
        _activeNote = note;
        _isNoteDirty = false;
        _noteAutosaveTimer.Stop();

        var wasBinding = _isBinding;
        _isBinding = true;
        try
        {
            if (note is null)
            {
                NoteTitleBox.Text = string.Empty;
                NoteCategoryBox.Text = "General";
                NotePinToggle.IsOn = false;
                NoteContentBox.Text = string.Empty;
                NoteStatusText.Text = "Click '+ New Note' to create your first note.";
                SaveNoteNowButton.IsEnabled = false;
                DeleteSelectedNoteButton.IsEnabled = false;
                NoteTitleBox.IsEnabled = false;
                NoteCategoryBox.IsEnabled = false;
                NotePinToggle.IsEnabled = false;
                NoteContentBox.IsEnabled = false;
            }
            else
            {
                NoteTitleBox.IsEnabled = true;
                NoteCategoryBox.IsEnabled = true;
                NotePinToggle.IsEnabled = true;
                NoteContentBox.IsEnabled = true;
                SaveNoteNowButton.IsEnabled = true;
                DeleteSelectedNoteButton.IsEnabled = true;

                NoteTitleBox.Text = note.Title;
                NoteCategoryBox.Text = note.Category;
                NotePinToggle.IsOn = note.IsPinned;
                NoteContentBox.Text = note.Content;
                NoteStatusText.Text = $"Updated {note.UpdatedUtc.LocalDateTime:MMM d, HH:mm:ss}";
            }
        }
        finally
        {
            _isBinding = wasBinding;
        }
    }

    private async void NewNote_Click(object sender, RoutedEventArgs e)
    {
        if (_quickNotes is null) return;

        if (_isNoteDirty && _activeNote is not null)
        {
            await SaveActiveNoteAsync(isAutosave: true);
        }

        var created = await _quickNotes.SaveNoteAsync(new QuickNoteItem
        {
            Title = "New Quick Note",
            Category = "General",
            Content = string.Empty,
            AccentHex = "#5E8BFF"
        });

        NotesSearchBox.Text = string.Empty;
        _activeNote = created;
        RefreshNotesList(preserveEditorIfSameId: false);
        NoteTitleBox.Focus(FocusState.Programmatic);
        NoteTitleBox.SelectAll();
    }

    private void NotesSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        RefreshNotesList(preserveEditorIfSameId: true);
    }

    private async void NotesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;

        var nextNote = NotesListView.SelectedItem as QuickNoteItem;
        if (_isNoteDirty && _activeNote is not null && _quickNotes is not null &&
            !string.Equals(_activeNote.Id, nextNote?.Id, StringComparison.OrdinalIgnoreCase))
        {
            var dirtyNote = _activeNote;
            dirtyNote.Title = NoteTitleBox.Text;
            dirtyNote.Category = string.IsNullOrWhiteSpace(NoteCategoryBox.Text) ? "General" : NoteCategoryBox.Text.Trim();
            dirtyNote.IsPinned = NotePinToggle.IsOn;
            dirtyNote.Content = NoteContentBox.Text;
            _isNoteDirty = false;
            _noteAutosaveTimer.Stop();
            LoadNoteIntoEditor(nextNote);
            await _quickNotes.SaveNoteAsync(dirtyNote);
            return;
        }

        LoadNoteIntoEditor(nextNote);
    }

    private void NoteField_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _activeNote is null) return;

        _isNoteDirty = true;
        NoteStatusText.Text = "Editing (autosave pending)...";
        _noteAutosaveTimer.Stop();
        _noteAutosaveTimer.Start();
    }

    private async void NotePinToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _activeNote is null) return;
        _activeNote.IsPinned = NotePinToggle.IsOn;
        await SaveActiveNoteAsync(isAutosave: false);
    }

    private async void NoteAccent_Click(object sender, RoutedEventArgs e)
    {
        if (_activeNote is null || sender is not Button { Tag: string hex }) return;
        _activeNote.AccentHex = hex;
        await SaveActiveNoteAsync(isAutosave: false);
    }

    private async void SaveNoteNow_Click(object sender, RoutedEventArgs e) =>
        await SaveActiveNoteAsync(isAutosave: false);

    private async Task SaveActiveNoteAsync(bool isAutosave)
    {
        if (_quickNotes is null || _activeNote is null)
        {
            return;
        }

        _noteAutosaveTimer.Stop();
        _activeNote.Title = NoteTitleBox.Text;
        _activeNote.Category = string.IsNullOrWhiteSpace(NoteCategoryBox.Text) ? "General" : NoteCategoryBox.Text.Trim();
        _activeNote.IsPinned = NotePinToggle.IsOn;
        _activeNote.Content = NoteContentBox.Text;

        var saved = await _quickNotes.SaveNoteAsync(_activeNote);
        _activeNote = saved;
        _isNoteDirty = false;
        NoteStatusText.Text = isAutosave
            ? $"Autosaved at {DateTime.Now:HH:mm:ss}"
            : $"Saved '{saved.Title}' at {DateTime.Now:HH:mm:ss}";
    }

    private async void QuickPinNote_Click(object sender, RoutedEventArgs e)
    {
        if (_quickNotes is null || sender is not FrameworkElement { Tag: string noteId }) return;
        var note = _quickNotes.Notes.FirstOrDefault(n => string.Equals(n.Id, noteId, StringComparison.OrdinalIgnoreCase));
        if (note is null) return;

        note.IsPinned = !note.IsPinned;
        await _quickNotes.SaveNoteAsync(note);
        if (_activeNote is not null && string.Equals(_activeNote.Id, note.Id, StringComparison.OrdinalIgnoreCase))
        {
            _activeNote = note;
            _isBinding = true;
            NotePinToggle.IsOn = note.IsPinned;
            _isBinding = false;
        }
    }

    private async void DeleteNote_Click(object sender, RoutedEventArgs e)
    {
        if (_quickNotes is null || sender is not FrameworkElement { Tag: string noteId }) return;
        if (_activeNote is not null && string.Equals(_activeNote.Id, noteId, StringComparison.OrdinalIgnoreCase))
        {
            _activeNote = null;
            _isNoteDirty = false;
            _noteAutosaveTimer.Stop();
        }

        await _quickNotes.DeleteNoteAsync(noteId);
        RefreshNotesList(preserveEditorIfSameId: false);
    }

    private async void DeleteSelectedNote_Click(object sender, RoutedEventArgs e)
    {
        if (_quickNotes is null || _activeNote is null) return;
        var id = _activeNote.Id;
        _activeNote = null;
        _isNoteDirty = false;
        _noteAutosaveTimer.Stop();
        await _quickNotes.DeleteNoteAsync(id);
        RefreshNotesList(preserveEditorIfSameId: false);
    }

    // ─── Workspaces Manager ─────────────────────────────────────────────────────────────────────

    private void RefreshWorkspacesList()
    {
        if (_workspaceManager is null)
        {
            return;
        }

        _visibleWorkspaces = _workspaceManager.Workspaces;
        _isBinding = true;
        try
        {
            WorkspacesListView.ItemsSource = _visibleWorkspaces;
            if (!string.IsNullOrWhiteSpace(_editingWorkspaceId))
            {
                WorkspacesListView.SelectedItem = _visibleWorkspaces.FirstOrDefault(w =>
                    string.Equals(w.Id, _editingWorkspaceId, StringComparison.OrdinalIgnoreCase));
            }
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void LoadWorkspaceIntoEditor(WorkspaceDefinition? ws)
    {
        _editingWorkspaceId = ws?.Id;
        var wasBinding = _isBinding;
        _isBinding = true;
        try
        {
            if (ws is null)
            {
                WorkspaceNameBox.Text = string.Empty;
                WorkspaceDescBox.Text = string.Empty;
                WorkspaceTargetsBox.Text = string.Empty;
                WorkspaceFoldersBox.Text = string.Empty;
                WorkspaceThemeCombo.SelectedItem = _themes.FirstOrDefault();
                ActivateSelectedWorkspaceButton.IsEnabled = false;
            }
            else
            {
                WorkspaceNameBox.Text = ws.Name;
                WorkspaceDescBox.Text = ws.Description;
                WorkspaceTargetsBox.Text = string.Join(", ", ws.LaunchTargets);
                WorkspaceFoldersBox.Text = string.Join(Environment.NewLine, ws.FolderPaths);
                WorkspaceThemeCombo.SelectedItem = _themes.FirstOrDefault(t =>
                    string.Equals(t.Id, ws.ThemeId, StringComparison.OrdinalIgnoreCase)) ?? _themes.FirstOrDefault();
                ActivateSelectedWorkspaceButton.IsEnabled = true;
            }
        }
        finally
        {
            _isBinding = wasBinding;
        }
    }

    private void NewWorkspace_Click(object sender, RoutedEventArgs e)
    {
        WorkspacesListView.SelectedItem = null;
        LoadWorkspaceIntoEditor(null);
        WorkspaceNameBox.Focus(FocusState.Programmatic);
        WorkspaceStatusText.Text = "Creating new workspace definition.";
    }

    private void WorkspacesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding) return;
        LoadWorkspaceIntoEditor(WorkspacesListView.SelectedItem as WorkspaceDefinition);
    }

    private void AppendWorkspaceTarget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string target }) return;
        var existing = ParseDelimitedList(WorkspaceTargetsBox.Text);
        if (!existing.Contains(target, StringComparer.OrdinalIgnoreCase))
        {
            existing.Add(target);
            WorkspaceTargetsBox.Text = string.Join(", ", existing);
        }
    }

    private async void SaveWorkspace_Click(object sender, RoutedEventArgs e)
    {
        if (_workspaceManager is null) return;

        var name = WorkspaceNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            WorkspaceStatusText.Text = "Workspace name is required.";
            return;
        }

        var selectedTheme = WorkspaceThemeCombo.SelectedItem as ThemeManifest;
        var workspace = new WorkspaceDefinition
        {
            Id = string.IsNullOrWhiteSpace(_editingWorkspaceId) ? Guid.NewGuid().ToString("N")[..10] : _editingWorkspaceId!,
            Name = name,
            Description = WorkspaceDescBox.Text.Trim(),
            ThemeId = selectedTheme?.Id ?? App.Services.ThemeEngine.ActiveTheme.Id,
            LaunchTargets = ParseDelimitedList(WorkspaceTargetsBox.Text),
            FolderPaths = ParseLineList(WorkspaceFoldersBox.Text)
        };

        await _workspaceManager.SaveWorkspaceAsync(workspace);
        _editingWorkspaceId = workspace.Id;
        RefreshWorkspacesList();
        RefreshCommandPaletteResults();
        ActivateSelectedWorkspaceButton.IsEnabled = true;
        WorkspaceStatusText.Text = $"Saved workspace '{workspace.Name}'.";
    }

    private async void ActivateSelectedWorkspace_Click(object sender, RoutedEventArgs e)
    {
        if (_workspaceManager is null || string.IsNullOrWhiteSpace(_editingWorkspaceId)) return;
        var (_, summary) = await _workspaceManager.ActivateWorkspaceAsync(_editingWorkspaceId);
        WorkspaceStatusText.Text = summary;
    }

    private async void ActivateWorkspaceItem_Click(object sender, RoutedEventArgs e)
    {
        if (_workspaceManager is null || sender is not FrameworkElement { Tag: string wsId }) return;
        var (_, summary) = await _workspaceManager.ActivateWorkspaceAsync(wsId);
        WorkspaceStatusText.Text = summary;
    }

    private async void DeleteWorkspaceItem_Click(object sender, RoutedEventArgs e)
    {
        if (_workspaceManager is null || sender is not FrameworkElement { Tag: string wsId }) return;
        await _workspaceManager.DeleteWorkspaceAsync(wsId);
        if (string.Equals(_editingWorkspaceId, wsId, StringComparison.OrdinalIgnoreCase))
        {
            LoadWorkspaceIntoEditor(null);
        }

        RefreshWorkspacesList();
        RefreshCommandPaletteResults();
        WorkspaceStatusText.Text = "Deleted workspace.";
    }

    // ─── App Dock Controls ──────────────────────────────────────────────────────────────────────

    private void BindDockConfig()
    {
        if (_appDockService is null)
        {
            return;
        }

        var cfg = _appDockService.Config;
        _isBinding = true;
        try
        {
            DockEnabledToggle.IsOn = cfg.IsEnabled;
            DockIconSizeSlider.Value = cfg.IconSize;
            DockOpacitySlider.Value = cfg.Opacity;
            DockRunningIndicatorsToggle.IsOn = cfg.ShowRunningIndicators;

            var posTag = cfg.Position.ToString();
            foreach (var item in DockPositionCombo.Items.OfType<ComboBoxItem>())
            {
                if (string.Equals(item.Tag as string, posTag, StringComparison.OrdinalIgnoreCase))
                {
                    DockPositionCombo.SelectedItem = item;
                    break;
                }
            }

            if (DockPositionCombo.SelectedItem is null && DockPositionCombo.Items.Count > 0)
            {
                DockPositionCombo.SelectedIndex = 0;
            }

            PinnedAppsList.ItemsSource = cfg.PinnedApps;
            NoPinnedAppsText.Visibility = cfg.PinnedApps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            DockStatusText.Text = $"Dock {(cfg.IsEnabled ? "active" : "hidden")} • {cfg.Position} • {cfg.PinnedApps.Count} pinned app(s) • Icon {cfg.IconSize:F0}px";
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void SyncDockWindowVisibility(bool visible)
    {
        // Legacy WinUI AppDockWindow removed — route dock visibility to AvoraIsland.exe's custom taskbar.
        try
        {
            var settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AvoraIslandLite", "settings.ini");
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var extras = new List<string>();
            if (File.Exists(settingsPath))
            {
                foreach (var line in File.ReadAllLines(settingsPath))
                {
                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var k = line[..eq].Trim();
                    var v = line[(eq + 1)..].Trim();
                    if (k == "file" || k == "task") extras.Add(line);
                    else dict[k] = v;
                }
            }
            dict["tb_on"] = visible ? "1" : "0";
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
            var sb = new System.Text.StringBuilder();
            foreach (var kv in dict) sb.AppendLine($"{kv.Key}={kv.Value}");
            foreach (var ex in extras) sb.AppendLine(ex);
            File.WriteAllText(settingsPath, sb.ToString());
        }
        catch { }
    }

    private async void DockEnabledToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _appDockService is null) return;
        var enabled = DockEnabledToggle.IsOn;
        await _appDockService.UpdateConfigAsync(c => c.IsEnabled = enabled);
        var settings = await App.Services.SettingsStore.LoadAsync();
        settings.DesktopShell.EnableBottomDockOnLaunch = enabled;
        await App.Services.SettingsStore.SaveAsync(settings);
        SyncDockWindowVisibility(enabled);
    }

    private async void DockPositionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _appDockService is null) return;
        if (DockPositionCombo.SelectedItem is ComboBoxItem { Tag: string raw } &&
            Enum.TryParse<IslandAnchorPosition>(raw, out var pos))
        {
            await _appDockService.UpdateConfigAsync(c => c.Position = pos);
        }
    }

    private async void DockSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _appDockService is null) return;
        var iconSize = DockIconSizeSlider.Value;
        var opacity = DockOpacitySlider.Value;
        await _appDockService.UpdateConfigAsync(c =>
        {
            c.IconSize = iconSize;
            c.Opacity = opacity;
        });
    }

    private async void DockRunningIndicatorsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _isBinding || _appDockService is null) return;
        var show = DockRunningIndicatorsToggle.IsOn;
        await _appDockService.UpdateConfigAsync(c => c.ShowRunningIndicators = show);
    }

    private async void PinDockApp_Click(object sender, RoutedEventArgs e)
    {
        if (_appDockService is null) return;

        var target = DockAppTargetBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(target))
        {
            DockStatusText.Text = "Enter an executable, file/folder path, or URL to pin.";
            return;
        }

        var label = string.IsNullOrWhiteSpace(DockAppLabelBox.Text)
            ? Path.GetFileNameWithoutExtension(target)
            : DockAppLabelBox.Text.Trim();
        var glyph = (DockAppGlyphCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "\uE737";

        await _appDockService.UpdateConfigAsync(c =>
        {
            var nextOrder = c.PinnedApps.Count == 0 ? 0 : c.PinnedApps.Max(a => a.Order) + 1;
            c.PinnedApps.Add(new PinnedDockApp
            {
                Label = string.IsNullOrWhiteSpace(label) ? target : label,
                Target = target,
                IconGlyph = glyph,
                Order = nextOrder
            });
        });

        DockAppLabelBox.Text = string.Empty;
        DockAppTargetBox.Text = string.Empty;
    }

    private async void QuickPinPreset_Click(object sender, RoutedEventArgs e)
    {
        if (_appDockService is null || sender is not Button { Tag: string payload }) return;
        var parts = payload.Split('|');
        if (parts.Length < 3) return;

        var label = parts[0];
        var target = parts[1];
        var glyph = parts[2];

        await _appDockService.UpdateConfigAsync(c =>
        {
            if (c.PinnedApps.Any(a => string.Equals(a.Target, target, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            var nextOrder = c.PinnedApps.Count == 0 ? 0 : c.PinnedApps.Max(a => a.Order) + 1;
            c.PinnedApps.Add(new PinnedDockApp
            {
                Label = label,
                Target = target,
                IconGlyph = glyph,
                Order = nextOrder
            });
        });
    }

    private void LaunchPinnedApp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string target })
        {
            var (ok, message) = App.Services.DynamicIslandService.ShortcutExecutor.ExecuteTarget(target);
            DockStatusText.Text = ok ? $"✓ {message}" : $"⚠ {message}";
        }
    }

    private async void RemovePinnedApp_Click(object sender, RoutedEventArgs e)
    {
        if (_appDockService is null || sender is not FrameworkElement { Tag: string appId }) return;
        await _appDockService.UpdateConfigAsync(c =>
            c.PinnedApps.RemoveAll(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase)));
    }

    private async void RefreshAll_Click(object sender, RoutedEventArgs e) => await InitializePageDataAsync();

    private static List<string> ParseDelimitedList(string? raw) =>
        (raw ?? string.Empty)
            .Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static List<string> ParseLineList(string? raw) =>
        (raw ?? string.Empty)
            .Split(['\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
