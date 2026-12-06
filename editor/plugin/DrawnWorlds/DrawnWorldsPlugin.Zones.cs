using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DrawnWorlds;

/// <summary>
/// The zones the map draws, on the game's map, for each player as they find them: nothing of a zone shows until the
/// player has been in it; then its name (with its icon, or alone) and its outline, in its colour, where the player's map
/// is explored (by them, or from a cartography table), so the map never tells where a zone ends before the player saw
/// it. The zones a player found are kept with their character, by world.
/// </summary>
public sealed partial class DrawnWorldsPlugin
{
    /// <summary>A zone in the world: its pin type (-1: none), colour, where its name is written, and its name.</summary>
    internal sealed class ZoneInfo(int pin, Color32 colour, Vector3 label, string text)
    {
        public int Pin { get; } = pin;
        public Color32 Colour { get; } = colour;
        public Vector3 Label { get; } = label;
        public string Text { get; } = text;
    }

    /// <summary>The zones of the world running, numbered 1 up by their place here (none when it has none or is not drawn).</summary>
    internal static List<ZoneInfo> Zones { get; } = [];

    /// <summary>Each cell's zone (1 up, 0 none), as the map keeps it; null without zones.</summary>
    private static byte[] _zoneCells;

    /// <summary>Counts the worlds' zones put in use, so that the map's own state is made again for another world.</summary>
    internal static int ZonesOf { get; private set; }

    /// <summary>Puts a world's zones in use (none for a world without).</summary>
    private static void UseZones((int Icon, int Colour, int Column, int Row, string Text)[] zones, byte[] cells)
    {
        Zones.Clear();
        foreach (var (icon, colour, column, row, text) in zones)
        {
            DrawnLand.CenterOf(column, row, out float x, out float z);
            var rgb = new Color32((byte)(colour >> 16), (byte)(colour >> 8), (byte)colour, 255);
            Zones.Add(new ZoneInfo(DrawnLand.NameIconPins[icon], rgb, new Vector3(x * Stretch, 0f, z * Stretch), text));
        }
        _zoneCells = Zones.Count > 0 ? cells : null;
        ZonesOf++;
    }

    /// <summary>The zone at a world point (1 up), or 0.</summary>
    internal static int ZoneAt(float x, float z) =>
        _zoneCells != null && DrawnLand.CellAt(x / Stretch, z / Stretch, out int column, out int row) ? _zoneCells[row * DrawnLand.Size + column] : 0;

    /// <summary>The map gets the zones' keeper as it starts.</summary>
    [HarmonyPatch(typeof(Minimap), "Start")]
    private static class AddZoneMap
    {
        private static void Postfix(Minimap __instance) => __instance.gameObject.AddComponent<ZoneMap>();
    }

    /// <summary>
    /// A pin of no icon still shows the pin's own picture (an orange target): the game makes each pin's picture as it
    /// draws the map (Minimap.UpdatePins, again when the map changes size), so a zone's name without an icon has its
    /// picture hidden after, leaving the name alone.
    /// </summary>
    [HarmonyPatch(typeof(Minimap), "UpdatePins")]
    private static class HideIcons
    {
        private static void Postfix(Minimap __instance)
        {
            if (__instance.GetComponent<ZoneMap>() is { } zones)
            {
                zones.HideIcons();
            }
        }
    }
}

/// <summary>
/// The zones on the game's map, for the local player: which they found, their names' pins, and the picture of their
/// outlines laid over the large map and the minimap (each pixel the map's own, so it pans and zooms with it).
/// </summary>
internal sealed class ZoneMap : MonoBehaviour
{
    private static readonly AccessTools.FieldRef<Minimap, bool> Generated = AccessTools.FieldRefAccess<Minimap, bool>("m_hasGenerated");
    private static readonly AccessTools.FieldRef<Minimap, System.Collections.BitArray> Explored = AccessTools.FieldRefAccess<Minimap, System.Collections.BitArray>("m_explored");
    private static readonly AccessTools.FieldRef<Minimap, System.Collections.BitArray> ExploredOthers = AccessTools.FieldRefAccess<Minimap, System.Collections.BitArray>("m_exploredOthers");

    private Minimap _map;

    /// <summary>The zones in use when this was made ready (another world's: made again).</summary>
    private int _of = -1;

    /// <summary>The zones the player found (1 up).</summary>
    private readonly HashSet<int> _found = [];

    /// <summary>The key the player's character keeps the zones they found under, for this world.</summary>
    private string _key;

    /// <summary>Each zone's outline, as the map's pixels (index y × size + x), 1 up (0 unused).</summary>
    private List<int>[] _outline;

    /// <summary>The outline pixels drawn so far.</summary>
    private bool[] _drawn;

    private Texture2D _picture;
    private RawImage _large, _small;
    private readonly List<Minimap.PinData> _pins = [];
    private readonly List<Minimap.PinData> _bare = [];
    private float _lookTimer, _drawTimer;

    private void Awake() => _map = GetComponent<Minimap>();

    private void Update()
    {
        var player = Player.m_localPlayer;
        if (player == null || !Generated(_map))
        {
            return;
        }
        if (_of != DrawnWorldsPlugin.ZonesOf)
        {
            Ready(player);
        }
        if (DrawnWorldsPlugin.Zones.Count == 0)
        {
            return;
        }
        if (Due(ref _lookTimer, 0.5f))
        {
            Look(player);
        }
        if (Due(ref _drawTimer, 1f))
        {
            Draw();
        }
    }

    /// <summary>Whether a timer counting the frames' time has reached its period: then it starts again.</summary>
    private static bool Due(ref float timer, float period)
    {
        timer += Time.deltaTime;
        if (timer < period)
        {
            return false;
        }
        timer = 0f;
        return true;
    }

    /// <summary>Finds the zone the player stands in, the first time they are in it.</summary>
    private void Look(Player player)
    {
        var at = player.transform.position;
        int zone = DrawnWorldsPlugin.ZoneAt(at.x, at.z);
        if (zone > 0 && !_found.Contains(zone))
        {
            Find(player, zone);
        }
    }

    private void LateUpdate()
    {
        // The map pans and zooms by the part of its picture it shows: the outlines show the same part.
        if (_large != null)
        {
            _large.uvRect = _map.m_mapImageLarge.uvRect;
        }
        if (_small != null)
        {
            _small.uvRect = _map.m_mapImageSmall.uvRect;
        }
    }

    private void OnDestroy()
    {
        if (_picture != null)
        {
            Destroy(_picture);
        }
    }

    /// <summary>Makes ready for the world's zones: the outlines worked out, the zones found read, their pins put.</summary>
    private void Ready(Player player)
    {
        _of = DrawnWorldsPlugin.ZonesOf;
        Forget();
        var zones = DrawnWorldsPlugin.Zones;
        if (zones.Count == 0)
        {
            return;
        }
        int size = _map.m_textureSize;
        float pixel = _map.m_pixelSize;
        _outline = Outlines(PixelZones(size, pixel), size, zones.Count);
        _drawn = new bool[size * size];
        _picture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        _picture.SetPixels32(new Color32[size * size]);
        _picture.Apply();
        _large = Over(_map.m_mapImageLarge);
        _small = Over(_map.m_mapImageSmall);
        _key = "DrawnWorlds.zones." + ZNet.instance.GetWorldUID();
        foreach (int z in Kept(player, zones.Count))
        {
            _found.Add(z);
            Pin(z);
        }
        DrawnWorldsPlugin.Log.LogInfo($"{zones.Count} zone(s) on the map ({size} pixels of {pixel} m across, outlines of {string.Join(", ", [.. _outline.Skip(1).Select(o => o.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))])} pixels), {_found.Count} found by this character.");
        Draw();
    }

    /// <summary>Takes away what the last world's zones put on the map: their pins and pictures.</summary>
    private void Forget()
    {
        foreach (var pin in _pins)
        {
            _map.RemovePin(pin);
        }
        _pins.Clear();
        _bare.Clear();
        _found.Clear();
        if (_large == null)
        {
            return;
        }
        Destroy(_large.gameObject);
        Destroy(_small.gameObject);
        Destroy(_picture);
        _large = _small = null;
        _picture = null;
    }

    /// <summary>
    /// Each map pixel's zone, at its middle (the game's pixel x is at (x - size / 2) × its size, as the map draws it).
    /// </summary>
    private static byte[] PixelZones(int size, float pixel)
    {
        byte[] zoneOf = new byte[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                zoneOf[y * size + x] = (byte)DrawnWorldsPlugin.ZoneAt((x - size / 2) * pixel, (y - size / 2) * pixel);
            }
        }
        return zoneOf;
    }

    /// <summary>Each zone's outline (from 1): its pixels with a pixel of another zone, or of none, round them.</summary>
    private static List<int>[] Outlines(byte[] zoneOf, int size, int count)
    {
        var outline = new List<int>[count + 1];
        for (int z = 1; z <= count; z++)
        {
            outline[z] = [];
        }
        for (int i = 0; i < zoneOf.Length; i++)
        {
            int z = zoneOf[i];
            if (z != 0 && OnEdge(zoneOf, size, i % size, i / size))
            {
                outline[z].Add(i);
            }
        }
        return outline;
    }

    /// <summary>Whether a pixel of a zone has a pixel of another zone, of none or off the map round it.</summary>
    private static bool OnEdge(byte[] zoneOf, int size, int x, int y)
    {
        int z = zoneOf[y * size + x];
        for (int ny = y - 1; ny <= y + 1; ny++)
        {
            for (int nx = x - 1; nx <= x + 1; nx++)
            {
                if (nx < 0 || ny < 0 || nx >= size || ny >= size || zoneOf[ny * size + nx] != z)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>The zones (1 to count) the character found before, as kept with it.</summary>
    private IEnumerable<int> Kept(Player player, int count)
    {
        if (!player.m_customData.TryGetValue(_key, out string kept))
        {
            yield break;
        }
        foreach (string part in kept.Split(','))
        {
            if (int.TryParse(part, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int z) && z >= 1 && z <= count)
            {
                yield return z;
            }
        }
    }

    /// <summary>Paints a found zone's outline where it is explored and not painted yet; whether any pixel was.</summary>
    private bool DrawOutline(int zone, System.Collections.BitArray explored, System.Collections.BitArray others, int size)
    {
        var colour = DrawnWorldsPlugin.Zones[zone - 1].Colour;
        bool changed = false;
        foreach (int i in _outline[zone])
        {
            if (!_drawn[i] && (explored[i] || others[i]))
            {
                _drawn[i] = true;
                _picture.SetPixel(i % size, i / size, colour);
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>A picture of the outlines over a map's picture, the same size, taking no clicks.</summary>
    private RawImage Over(RawImage map)
    {
        var go = new GameObject("DrawnWorldsZones", typeof(RectTransform));
        go.transform.SetParent(map.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.AddComponent<RawImage>();
        image.texture = _picture;
        image.raycastTarget = false;
        image.uvRect = map.uvRect;
        return image;
    }

    /// <summary>The player is in a zone for the first time: found, kept with the character, its name on the map.</summary>
    private void Find(Player player, int zone)
    {
        _found.Add(zone);
        player.m_customData[_key] = string.Join(",", [.. _found.OrderBy(z => z).Select(z => z.ToString(System.Globalization.CultureInfo.InvariantCulture))]);
        Pin(zone);
        DrawnWorldsPlugin.Log.LogInfo($"Zone {zone} found: {DrawnWorldsPlugin.Zones[zone - 1].Text}.");
        MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, DrawnWorldsPlugin.Zones[zone - 1].Text);
        Draw();
    }

    /// <summary>A found zone's name on the map, not saved with the player (it comes from the drawing each time).</summary>
    private void Pin(int zone)
    {
        var info = DrawnWorldsPlugin.Zones[zone - 1];
        var type = info.Pin < 0 ? Minimap.PinType.None : (Minimap.PinType)info.Pin;
        var pin = _map.AddPin(info.Label, type, info.Text, save: false, isChecked: false);
        _pins.Add(pin);
        if (info.Pin < 0)
        {
            _bare.Add(pin);
        }
    }

    /// <summary>The found zones' outlines, where the map is explored, onto the picture.</summary>
    private void Draw()
    {
        if (_picture == null)
        {
            return;
        }
        var explored = Explored(_map);
        var others = ExploredOthers(_map);
        int size = _map.m_textureSize;
        bool changed = false;
        foreach (int z in _found)
        {
            changed |= DrawOutline(z, explored, others, size);
        }
        if (changed)
        {
            _picture.Apply();
            DrawnWorldsPlugin.Log.LogDebug($"Zone outlines drawn: {_drawn.Count(d => d)} pixels.");
        }
    }

    /// <summary>Hides the picture of the pins of names without an icon (the game draws its own there).</summary>
    internal void HideIcons()
    {
        foreach (var pin in _bare)
        {
            if (pin.m_iconElement != null && pin.m_iconElement.enabled)
            {
                pin.m_iconElement.enabled = false;
            }
        }
    }
}
