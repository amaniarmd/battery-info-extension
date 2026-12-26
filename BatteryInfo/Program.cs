using System;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using Shmuelie.WinRTServer;
using Shmuelie.WinRTServer.CsWinRT;

namespace BatteryInfo;

public class Program
{
    [MTAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "-RegisterProcessAsComServer")
        {
            global::Shmuelie.WinRTServer.ComServer server = new();
            ManualResetEvent extensionDisposedEvent = new(false);

            BatteryInfoExtension extensionInstance = new(extensionDisposedEvent);
            server.RegisterClass<BatteryInfoExtension, IExtension>(() => extensionInstance);
            server.Start();

            extensionDisposedEvent.WaitOne();
            server.Stop();
            server.UnsafeDispose();
        }
        else if (args.Length > 0 && args[0] == "--dump")
        {
            var report = BatteryReader.Read();
            Console.WriteLine(report.ToSummaryText());
        }
        else
        {
            Console.WriteLine("Battery Info is a PowerToys Command Palette extension.");
            Console.WriteLine("Pass --dump to print current battery info to the console.");
        }
    }
}
