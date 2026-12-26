using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;
using UnityEngine;
using BuildingType = DaggerfallConnect.DFLocation.BuildingTypes;

namespace DFU_QoL
{
    public sealed class CompassMarkers : MonoBehaviour
    {
        static CompassMarkers instance;
        DaggerfallHUD hud;
        MarkerLayer layer;

        internal static void Install()
        {
            if (instance)
                return;
            var host = new GameObject("DFU QoL Compass Markers");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<CompassMarkers>();
        }

        void Update()
        {
            if (!DaggerfallUI.HasInstance)
                return;

            var current = DaggerfallUI.Instance.DaggerfallHUD;
            if (current == null || current == hud)
                return;

            Detach();
            hud = current;
            layer = new MarkerLayer(hud);
            hud.ParentPanel.Components.Add(layer);
        }

        void OnDestroy()
        {
            Detach();
        }

        void Detach()
        {
            if (hud == null)
                return;
            hud.ParentPanel.Components.Remove(layer);
            layer.Dispose();
            hud = null;
            layer = null;
        }

        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        internal static HashSet<int> GetQuestBuildings(DFLocation location, IEnumerable<BuildingSummary> buildings,
            bool trackedOnly = false)
        {
            var questBuildings = new HashSet<int>();
            foreach (ulong uid in QuestMachine.Instance.GetAllActiveQuests())
            {
                if (trackedOnly && !QuestObjectiveTracker.Instance.TrackedQuests.Contains(uid))
                    continue;
                var quest = QuestMachine.Instance.GetQuest(uid);
                if (quest != null && !quest.QuestComplete)
                    questBuildings.UnionWith(EnhancedQuestJournal.GetLocalObjectiveBuildings(quest, location, buildings));
            }

            return questBuildings;
        }

        internal static Texture2D GetBuildingIcon(BuildingType type, bool quest)
        {
            return GetIcon(Glyph(type, quest));
        }

        internal static Texture2D DungeonEntranceIcon =>
            GetIcon("..###../.#...#./#.....#/##...##/##...##/##...##/#######");

        internal static IEnumerable<Vector3> GetDungeonEntrances(DaggerfallLocation location)
        {
            if (!location)
                yield break;

            foreach (var collection in location.StaticDoorCollections)
                for (int i = 0; i < collection.Doors.Length; i++)
                    if (collection.Doors[i].doorType == DoorTypes.DungeonEntrance)
                        yield return collection.GetDoorPosition(i);
        }

        internal static bool WasMarkedOnMap(int mapId, int buildingKey)
        {
            string buildingName = null;
            bool known = false;
            bool directions = false;
            bool marked = false;
            GameManager.Instance.TalkManager.IsBuildingQuestResource(
                mapId, buildingKey, ref buildingName, ref known, ref directions, ref marked);
            return marked;
        }

        static Texture2D GetIcon(string glyph)
        {
            Texture2D texture;
            if (icons.TryGetValue(glyph, out texture))
                return texture;

            texture = new Texture2D(9, 9, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[81];
            for (int y = 0; y < 7; y++)
            {
                for (int x = 0; x < 7; x++)
                {
                    if (glyph[y * 8 + x] != '#')
                        continue;
                    int pixel = (7 - y) * 9 + x + 1;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if (pixels[pixel + dy * 9 + dx].a == 0)
                                pixels[pixel + dy * 9 + dx] = new Color32(27, 21, 17, 255);
                    pixels[pixel] = new Color32(255, 255, 255, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            icons.Add(glyph, texture);
            return texture;
        }

        static string Glyph(BuildingType type, bool quest)
        {
            if (quest)
                return "...#.../..###../.#####./###.###/.#####./..###../...#...";

            switch (type)
            {
                case BuildingType.Alchemist:      return "..###../...#.../...#.../..#.#../.#...#./.#####./..###..";
                case BuildingType.Armorer:        return "..###../.#####./.#####./.#####./..###../..###../...#...";
                case BuildingType.Bank:           return "...#.../.#####./#######/.#.#.#./.#.#.#./#######/.......";
                case BuildingType.Bookseller:     return "......#/..##.##/.##.##./.#..#../.#.##../.###.../##.....";
                case BuildingType.ClothingStore:  return ".##.##./###.###/#######/..###../..###../..###../.......";
                case BuildingType.FurnitureStore: return "..###../..#..../..#..../..####./..####./..#..#./.......";
                case BuildingType.GemStore:       return ".#####./##.#.##/#######/.#####./..###../...#.../.......";
                case BuildingType.GeneralStore:   return "..###../..#.#../.#####./.#...#./.#...#./.#####./.......";
                case BuildingType.Library:        return "###.###/#.###.#/##.#.##/#..#..#/##.#.##/###.###/.......";
                case BuildingType.GuildHall:      return ".#####./.#...#./.#.#.#./.#####./.#...../.#...../.#.....";
                case BuildingType.PawnShop:       return "...#.../#######/.#.#.#./##.#.##/...#.../..###../.......";
                case BuildingType.WeaponSmith:    return "......#/.....##/....##./.#.##../..##.../..##.../##..#..";
                case BuildingType.Temple:         return "...#.../..###../...#.../..###../.#####./.##.##./.##.##.";
                case BuildingType.Tavern:         return "......./.####../.#..##./.#..#.#/.#..##./.####../..##...";
                case BuildingType.Palace:         return ".#.#.#./.#####./.#####./..###../.#####./.##.##./.##.##.";
                case BuildingType.HouseForSale:   return "...#.../..###../.#####./.#...#./.#.#.#./.#####./...#...";
                case BuildingType.Ship:           return "...#.../...##../...###./...####/...#.../#######/.#####.";
                default:                           return "...#.../..###../.#####./###.###/.##.##./.##.##./.......";
            }
        }

        sealed class MarkerLayer : BaseScreenComponent
        {
            const float refreshInterval = 0.6f;
            const float halfCompassAngle = 45f;
            const float nameAngle = 6f;
            // Compass bounds in the classic large HUD's 320 x 46 layout.
            static readonly Rect largeCompassLayout = new Rect(275f / 320f, 2f / 46f, 43f / 320f, 42f / 46f);
            readonly HUDCompass compass;
            readonly HUDLarge largeHud;
            readonly List<BuildingSummary> buildings = new List<BuildingSummary>();
            readonly List<Marker> markers = new List<Marker>();
            readonly List<VisibleMarker> visible = new List<VisibleMarker>();
            readonly List<float> occupied = new List<float>();
            readonly TextLabel markerName = new TextLabel { ShadowColor = Color.black };
            DaggerfallLocation location;
            BuildingDirectory directory;
            Vector3 blockOrigin;
            float nextRefresh;
            float nextEnemyCheck;
            bool enemiesNearby;
            readonly Dictionary<int, string> buildingNames = new Dictionary<int, string>();

            struct Marker
            {
                public Vector3 LocalPosition;
                public BuildingType Type;
                public bool Quest;
                public bool Tracked;
                public bool Entrance;
                public string Name;
            }

            struct VisibleMarker
            {
                public Marker Marker;
                public float X;
                public float Distance;
                public float Angle;
            }

            public MarkerLayer(DaggerfallHUD hud)
            {
                compass = hud.HUDCompass;
                largeHud = hud.LargeHUD;
                var screenPanel = new Panel();
                screenPanel.Components.Add(markerName);
            }

            public override void Draw()
            {
                if (Event.current.type != EventType.Repaint || !GameManager.HasInstance ||
                    (!compass.Enabled && !largeHud.Enabled))
                    return;
                var camera = largeHud.Enabled ? largeHud.CompassCamera : compass.CompassCamera;
                if (!camera)
                    return;

                var game = GameManager.Instance;
                if (!game.IsPlayingGame())
                {
                    nextEnemyCheck = 0;
                    return;
                }

                Rect bounds = new Rect(compass.Position, compass.Size);
                float scale = Mathf.Min(compass.Scale.x, compass.Scale.y);
                if (largeHud.Enabled)
                {
                    Rect largeBounds = largeHud.Rectangle;
                    bounds = new Rect(largeBounds.x + largeBounds.width * largeCompassLayout.x,
                                      largeBounds.y + largeBounds.height * largeCompassLayout.y,
                                      largeBounds.width * largeCompassLayout.width,
                                      largeBounds.height * largeCompassLayout.height);
                    scale = Mathf.Min(largeBounds.width / 320f, largeBounds.height / 46f);
                }
                if (ModSettings.CompassEnemyAlertEnabled)
                {
                    if (Time.unscaledTime >= nextEnemyCheck)
                    {
                        enemiesNearby = game.AreEnemiesNearby(true);
                        nextEnemyCheck = Time.unscaledTime + 0.25f;
                    }
                    if (enemiesNearby)
                        DrawEnemyOutline(bounds, scale);
                }
                else
                {
                    nextEnemyCheck = 0;
                }

                var gps = game.PlayerGPS;
                if (game.IsPlayerInside || !gps || !gps.IsPlayerInLocationRect)
                    return;

                var current = game.StreamingWorld.CurrentPlayerLocationObject;
                if (!current || current.Summary.MapID != gps.CurrentMapID)
                    return;

                if (current != location)
                {
                    location = current;
                    directory = current.GetComponent<BuildingDirectory>();
                    buildings.Clear();
                    buildingNames.Clear();
                    markers.Clear();
                    nextRefresh = 0;
                    if (directory)
                    {
                        foreach (BuildingType type in Enum.GetValues(typeof(BuildingType)))
                            buildings.AddRange(directory.GetBuildingsOfType(type));
                        var tile = TerrainHelper.GetLocationTerrainTileOrigin(directory.LocationData);
                        blockOrigin = new Vector3(tile.X * RMBLayout.RMBTileSide, 0,
                                                  tile.Y * RMBLayout.RMBTileSide);
                    }
                }

                if (Time.unscaledTime >= nextRefresh)
                {
                    Refresh(gps);
                    nextRefresh = Time.unscaledTime + refreshInterval;
                }

                DrawMarkers(game.PlayerObject.transform.position, camera.transform.eulerAngles.y, bounds, 10f * scale);
            }

            static void DrawEnemyOutline(Rect bounds, float scale)
            {
                float width = Mathf.Max(1f, scale);
                if (bounds.width <= width * 2 || bounds.height <= width * 2)
                    return;
                var color = new Color32(209, 34, 52, 200);
                var texture = Texture2D.whiteTexture;
                DaggerfallUI.DrawTexture(new Rect(bounds.x, bounds.y, bounds.width, width),
                    texture, ScaleMode.StretchToFill, true, color);
                DaggerfallUI.DrawTexture(new Rect(bounds.x, bounds.yMax - width, bounds.width, width),
                    texture, ScaleMode.StretchToFill, true, color);
                DaggerfallUI.DrawTexture(new Rect(bounds.x, bounds.y + width, width, bounds.height - width * 2),
                    texture, ScaleMode.StretchToFill, true, color);
                DaggerfallUI.DrawTexture(new Rect(bounds.xMax - width, bounds.y + width, width, bounds.height - width * 2),
                    texture, ScaleMode.StretchToFill, true, color);
            }

            void Refresh(PlayerGPS gps)
            {
                markers.Clear();
                foreach (var entrance in GetDungeonEntrances(location))
                    markers.Add(new Marker
                    {
                        LocalPosition = location.transform.InverseTransformPoint(entrance),
                        Entrance = true,
                        Name = "Dungeon Entrance",
                    });
                if (!directory)
                    return;
                var tracker = QuestObjectiveTracker.Instance;
                var trackedBuildings = GetQuestBuildings(directory.LocationData, buildings, true);
                var questBuildings = tracker.TrackedMarkersOnly ? trackedBuildings : GetQuestBuildings(directory.LocationData, buildings);

                foreach (var building in buildings)
                {
                    bool quest = questBuildings.Contains(building.buildingKey);
                    if (!gps.HasDiscoveredBuilding(building.buildingKey) &&
                        !(quest && WasMarkedOnMap(gps.CurrentMapID, building.buildingKey)))
                        continue;

                    int x, y, record;
                    BuildingDirectory.ReverseBuildingKey(building.buildingKey, out x, out y, out record);
                    string name;
                    if (!buildingNames.TryGetValue(building.buildingKey, out name))
                    {
                        var data = directory.LocationData;
                        name = BuildingNames.GetName(building.NameSeed, building.BuildingType, building.FactionId,
                            TextManager.Instance.GetLocalizedLocationName(data.MapTableData.MapId, data.Name),
                            TextManager.Instance.GetLocalizedRegionName(data.RegionIndex));
                        buildingNames[building.buildingKey] = name;
                    }
                    markers.Add(new Marker
                    {
                        LocalPosition = blockOrigin + new Vector3(x * RMBLayout.RMBSide, 0, y * RMBLayout.RMBSide) +
                                        building.Position,
                        Type = building.BuildingType,
                        Quest = quest,
                        Tracked = trackedBuildings.Contains(building.buildingKey),
                        Name = name,
                    });
                }
            }

            void DrawMarkers(Vector3 player, float heading, Rect bounds, float size)
            {
                visible.Clear();
                occupied.Clear();
                if (size <= 0 || bounds.width < size)
                    return;

                foreach (var marker in markers)
                {
                    Vector3 delta = location.transform.TransformPoint(marker.LocalPosition) - player;
                    float angle = Mathf.DeltaAngle(heading, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
                    if (Mathf.Abs(angle) > halfCompassAngle)
                        continue;
                    visible.Add(new VisibleMarker
                    {
                        Marker = marker,
                        X = bounds.x + size / 2 + (bounds.width - size) *
                            Mathf.InverseLerp(-halfCompassAngle, halfCompassAngle, angle),
                        Distance = new Vector2(delta.x, delta.z).magnitude,
                        Angle = Mathf.Abs(angle),
                    });
                }

                visible.Sort((left, right) =>
                {
                    int priority = right.Marker.Tracked.CompareTo(left.Marker.Tracked);
                    if (priority != 0)
                        return priority;
                    priority = (right.Marker.Entrance || right.Marker.Quest)
                        .CompareTo(left.Marker.Entrance || left.Marker.Quest);
                    return priority != 0 ? priority : left.Distance.CompareTo(right.Distance);
                });
                float closestAngle = nameAngle;
                string focusedName = null;
                foreach (var item in visible)
                {
                    bool overlaps = false;
                    foreach (float x in occupied)
                        overlaps |= Mathf.Abs(x - item.X) < size;
                    if (overlaps)
                        continue;
                    occupied.Add(item.X);

                    float fade = Mathf.InverseLerp(6f, RMBLayout.RMBSide * 3f, item.Distance);
                    var near = item.Marker.Tracked ? DaggerfallUI.DaggerfallDefaultTextColor :
                        item.Marker.Quest ? new Color(1f, 0.82f, 0.32f) : new Color(0.94f, 0.9f, 0.77f);
                    var tint = Color.Lerp(near, new Color(0.7f, 0.68f, 0.62f, 0.22f), fade);
                    var rect = new Rect(item.X - size / 2, bounds.y - size, size, size);
                    var icon = item.Marker.Entrance ? DungeonEntranceIcon : GetBuildingIcon(item.Marker.Type, item.Marker.Quest);
                    DaggerfallUI.DrawTexture(rect, icon, ScaleMode.StretchToFill, true, tint);
                    if (item.Angle < closestAngle && !string.IsNullOrWhiteSpace(item.Marker.Name))
                    {
                        closestAngle = item.Angle;
                        focusedName = item.Marker.Name;
                    }
                }
                if (focusedName == null)
                    return;

                if (markerName.Text != focusedName)
                    markerName.Text = focusedName;
                float textScale = Mathf.Max(0.75f, size / 10f);
                if (!Mathf.Approximately(markerName.TextScale, textScale))
                    markerName.TextScale = textScale;
                float labelLeft = Mathf.Clamp(bounds.center.x - markerName.TextWidth / 2f, 4f,
                    Mathf.Max(4f, Screen.width - markerName.TextWidth - 4f));
                markerName.Position = new Vector2(labelLeft, bounds.y - size - markerName.TextHeight - 3f);
                markerName.Draw();
            }

        }
    }
}
