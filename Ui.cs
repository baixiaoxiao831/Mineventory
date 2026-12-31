using Terraria.Localization;

namespace Mineventory;

internal static class Ui {
    const string Prefix = "Mods.Mineventory.UI.";
    internal static string Get(string key) => Language.GetTextValue(Prefix + key);
    internal static string Get(string key, params object[] args) => Language.GetTextValue(Prefix + key, args);
}
