using System.Windows;
using System.Windows.Controls;
using PioneerPlanner.Localization;
using PioneerPlanner.Services;
using PioneerPlanner.Views;

namespace PioneerPlanner;

public partial class MainWindow
{
    private Guid? _lastSheetId;
    private bool _rosterAvailable;
    private DropTableCatalog? _dropCatalog;
    private readonly string? _profileRoot;

    // After the first frame, prepare the static catalogue without blocking input.
    // A user who opens a tool immediately may already have populated a cache.
    // Collection marks always come from the live profile on the UI thread.
    private async void OnFirstRender(object? sender, EventArgs e)
    {
        ContentRendered -= OnFirstRender;
        if (_page != Page.Home || _dropCatalog != null) return;
        try
        {
            var cachedItems = _itemCatalog;
            var cachedEnemies = _enemyCatalog;
            var prepared = await Task.Run(() =>
            {
                var items = cachedItems ?? new GameDataService().LoadItemCatalog();
                if (!items.Drops.Available) throw new System.IO.InvalidDataException();
                var enemies = cachedEnemies ?? EnemyCatalog.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "Data", "enemies.json"));
                return (items, enemies, table: new DropTableCatalog(items, enemies));
            });
            if (!IsLoaded) return;
            _itemCatalog ??= prepared.items;
            _enemyCatalog ??= prepared.enemies;
            if (ReferenceEquals(_itemCatalog, prepared.items) && ReferenceEquals(_enemyCatalog, prepared.enemies))
                _dropCatalog ??= prepared.table;
        }
        catch (Exception ex) when (IsCatalogError(ex))
        {
            if (_dropCatalog == null)
            {
                if (IsLoaded && _page == Page.Home) RenderHomeFarm(null);
                return;
            }
        }
        if (_page == Page.Home && IsLoaded) UpdateHomeFarm();
    }

    private static bool IsCatalogError(Exception ex) => ex is System.IO.IOException or System.IO.InvalidDataException
        or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException
        or InvalidOperationException or FormatException or ArgumentException or OverflowException or System.Security.SecurityException;

    private DropTableCatalog? LoadDropCatalog()
    {
        if (_dropCatalog != null) return _dropCatalog;
        var items = LoadItems();
        return items.Drops.Available ? _dropCatalog = new DropTableCatalog(items, LoadEnemies()) : null;
    }

    private FarmCollection SharedFarmCollection
    {
        get
        {
            if (_farmCollection != null) return _farmCollection;
            _farmCollection = new FarmCollection(_profileRoot);
            _farmCollection.Changed += OnMarkChanged;
            return _farmCollection;
        }
    }

    private void OnMarkChanged(string id)
    {
        // A modeless item preview can change an objective while Home remains visible.
        if (_page == Page.Home) UpdateHomeFarm();
    }

    private void RememberSheet(Guid id)
    {
        _lastSheetId = id;
        if (!_interfaceResetPending) _displayPreferences?.SaveLastSheet(id);
    }

    private void UpdateHomeCharacter()
    {
        var current = _rosterAvailable ? LastSheetPreference.Resolve(_characters, _lastSheetId) : null;
        CharacterOverview.Visibility = Visible(current != null);
        RosterHint.Visibility = Visible(current == null);
        ResumeCharacter.IsEnabled = _rosterAvailable;
        ResumeCharacter.Visibility = Visible(_rosterAvailable);
        if (current == null)
        {
            CharacterCaption.Text = Loc.T("L004");
            RosterHint.Text = Loc.T(_rosterAvailable ? "Home.Welcome" : "Home.NoRoster");
            ResumeCharacter.Content = Loc.T("L020");
            ActionIcon.Apply(ResumeCharacter, "IconAdd");
            return;
        }
        bool recent = current.Id == _lastSheetId;
        CharacterCaption.Text = Loc.T(recent ? "Home.Recent" : "Home.Newest");
        HomeName.Text = current.Name;
        HomeClass.Text = current.ClassName + "   ·   " + Loc.F("Character.LevelLabel", current.Level);
        HomeSection.SectionId = HomeId.Text = current.SectionId;
        HomeId.Foreground = SectionIdIcon.ColorFor(current.SectionId);
        HomeBuild.Text = Loc.T(current.IsOnline ? "Roster.Online" : "Roster.Offline") + "   ·   " +
            Loc.T(string.IsNullOrWhiteSpace(current.TargetBuild) ? "Roster.NoBuild" : "Roster.HasBuild");
        ResumeCharacter.Content = Loc.T(recent ? "Home.Resume" : "Home.OpenSheet");
        ActionIcon.Apply(ResumeCharacter, "NavProfile");
    }

    private void ResumeCharacter_Click(object sender, RoutedEventArgs e)
    {
        if (!_rosterAvailable) return;
        if (LastSheetPreference.Resolve(_characters, _lastSheetId) is { } current) OpenSheet(current);
        else CreateCharacter_Click(sender, e);
    }

    private void UpdateHomeFarm()
    {
        HomeFarmSummary? summary = null;
        try
        {
            if (LoadDropCatalog() is { } catalog)
                summary = HomeFarmSummary.Read(catalog, SharedFarmCollection, Loc.Language == "fr");
        }
        catch (Exception ex) when (IsCatalogError(ex))
        {
            // An unavailable catalogue never blocks characters, tools or settings.
        }
        RenderHomeFarm(summary);
    }

    private void RenderHomeFarm(HomeFarmSummary? summary)
    {
        HomeGoalList.ItemsSource = summary?.Preview;
        HomeProgress.Visibility = Visible(summary != null);
        HomeGoalsHint.Visibility = Visible(summary != null && summary.Preview.Count == 0);
        if (summary == null)
        {
            HomePercent.Text = HomePending.Text = "—";
            HomeOwned.Text = Loc.T("Home.NoCollection");
            CollectionHint.Text = Loc.T(_farmCollection?.LoadError != null ? "Farm.CollectionUnavailable" : "Drops.Unavailable");
            HomeProgress.Value = 0;
            return;
        }
        var progress = summary.Collection;
        HomeProgress.Value = progress.Percent;
        HomePercent.Text = Loc.F("Home.Percent", progress.Percent);
        HomeOwned.Text = Loc.F("Home.Owned", progress.Owned, progress.Total);
        CollectionHint.Text = Loc.T("Home.Shared");
        int remaining = summary.Goals.Total - summary.Goals.Owned;
        HomePending.Text = summary.Goals.Total == 0 ? Loc.T("Home.NoGoals") :
            Loc.F("Farm.PrioritySummary", remaining, summary.Goals.Total);
        HomeGoalsHint.Text = Loc.T(summary.Goals.Total == 0 ? "Home.StarHint" : "Home.GoalsDone");
    }

    private void UpdateHomeTools()
    {
        HomeOptimizerHint.Text = _session.Running == Calculation.Optimizer ? Loc.T("Home.Running") :
            _optimizer?.HomeResult ?? Loc.T("Home.OptimizerHint");
        HomePlannerHint.Text = _session.Running == Calculation.Planner ? Loc.T("Home.Running") :
            _mags?.VisibleReport is { } report ? Loc.F("Home.Route", report.MagName, report.Level) : Loc.T("Home.PlanHint");
    }

    private void HomePlanner_Click(object sender, RoutedEventArgs e)
    {
        OpenMags();
        if (_page == Page.Mags) _mags?.ShowPlanner();
    }

    private void HomeGoal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) OpenFarmObjective(id);
    }

    private void Collection_Click(object sender, RoutedEventArgs e) => OpenFarm(FarmPage.Collection);
    private void Goals_Click(object sender, RoutedEventArgs e) => OpenFarm(FarmPage.Goals);

    private void UpdateFarmNavigation()
    {
        FarmPage? active = _page == Page.Drops && DropsHost.Content is DropTableWorkspace view ? view.CurrentPage : null;
        DropsNav.Tag = active == FarmPage.Table ? "Current" : null;
        CollectionNav.Tag = active == FarmPage.Collection ? "Current" : null;
        GoalsNav.Tag = active == FarmPage.Goals ? "Current" : null;
    }
}
