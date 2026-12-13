using System.Windows;
using System;
using System.IO;
using PioneerPlanner.Services;
using PioneerPlanner.Localization;
namespace PioneerPlanner;
public partial class App : Application
{
    private FileStream? instanceGuard;
    protected override void OnStartup(StartupEventArgs e)
    {
        Loc.Initialize();
        try { instanceGuard = ProfileWriteLock.Acquire(LocalBackupService.Root, "instance.lock"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StartupUri = null;
            MessageBox.Show(Loc.T("Save.InstanceUnavailable") + "\n" + ex.Message, "PioneerPlanner",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
            return;
        }
        base.OnStartup(e);
    }
    protected override void OnExit(ExitEventArgs e)
    {
        try { base.OnExit(e); }
        finally { instanceGuard?.Dispose(); }
    }
}
