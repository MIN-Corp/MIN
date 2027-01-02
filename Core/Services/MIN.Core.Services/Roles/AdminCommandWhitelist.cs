using MIN.Core.Services.Contracts.Interfaces.Roles;

namespace MIN.Core.Services.Roles;

/// <inheritdoc cref="IAdminCommandWhitelist"/>
public class AdminCommandWhitelist : IAdminCommandWhitelist
{
    private readonly static HashSet<string> allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "kick", "ban", "unban", "blacklist", "participants", "clear", "help"
    };

    bool IAdminCommandWhitelist.IsAllowed(string commandName) => allowed.Contains(commandName);
}
