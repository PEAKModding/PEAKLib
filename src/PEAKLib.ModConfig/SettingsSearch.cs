using System;
using System.Linq;

namespace PEAKLib.ModConfig;

internal sealed class SettingsSearch
{
    private readonly string[] terms;

    public SettingsSearch(string query)
    {
        terms = query
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(Compact)
            .Where(term => term.Length > 0)
            .ToArray();
    }

    public bool IsEmpty => terms.Length == 0;

    public bool MatchesMod(IBepInExProperty setting) => Matches(setting, modOnly: true);

    public bool Matches(IBepInExProperty setting) => Matches(setting, modOnly: false);

    private bool Matches(IBepInExProperty setting, bool modOnly)
    {
        if (IsEmpty)
            return true;

        var definition = setting.ConfigBase.Definition;
        var mod = Compact(setting.Pluginfo.Metadata.Name);
        var category = Compact(setting.GetCategory());
        var section = modOnly ? "" : Compact(definition.Section);
        var key = modOnly ? "" : Compact(definition.Key);
        var display = modOnly ? "" : Compact(setting.GetDisplayName());

        // Terms can match different fields, but must all describe this same setting.
        foreach (var term in terms)
        {
            if (
                !mod.Contains(term, StringComparison.OrdinalIgnoreCase)
                && !category.Contains(term, StringComparison.OrdinalIgnoreCase)
                && !section.Contains(term, StringComparison.OrdinalIgnoreCase)
                && !key.Contains(term, StringComparison.OrdinalIgnoreCase)
                && !display.Contains(term, StringComparison.OrdinalIgnoreCase)
            )
                return false;
        }

        return true;
    }

    private static string Compact(string value) =>
        value.Replace(" ", "").Replace("_", "").Replace("-", "");
}
