using HarmonyLib;
using UnityEngine;

namespace DrawnWorlds;

/// <summary>
/// The places the map names, on the game's map: each a pin of the game's, its name written beside it (with the icon
/// chosen, or none), on every player's game that plays the world. The pins are not saved with the player and cannot be
/// taken off: they come back from the map each time the world is played, where the drawing puts them.
/// </summary>
public sealed partial class DrawnWorldsPlugin
{
    /// <summary>The places named, in the world (x, z; stretched as the land is), their pin type (-1: none) and name.</summary>
    internal static List<(Vector3 At, int Pin, string Text)> PlaceNames { get; } = [];

    /// <summary>The pins put for names without an icon, whose icon is hidden (<see cref="HideIcons"/>).</summary>
    private static readonly List<Minimap.PinData> Bare = [];

    /// <summary>
    /// The map reads the player's pins once the world's map is made (Minimap.LoadMapData, which clears the pins first):
    /// the names go on after.
    /// </summary>
    [HarmonyPatch(typeof(Minimap), "LoadMapData")]
    private static class ShowNames
    {
        private static void Postfix(Minimap __instance)
        {
            Bare.Clear();
            foreach (var (at, pin, text) in PlaceNames)
            {
                var type = pin < 0 ? Minimap.PinType.None : (Minimap.PinType)pin;
                var added = __instance.AddPin(at, type, text, save: false, isChecked: false);
                if (pin < 0)
                {
                    Bare.Add(added);
                }
            }
            if (PlaceNames.Count > 0)
            {
                Log.LogInfo($"{PlaceNames.Count} place(s) the map names put on the game's map.");
            }
        }
    }

    /// <summary>
    /// A pin of no icon still shows the pin's own picture (an orange target): the game makes each pin's picture as it
    /// draws the map (Minimap.UpdatePins, again when the map changes size), so a name without an icon has its picture
    /// hidden after, leaving the name alone.
    /// </summary>
    [HarmonyPatch(typeof(Minimap), "UpdatePins")]
    private static class HideIcons
    {
        private static void Postfix()
        {
            foreach (var pin in Bare)
            {
                if (pin.m_iconElement != null && pin.m_iconElement.enabled)
                {
                    pin.m_iconElement.enabled = false;
                }
            }
        }
    }
}
