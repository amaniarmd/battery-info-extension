using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace BatteryInfo;

public partial class BatteryInfoCommandsProvider : CommandProvider
{
    private readonly ICommandItem[] _commands;

    public BatteryInfoCommandsProvider()
    {
        DisplayName = "Battery Info";
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");

        var page = new BatteryInfoPage();
        _commands =
        [
            new CommandItem(page)
            {
                Title = DisplayName,
                Subtitle = "Check battery health, cycle count, capacity, and laptop model",
            },
        ];
    }

    public override ICommandItem[] TopLevelCommands() => _commands;
}
