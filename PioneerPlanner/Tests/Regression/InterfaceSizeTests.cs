using System.IO;
using PioneerPlanner.Services;

internal static partial class Program
{
    private static void InterfaceSizeTests()
    {
        Run("Window: initial size fits the work area including taskbar", () =>
        {
            foreach (var (w,h) in new[]{(1280,720),(1366,768),(1920,1080),(2560,1440)})
            foreach (double dpi in new[]{1.0,1.25,1.5})
            {
                double width=w/dpi, height=h/dpi-48;
                var initial=ShellDisplaySettings.InitialSize(width,height);
                Check(initial.Width<=width && initial.Height<=height && initial.Width<=1280 && initial.Height<=800,"Overflow");
                double factor=ShellDisplaySettings.FitScale(InterfaceSize.Standard,initial.Width,initial.Height);
                Check((initial.Width-16)/factor>=933.99 && (initial.Height-40)/factor>=559.99,"Content clipped");
            }
        });
        Run("Window: automatic reduction preserves preferred scale on enlargement", () =>
        {
            foreach(var size in Enum.GetValues<InterfaceSize>())
            {
                Check(ShellDisplaySettings.FitScale(size,740,410) is >=0.65 and <0.7,"Small window");
                foreach(var (w,h) in new[]{(950,600),(1280,720),(1920,1080),(2560,1440)})
                    Check(ShellDisplaySettings.FitScale(size,w,h)==ShellDisplaySettings.Factor(size,w,h),"Unexpected scale");
            }
        });
        Run("Display size: round trip, validation, isolated reset and write failure", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "PioneerPlanner-size-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new DisplayPreferences(root);
                Check(store.LoadSize() == InterfaceSize.Standard, "Missing preference did not use standard");
                var mag = new MagDisplaySettings(1,2);
                Check(store.SaveMags(mag), "Could not seed preferences");
                foreach (var size in Enum.GetValues<InterfaceSize>())
                    Check(store.SaveSize(size) && new DisplayPreferences(root).LoadSize() == size, "Size round trip");
                Check(!store.SaveSize((InterfaceSize)99) && store.LoadSize() == InterfaceSize.Comfort, "Invalid size replaced valid value");
                string path = Path.Combine(root, "Layout", "shell-display-v1.json");
                foreach (var bad in new[] { "null", "{", "{}", "{\"Version\":1}", "{\"Version\":1,\"Size\":-1}",
                            "{\"Version\":2,\"Size\":2}", new string(' ',4097) })
                {
                    File.WriteAllText(path, bad);
                    Check(store.LoadSize() == InterfaceSize.Standard && store.LoadMags() == mag, "Invalid display preference leaked");
                }
                Check(store.SaveSize(InterfaceSize.Compact) && store.Reset() && !File.Exists(path) &&
                    store.LoadSize() == InterfaceSize.Standard, "Default display not restored");
                Directory.CreateDirectory(path);
                Check(!store.SaveSize(InterfaceSize.Comfort) && store.LoadSize() == InterfaceSize.Standard &&
                    Directory.GetFiles(Path.GetDirectoryName(path)!).Length == 0, "Failed write left preference debris");
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
        Run("Display size: bounded enlargement across logical screen and window sizes", () =>
        {
            foreach (double dpi in new[] { 1, 1.25, 1.5 })
            foreach (var (w,h) in new[] { (950,600), (1280,800), (1366,768), (1600,900), (1920,1080), (2560,1440) })
            {
                double width = w / dpi, height = h / dpi;
                double comfort = ShellDisplaySettings.Factor(InterfaceSize.Comfort, width, height);
                Check(ShellDisplaySettings.Factor(InterfaceSize.Compact,width,height)==0.94 &&
                    ShellDisplaySettings.Factor(InterfaceSize.Standard,width,height)==1 &&
                    comfort is >= 1 and <= 1.12, "Invalid scale");
                Check(comfort == 1 || (width/comfort >= 1219.99 && height/comfort >= 679.99), "Comfort reduced the tool area");
            }
            Check(ShellDisplaySettings.Factor(InterfaceSize.Comfort,1920,1080)==1.12 &&
                ShellDisplaySettings.Factor(InterfaceSize.Comfort,950,600)==1 &&
                ShellDisplaySettings.Factor(InterfaceSize.Comfort,double.NaN,800)==1, "Invalid comfort limits");
        });
    }
}
