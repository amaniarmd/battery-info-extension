using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BatteryInfo;

internal sealed partial class BatteryInfoPage : ListPage
{
    private readonly object _lock = new();
    private SystemBatteryReport? _cachedReport;

    public BatteryInfoPage()
    {
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");
        Title = "Battery Info";
        Name = "Open Battery Info";
        ShowDetails = true;
    }

    public override IListItem[] GetItems()
    {
        SystemBatteryReport report;
        lock (_lock)
        {
            _cachedReport ??= BatteryReader.Read();
            report = _cachedReport;
        }

        var items = new List<IListItem>();
        var summaryText = report.ToSummaryText();
        var details = BuildDetails(report);

        if (!string.IsNullOrWhiteSpace(report.ErrorMessage))
        {
            items.Add(new ListItem(new CopyTextCommand(report.ErrorMessage))
            {
                Title = "Could not read battery report",
                Subtitle = report.ErrorMessage,
                Icon = new IconInfo("\uEA39"),
                Details = details,
            });
        }
        else if (report.Batteries.Count == 0)
        {
            items.Add(new ListItem(new NoOpCommand())
            {
                Title = "No battery detected",
                Subtitle = "This device appears to be running without an internal battery.",
                Icon = new IconInfo("\uEC02"),
                Details = details,
            });
        }
        else
        {
            foreach (var battery in report.Batteries)
            {
                var prefix = report.Batteries.Count > 1 ? $"[{battery.Id}] " : string.Empty;
                var healthText = battery.HealthPercent is double h
                    ? $"{h:0.0}%"
                    : "Unknown";
                var healthSubtitle = battery.WearPercent is double wear
                    ? $"{battery.HealthLabel} · Wear: {wear:0.0}%"
                    : battery.HealthLabel;
                var healthIcon = battery.HealthPercent switch
                {
                    >= 80 => new IconInfo("\uEBA7"),
                    >= 60 => new IconInfo("\uEBA3"),
                    _ => new IconInfo("\uEBA0"),
                };
                var healthTagColor = battery.HealthPercent switch
                {
                    >= 80 => ColorHelpers.FromRgb(16, 185, 129),
                    >= 60 => ColorHelpers.FromRgb(245, 158, 11),
                    _ => ColorHelpers.FromRgb(239, 68, 68),
                };

                items.Add(new ListItem(new CopyTextCommand(healthText))
                {
                    Title = $"{prefix}Battery Health: {healthText}",
                    Subtitle = healthSubtitle,
                    Icon = healthIcon,
                    Tags = [new Tag(battery.HealthLabel) { Foreground = healthTagColor }],
                    Details = details,
                });

                var cycleText = battery.CycleCount > 0
                    ? battery.CycleCount.ToString(CultureInfo.InvariantCulture)
                    : "Not reported";
                items.Add(new ListItem(new CopyTextCommand(cycleText))
                {
                    Title = $"{prefix}Cycle Count: {cycleText}",
                    Subtitle = battery.CycleCount > 0
                        ? "Full charge-discharge cycles reported by battery controller"
                        : "Your battery driver does not report cycle count",
                    Icon = new IconInfo("\uE895"),
                    Details = details,
                });

                var fullText = $"{battery.FullChargeCapacityMWh:N0} mWh";
                var designText = $"{battery.DesignCapacityMWh:N0} mWh";
                items.Add(new ListItem(new CopyTextCommand(fullText))
                {
                    Title = $"{prefix}Full Charge Capacity: {fullText}",
                    Subtitle = "Current maximum usable capacity",
                    Icon = new IconInfo("\uE85F"),
                    Details = details,
                });

                items.Add(new ListItem(new CopyTextCommand(designText))
                {
                    Title = $"{prefix}Design Capacity: {designText}",
                    Subtitle = "Original factory capacity",
                    Icon = new IconInfo("\uE946"),
                    Details = details,
                });
            }
        }

        if (report.LiveStatus.ChargePercent is int chargePct)
        {
            var statusText = report.LiveStatus.IsPluggedIn switch
            {
                true => report.LiveStatus.IsCharging ? "Charging (AC connected)" : "Plugged in (AC connected)",
                false => "Discharging (On battery)",
                _ => "Power source unknown",
            };
            items.Add(new ListItem(new CopyTextCommand($"{chargePct}%"))
            {
                Title = $"Current Charge: {chargePct}%",
                Subtitle = statusText,
                Icon = new IconInfo(report.LiveStatus.IsPluggedIn == true ? "\uEBAB" : "\uE856"),
                Details = details,
            });
        }

        var skuSubtitle = string.IsNullOrWhiteSpace(report.Sku)
            ? $"Motherboard: {(string.IsNullOrWhiteSpace(report.BaseBoardProduct) ? "Unknown" : report.BaseBoardProduct)}"
            : $"SKU: {report.Sku}";
        items.Add(new ListItem(new CopyTextCommand(report.LaptopDisplayName))
        {
            Title = $"Laptop Model: {report.LaptopDisplayName}",
            Subtitle = skuSubtitle,
            Icon = new IconInfo("\uE7F8"),
            Details = details,
        });

        items.Add(new ListItem(new AnonymousCommand(Refresh)
        {
            Name = "Refresh",
            Icon = new IconInfo("\uE72C"),
            Result = CommandResult.KeepOpen(),
        })
        {
            Title = "Refresh Battery Info",
            Subtitle = $"Last updated: {report.CollectedAt:HH:mm:ss}",
            Icon = new IconInfo("\uE72C"),
            Details = details,
        });

        items.Add(new ListItem(new CopyTextCommand(summaryText))
        {
            Title = "Copy Summary",
            Subtitle = "Copy health, cycle count, capacity, and laptop model to clipboard",
            Icon = new IconInfo("\uE8C8"),
            Details = details,
        });

        items.Add(new ListItem(new AnonymousCommand(() => BatteryReader.GenerateAndOpenHtmlReport())
        {
            Name = "Open Report",
            Icon = new IconInfo("\uE8A7"),
            Result = CommandResult.Dismiss(),
        })
        {
            Title = "Open Full HTML Battery Report",
            Subtitle = "Generate and open Windows powercfg battery-report.html",
            Icon = new IconInfo("\uE8A7"),
            Details = details,
        });

        return [.. items];
    }

    private void Refresh()
    {
        IsLoading = true;
        try
        {
            var fresh = BatteryReader.Read();
            lock (_lock)
            {
                _cachedReport = fresh;
            }
        }
        finally
        {
            IsLoading = false;
            RaiseItemsChanged();
        }
    }

    private static Details BuildDetails(SystemBatteryReport report)
    {
        var metadata = new List<IDetailsElement>
        {
            new DetailsElement
            {
                Key = "Laptop",
                Data = new DetailsLink { Text = report.LaptopDisplayName },
            },
        };

        if (!string.IsNullOrWhiteSpace(report.Sku))
        {
            metadata.Add(new DetailsElement
            {
                Key = "SKU",
                Data = new DetailsLink { Text = report.Sku },
            });
        }

        if (!string.IsNullOrWhiteSpace(report.BiosVersion))
        {
            metadata.Add(new DetailsElement
            {
                Key = "BIOS",
                Data = new DetailsLink { Text = report.BiosVersion },
            });
        }

        foreach (var b in report.Batteries)
        {
            var labelPrefix = report.Batteries.Count > 1 ? $"{b.Id} " : string.Empty;
            if (!string.IsNullOrWhiteSpace(b.Manufacturer))
            {
                metadata.Add(new DetailsElement
                {
                    Key = $"{labelPrefix}Battery Mfg",
                    Data = new DetailsLink { Text = b.Manufacturer },
                });
            }
            if (!string.IsNullOrWhiteSpace(b.Chemistry))
            {
                metadata.Add(new DetailsElement
                {
                    Key = $"{labelPrefix}Chemistry",
                    Data = new DetailsLink { Text = b.Chemistry },
                });
            }
            if (b.HealthPercent is double h)
            {
                metadata.Add(new DetailsElement
                {
                    Key = $"{labelPrefix}Health",
                    Data = new DetailsLink { Text = $"{h:0.0}% ({b.HealthLabel})" },
                });
            }
            metadata.Add(new DetailsElement
            {
                Key = $"{labelPrefix}Cycles",
                Data = new DetailsLink
                {
                    Text = b.CycleCount > 0
                        ? b.CycleCount.ToString(CultureInfo.InvariantCulture)
                        : "Not reported",
                },
            });
            metadata.Add(new DetailsElement
            {
                Key = $"{labelPrefix}Capacity",
                Data = new DetailsLink
                {
                    Text = $"{b.FullChargeCapacityMWh:N0} / {b.DesignCapacityMWh:N0} mWh",
                },
            });
        }

        return new Details
        {
            Title = "Battery Summary",
            Body = report.ToSummaryText().Replace("\r\n", "\n").Replace("\n", "  \n"),
            Metadata = [.. metadata],
        };
    }
}
