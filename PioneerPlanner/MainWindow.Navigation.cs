using System.ComponentModel;
using System.Windows;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

namespace PioneerPlanner;

public partial class MainWindow
{
    private Page _page = Page.Home;
    private readonly ToolSession _session = new();
    private readonly Dictionary<Guid, CharacterSheetView> _sheets = new();
    private CharacterSheetView? _sheet;
    private OptimizerView? _optimizer;
    private MagWorkspace? _mags;
    internal IReadOnlyList<Character> Roster => _characters;
    internal CharacterService Characters => _characterService;
    internal bool HasCalculators => _optimizer != null || _mags != null;
    internal bool HasTools => ToolsHost.Children.Count != 0;
    private static Visibility Visible(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

    private T Keep<T>(T view, double width, double height) where T : FrameworkElement
    {
        ToolsHost.Children.Add(new ToolSurface(view, width, height));
        return view;
    }

    private void OpenSheet(Character character)
    {
        try
        {
            if (!_sheets.TryGetValue(character.Id, out var view))
            {
                view = Keep(new CharacterSheetView(this, character), 900, 520);
                _sheets.Add(character.Id, view);
            }
            _sheet = view;
            RememberSheet(character.Id);
            SheetLabel.Text = Loc.F("Nav.Sheet", character.Name);
            SheetNav.Visibility = Visibility.Visible;
            ShowPage(Page.Sheet);
        }
        catch (Exception ex) { MessageBox.Show(this, Loc.T("L035") + ex.Message); }
    }

    private void Sheet_Click(object sender, RoutedEventArgs e)
    {
        if (_sheet != null) ShowPage(Page.Sheet);
    }

    internal void ShowRoster() => ShowPage(Page.Characters);

    private bool CanDiscard(Guid id) => !_sheets.TryGetValue(id, out var view) ||
        !view.HasDraft || Confirm(this, "Nav.Draft");

    private void ForgetSheet(Guid id)
    {
        if (!_sheets.Remove(id, out var view)) return;
        ToolsHost.Children.Remove((ToolSurface)view.Parent);
        if (_sheet != view) return;
        _sheet = null;
        SheetNav.Visibility = Visibility.Collapsed;
        SheetLabel.Text = "";
        if (_page == Page.Sheet) ShowRoster();
    }

    internal void PrepareOptimizer(Character character, ComparedBuild? goal)
    {
        if (!Idle(this)) return;
        try
        {
            bool draft = _sheets.TryGetValue(character.Id,out var sheet) && sheet.HasDraft;
            if (draft || _optimizer != null)
            {
                string key = draft ? (_optimizer != null ? "Sheet.ConfirmBoth" : "Sheet.ConfirmDraft") : "Sheet.ConfirmReplace";
                if (!Confirm(this,key)) return;
            }
            var roster = _characterService.LoadCharacters();
            var saved = roster.SingleOrDefault(x => x.Id == character.Id);
            if (saved == null || saved.TargetBuild != character.TargetBuild ||
                !OptimizerComparison.SameProfile(OptimizerSetup.FromCharacter(saved),OptimizerSetup.FromCharacter(character)))
                throw new InvalidOperationException(Loc.T("Save.Conflict"));
            _optimizer ??= Keep(new OptimizerView(this,_session,roster),1000,600);
            _optimizer.Prepare(roster,saved,goal);
            ShowPage(Page.Optimizer);
        }
        catch (Exception ex) { MessageBox.Show(this, Loc.T("L100") + ex.Message); }
    }

    private void OpenOptimizer()
    {
        try
        {
            _optimizer ??= Keep(new OptimizerView(this, _session, _characters), 1000, 600);
            ShowPage(Page.Optimizer);
        }
        catch (Exception ex) { MessageBox.Show(this, Loc.T("L100") + ex.Message); }
    }

    private MagDisplaySettings? _magDisplay;
    private MagWorkspace Mags
    {
        get
        {
            if (_mags == null)
            {
                _mags = Keep(new MagWorkspace(_session,_profileRoot), 1000, 680);
                _mags.RestoreDisplay(_magDisplay ?? _displayPreferences?.LoadMags());
            }
            return _mags;
        }
    }

    private void OpenMags()
    {
        try { _ = Mags; ShowPage(Page.Mags); }
        catch (Exception ex) { MessageBox.Show(this, Loc.T("L100") + ex.Message); }
    }

    internal bool OpenRoute(Window caller, string className, string section, int[] goal, int? form, bool transfers)
    {
        if (!Idle(caller) || !Mags.TryPrepare(caller, className, section, goal, form, transfers)) return false;
        ShowPage(Page.Mags);
        Mags.StartRoute();
        return true;
    }

    private void UpdateRunning()
    {
        UpdateHomeTools();
        RunningNav.Visibility = Visible(_session.Running.HasValue);
        RunningLabel.Text = Loc.F("Nav.Work", Loc.T(_session.Running == Calculation.Optimizer
            ? "Optimizer.Navigation" : "Mag.Planner"));
    }

    private void Running_Click(object sender, RoutedEventArgs e)
    {
        if (_session.Running == Calculation.Optimizer) OpenOptimizer();
        else if (_session.Running == Calculation.Planner) { Mags.ShowPlanner(); OpenMags(); }
    }

    internal static bool Confirm(Window owner, string key) =>
        MessageBox.Show(owner, Loc.T(key), "PioneerPlanner", MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    internal bool Idle(Window owner)
    {
        if (_session.Running == null) return true;
        MessageBox.Show(owner, Loc.T("Nav.Busy"));
        return false;
    }

    // Prepare all translated sheets before detaching anything. A backup restore
    // invalidates every cached character, even when its GUID still exists.
    internal void ResetTools(bool restored)
    {
        var translated = restored ? new Dictionary<Guid, CharacterSheetView>() :
            _sheets.ToDictionary(pair => pair.Key, pair => pair.Value.Translated());
        var previous = _sheet;
        // A restored collection invalidates the cached in-memory marks and revision.
        if (restored)
        {
            if (DropsHost.Content is DropTableWorkspace old) old.PageChanged -= UpdateFarmNavigation;
            if (_farmCollection != null) _farmCollection.Changed -= OnMarkChanged;
            DropsHost.Content = null;
            _farmCollection = null;
            _referencePreview?.Close();
            (ItemsHost.Content as ItemEncyclopediaView)?.ConnectCollection(SharedFarmCollection);
        }
        if (_mags != null) _magDisplay = _mags.CaptureDisplay();
        _optimizer?.Stop();
        _mags?.Stop();
        ToolsHost.Children.Clear();
        _optimizer = null;
        _mags = null;
        _sheet = null;
        foreach (var pair in translated)
        {
            if (_sheets[pair.Key] == previous) _sheet = pair.Value;
            Keep(pair.Value, 900, 520);
        }
        _sheets.Clear();
        foreach (var pair in translated) _sheets.Add(pair.Key, pair.Value);
        SheetLabel.Text = _sheet == null ? "" : Loc.F("Nav.Sheet", _sheet.CharacterName);
        SheetNav.Visibility = Visible(_sheet != null);
        ShowPage(((_page == Page.Drops && restored) || (_page is Page.Mags or Page.Optimizer) || (_page == Page.Sheet && _sheet == null))
            ? Page.Characters : _page);
    }

    private bool _interfaceResetPending;

    // Keep the live session intact. Do not write old layout settings back on exit.
    // If a file could not be removed, report the partial failure and allow a retry.
    internal bool ResetInterfacePreferences()
    {
        if (_layoutPreferences == null || _windowPreferences == null || _displayPreferences == null)
            return false;
        _interfaceResetPending = true;
        return _layoutPreferences.Reset() & _windowPreferences.Reset() & _displayPreferences.Reset();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && (_optimizer != null || _mags != null || _sheets.Values.Any(v => v.HasDraft)))
            e.Cancel = !Confirm(this, "Nav.Exit");
        if (e.Cancel || _interfaceResetPending) return;
        if (_windowPreferences != null)
            _windowPreferences.Save(MainWindowPlacement.Capture(this));
        if (!e.Cancel && _displayPreferences != null)
        {
            if (ItemsHost.Content is ItemEncyclopediaView itemDisplay)
                _displayPreferences.SaveItems(itemDisplay.CaptureDisplay());
            if (EnemiesHost.Content is EnemyEncyclopediaView enemyDisplay)
                _displayPreferences.SaveEnemies(enemyDisplay.CaptureDisplay());
            if ((_mags?.CaptureDisplay() ?? _magDisplay) is { } magDisplay)
                _displayPreferences.SaveMags(magDisplay);
        }
        if (!e.Cancel && _layoutPreferences != null)
        {
            if (ItemsHost.Content is ItemEncyclopediaView items)
                _layoutPreferences.Save(false, EncyclopediaColumnLayout.Capture(items, false));
            if (EnemiesHost.Content is EnemyEncyclopediaView enemies)
                _layoutPreferences.Save(true, EncyclopediaColumnLayout.Capture(enemies, true));
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _session.Changed -= UpdateRunning;
        _optimizer?.Stop();
        _mags?.Stop();
        _session.Cancel();
        base.OnClosed(e);
    }
}
