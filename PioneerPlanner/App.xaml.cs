using System.Windows;
using PioneerPlanner.Localization;
namespace PioneerPlanner;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Loc.Initialize();
        base.OnStartup(e);
    }
}
