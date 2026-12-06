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

    /// <summary>
    /// The map reads the player's pins once the world's map is made (Minimap.LoadMapData, which clears the pins first):
    /// the names go on after.
    /// </summary>
    [HarmonyPatch(typeof(Minimap), "LoadMapData")]
    private static class ShowNames
    {
        private static void Postfix(Minimap __instance)
        {
            foreach (var (at, pin, text) in PlaceNames)
            {
                var type = pin < 0 ? Minimap.PinType.None : (Minimap.PinType)pin;
                __instance.AddPin(at, type, text, save: false, isChecked: false);
            }
            if (PlaceNames.Count > 0)
            {
                Log.LogInfo($"{PlaceNames.Count} place(s) the map names put on the game's map.");
            }
        }
    }
}
