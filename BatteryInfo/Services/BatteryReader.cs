using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;

namespace BatteryInfo;

internal sealed record BatteryEntry(
    string Id,
    string Manufacturer,
    string Chemistry,
    int DesignCapacityMWh,
    int FullChargeCapacityMWh,
    int CycleCount)
{
    public double? HealthPercent =>
        DesignCapacityMWh > 0 && FullChargeCapacityMWh > 0
            ? Math.Round(FullChargeCapacityMWh * 100.0 / DesignCapacityMWh, 1)
            : null;

    public double? WearPercent =>
        HealthPercent is double h ? Math.Round(Math.Max(0.0, 100.0 - h), 1) : null;

    public string HealthLabel => HealthPercent switch
    {
        >= 80 => "Good",
        >= 60 => "Fair",
        > 0 => "Replace Soon",
        _ => "Unknown",
    };
}

internal sealed record PowerStatus(
    int? ChargePercent,
    bool? IsPluggedIn,
    bool IsCharging);

internal sealed record SystemBatteryReport(
    string Manufacturer,
    string Model,
    string Sku,
    string BaseBoardProduct,
    string BiosVersion,
    PowerStatus LiveStatus,
    IReadOnlyList<BatteryEntry> Batteries,
    DateTimeOffset CollectedAt,
    string? ErrorMessage = null)
{
    public string LaptopDisplayName
    {
        get
        {
            var model = Model.Trim();
            var mfg = Manufacturer.Trim();
            if (string.IsNullOrEmpty(model))
            {
                return string.IsNullOrEmpty(mfg) ? "Unknown Device" : mfg;
            }

            if (!string.IsNullOrEmpty(mfg) && !model.Contains(mfg, StringComparison.OrdinalIgnoreCase))
            {
                return $"{mfg} {model}";
            }

            return model;
        }
    }

    public string ToSummaryText()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Laptop: {LaptopDisplayName}");
        if (!string.IsNullOrWhiteSpace(Sku))
        {
            sb.AppendLine($"SKU: {Sku}");
        }

        if (LiveStatus.ChargePercent is int pct)
        {
            var plug = LiveStatus.IsPluggedIn switch
            {
                true => LiveStatus.IsCharging ? "Charging (AC)" : "Plugged in (AC)",
                false => "On battery",
                _ => "Unknown",
            };
            sb.AppendLine($"Current Charge: {pct}% ({plug})");
        }

        if (!string.IsNullOrWhiteSpace(ErrorMessage))
        {
            sb.AppendLine($"Error: {ErrorMessage}");
            return sb.ToString().TrimEnd();
        }

        if (Batteries.Count == 0)
        {
            sb.AppendLine("Battery: No battery detected");
            return sb.ToString().TrimEnd();
        }

        foreach (var b in Batteries)
        {
            if (Batteries.Count > 1)
            {
                sb.AppendLine();
                sb.AppendLine($"--- Battery: {b.Id} ---");
            }

            var health = b.HealthPercent is double h ? $"{h:0.0}% ({b.HealthLabel})" : "Unknown";
            sb.AppendLine($"Health: {health}");
            sb.AppendLine($"Cycle Count: {(b.CycleCount > 0 ? b.CycleCount.ToString(CultureInfo.InvariantCulture) : "Not reported")}");
            sb.AppendLine($"Full Charge Capacity: {b.FullChargeCapacityMWh:N0} mWh");
            sb.AppendLine($"Design Capacity: {b.DesignCapacityMWh:N0} mWh");
            if (b.WearPercent is double wear)
            {
                sb.AppendLine($"Wear Level: {wear:0.0}%");
            }
            if (!string.IsNullOrWhiteSpace(b.Manufacturer))
            {
                sb.AppendLine($"Battery Manufacturer: {b.Manufacturer}");
            }
            if (!string.IsNullOrWhiteSpace(b.Chemistry))
            {
                sb.AppendLine($"Chemistry: {b.Chemistry}");
            }
        }

        return sb.ToString().TrimEnd();
    }
}

internal static partial class BatteryReader
{
    private static readonly XNamespace BatteryNs = "http://schemas.microsoft.com/battery/2012";

    public static SystemBatteryReport Read()
    {
        var (regMfg, regModel, regSku, boardProduct, biosVersion) = ReadBiosRegistry();
        var liveStatus = ReadLivePowerStatus();
        var tempXml = Path.Combine(Path.GetTempPath(), $"cmdpal_battery_{Guid.NewGuid():N}.xml");

        try
        {
            RunPowerCfg($"/batteryreport /xml /output \"{tempXml}\"");

            if (!File.Exists(tempXml))
            {
                return new SystemBatteryReport(
                    regMfg,
                    regModel,
                    regSku,
                    boardProduct,
                    biosVersion,
                    liveStatus,
                    [],
                    DateTimeOffset.Now,
                    "Windows did not generate a battery report. Make sure powercfg is available.");
            }

            var doc = XDocument.Load(tempXml);
            var root = doc.Root;
            var sysInfo = root?.Element(BatteryNs + "SystemInformation");
            var mfg = FirstNonEmpty(sysInfo?.Element(BatteryNs + "SystemManufacturer")?.Value, regMfg);
            var model = FirstNonEmpty(sysInfo?.Element(BatteryNs + "SystemProductName")?.Value, regModel);
            var bios = FirstNonEmpty(sysInfo?.Element(BatteryNs + "BIOSVersion")?.Value, biosVersion);

            var batteries = new List<BatteryEntry>();
            var batteryElements = root?.Element(BatteryNs + "Batteries")?.Elements(BatteryNs + "Battery");
            if (batteryElements is not null)
            {
                foreach (var el in batteryElements)
                {
                    var id = FirstNonEmpty(el.Element(BatteryNs + "Id")?.Value, "Battery");
                    var batMfg = (el.Element(BatteryNs + "Manufacturer")?.Value ?? string.Empty).Trim();
                    var chem = (el.Element(BatteryNs + "Chemistry")?.Value ?? string.Empty).Trim();
                    var design = ParseInt(el.Element(BatteryNs + "DesignCapacity")?.Value);
                    var full = ParseInt(el.Element(BatteryNs + "FullChargeCapacity")?.Value);
                    var cycles = ParseInt(el.Element(BatteryNs + "CycleCount")?.Value);

                    batteries.Add(new BatteryEntry(id, batMfg, chem, design, full, cycles));
                }
            }

            return new SystemBatteryReport(
                mfg,
                model,
                regSku,
                boardProduct,
                bios,
                liveStatus,
                batteries,
                DateTimeOffset.Now);
        }
        catch (Exception ex)
        {
            return new SystemBatteryReport(
                regMfg,
                regModel,
                regSku,
                boardProduct,
                biosVersion,
                liveStatus,
                [],
                DateTimeOffset.Now,
                ex.Message);
        }
        finally
        {
            try
            {
                if (File.Exists(tempXml))
                {
                    File.Delete(tempXml);
                }
            }
            catch
            {
                // Ignore temp cleanup failures.
            }
        }
    }

    public static string GenerateAndOpenHtmlReport()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BatteryInfo");
        Directory.CreateDirectory(dir);
        var htmlPath = Path.Combine(dir, "battery-report.html");

        RunPowerCfg($"/batteryreport /output \"{htmlPath}\"");

        if (File.Exists(htmlPath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = htmlPath,
                UseShellExecute = true,
            });
        }

        return htmlPath;
    }

    private static void RunPowerCfg(string arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "powercfg.exe"),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };

        process.Start();
        if (!process.WaitForExit(15000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Ignore kill errors.
            }
            throw new TimeoutException("powercfg /batteryreport timed out.");
        }
    }

    private static (string Mfg, string Model, string Sku, string BoardProduct, string BiosVersion) ReadBiosRegistry()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            return (
                ReadString(key, "SystemManufacturer"),
                ReadString(key, "SystemProductName"),
                ReadString(key, "SystemSKU"),
                ReadString(key, "BaseBoardProduct"),
                ReadString(key, "BIOSVersion"));
        }
        catch
        {
            return (string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
        }
    }

    private static string ReadString(RegistryKey? key, string name) =>
        (key?.GetValue(name) as string ?? string.Empty).Trim();

    private static string FirstNonEmpty(string? first, string second) =>
        !string.IsNullOrWhiteSpace(first) ? first.Trim() : second.Trim();

    private static int ParseInt(string? value) =>
        int.TryParse(value?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;

    private static PowerStatus ReadLivePowerStatus()
    {
        try
        {
            if (GetSystemPowerStatus(out var sps))
            {
                int? charge = sps.BatteryLifePercent <= 100 ? sps.BatteryLifePercent : null;
                bool? plugged = sps.ACLineStatus switch
                {
                    1 => true,
                    0 => false,
                    _ => null,
                };
                bool charging = (sps.BatteryFlag & 8) != 0;
                return new PowerStatus(charge, plugged, charging);
            }
        }
        catch
        {
            // Ignore P/Invoke failure.
        }

        return new PowerStatus(null, null, false);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatusNative
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out SystemPowerStatusNative lpSystemPowerStatus);
}
