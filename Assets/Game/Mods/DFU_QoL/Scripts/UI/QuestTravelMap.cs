using System.Collections.Generic;
using System.Linq;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DFU_QoL
{
    public sealed class QuestTravelMap : DaggerfallTravelMapWindow
    {
        struct Destination
        {
            public int Region;
            public DFPosition Pixel;
            public ulong QuestUid;
            public string Name;
        }

        static Texture2D markerTexture;
        static readonly Texture2D[] playerMarkerTextures = new Texture2D[72];
        TextLabel markerLabel;
        Button markersButton;
        Button poiButton;
        static bool showPoi;
        static Texture2D poiTexture;
        static Texture2D capitalTexture;
        Button trackingButton;
        readonly List<KeyValuePair<Vector2, Destination[]>> markerHits = new List<KeyValuePair<Vector2, Destination[]>>();
        QuestObjectiveTracker Tracker => QuestObjectiveTracker.Instance;

        readonly List<Destination> destinations = new List<Destination>();
        readonly Dictionary<int, Vector2> overviewPositions = new Dictionary<int, Vector2>();

        public QuestTravelMap(IUserInterfaceManager uiManager) : base(uiManager) { }

        protected override void AtButtonClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            if (!ModSettings.EnhancedMapEnabled)
            {
                base.AtButtonClickHandler(sender, position);
                return;
            }

            int region = GetPlayerRegion();
            if (region < 0 || region >= DaggerfallUnity.Instance.ContentReader.MapFileReader.RegionCount)
            {
                base.AtButtonClickHandler(sender, position);
                return;
            }

            var player = TravelTimeCalculator.GetPlayerTravelPosition();
            Vector2 pixel = GetRegionPixel(new Vector2(player.X, player.Y), region);
            mouseOverRegion = region;
            OpenRegionPanel(region);
            if (selectedRegion != region || selectedRegionMapNames == null)
                return;

            Rect bounds = regionTextureOverlayPanelRect;
            float best = float.PositiveInfinity;
            for (int i = 0; i < selectedRegionMapNames.Length; i++)
            {
                Vector2 origin;
                if (!offsetLookup.TryGetValue(selectedRegionMapNames[i], out origin))
                    continue;
                Vector2 local = pixel - origin;
                if (local.x < 0 || local.x >= bounds.width || local.y < 0 || local.y >= bounds.height)
                    continue;
                float distance = (local - bounds.size / 2).sqrMagnitude;
                if (distance >= best)
                    continue;
                best = distance;
                mapIndex = i;
            }

            Vector2 mapOrigin;
            if (offsetLookup.TryGetValue(selectedRegionMapNames[mapIndex], out mapOrigin))
            {
                zoom = true;
                zoomPosition = pixel - mapOrigin + new Vector2(0, bounds.y);
                SetupArrowButtons();
                UpdateMapTextures();
                base.ZoomMapTextures();
            }
            locationSelected = false;
            base.AtButtonClickHandler(sender, position);
            UpdateRegionLabel();
        }

        Vector2 GetRegionPixel(Vector2 pixel, int region)
        {
            if (region == betonyIndex)
                return (pixel - new Vector2(60, 212)) * GetRegionMapScale(region);
            if (region == 61)
            {
                var anchor = new Vector2(440, 340);
                return anchor + (pixel - anchor) * 4;
            }
            return pixel;
        }

        protected override void Setup()
        {
            base.Setup();
            regionTextureOverlayPanel.OnMouseScrollUp += sender => SetWheelZoom(true);
            regionTextureOverlayPanel.OnMouseScrollDown += sender => SetWheelZoom(false);
            const float rightEdge = 318f;
            const float buttonGap = 4f;
            markersButton = DaggerfallUI.AddButton(new Rect(0, 1, 0, 10), NativePanel);
            markersButton.BackgroundColor = Color.clear;
            markersButton.Label.TextScale = 0.65f;
            markersButton.Label.HorizontalAlignment = HorizontalAlignment.Right;
            markersButton.Label.Text = "Show Quest Markers: Off";
            float markersWidth = markersButton.Label.TextWidth + 2f;
            markersButton.Size = new Vector2(markersWidth, 10f);
            markersButton.Position = new Vector2(rightEdge - markersWidth, 1f);
            markersButton.OnMouseClick += (sender, position) =>
            {
                ModSettings.ShowAdditionalMapMarkers = !ModSettings.ShowAdditionalMapMarkers;
                UpdateMarkerButton();
            };
            poiButton = DaggerfallUI.AddButton(new Rect(0, 1, 0, 10), NativePanel);
            poiButton.BackgroundColor = Color.clear;
            poiButton.Label.TextScale = 0.65f;
            poiButton.Label.HorizontalAlignment = HorizontalAlignment.Right;
            poiButton.Label.Text = "Show PoE: Off";
            float poiWidth = poiButton.Label.TextWidth + 2f;
            poiButton.Size = new Vector2(poiWidth, 10f);
            poiButton.Position = new Vector2(markersButton.Position.x - buttonGap - poiWidth, 1f);
            poiButton.OnMouseClick += (sender, position) =>
            {
                showPoi = !showPoi;
                UpdateMarkerButton();
            };
            markerLabel = DaggerfallUI.AddTextLabel(DaggerfallUI.SmallFont, Vector2.zero, string.Empty, NativePanel);
            markerLabel.ShadowColor = Color.black;
            trackingButton = DaggerfallUI.AddButton(new Rect(2, 1, 61, 10), NativePanel);
            trackingButton.Label.TextScale = 0.65f;
            trackingButton.OnMouseClick += (sender, position) =>
            {
                Tracker.TrackedMarkersOnly = !Tracker.TrackedMarkersOnly;
                markerHits.Clear();
                UpdateMarkerButton();
            };
            UpdateMarkerButton();
        }

        void UpdateMarkerButton()
        {
            poiButton.Enabled = ModSettings.EnhancedMapEnabled && RegionSelected;
            poiButton.Label.Text = showPoi ? "Show PoE: On" : "Show PoE: Off";
            markersButton.Enabled = ModSettings.EnhancedMapEnabled;
            markersButton.Label.Text = "Show Quest Markers: " +
                (ModSettings.ShowAdditionalMapMarkers ? "On" : "Off");
            trackingButton.Enabled = ModSettings.EnhancedMapEnabled;
            trackingButton.Label.Text = Tracker.TrackedMarkersOnly ? "Quests: Tracked" : "Quests: All";
        }

        public override void Update()
        {
            base.Update();
            if (poiButton != null)
                poiButton.Enabled = ModSettings.EnhancedMapEnabled && RegionSelected;
        }

        public override void OnPush()
        {
            base.OnPush();
            if (markersButton != null)
                UpdateMarkerButton();
            destinations.Clear();
            markerHits.Clear();
            overviewPositions.Clear();
            if (!ModSettings.EnhancedMapEnabled || !GameManager.HasInstance || GameManager.Instance.PlayerEntity == null)
                return;

            var reader = DaggerfallUnity.Instance.ContentReader;
            foreach (var place in EnhancedQuestJournal.GetActiveQuestMapPlaces(this))
            {
                var site = place.SiteDetails;
                DFLocation location;
                if (!reader.GetLocation(site.regionName, site.locationName, out location))
                    continue;

                destinations.Add(new Destination
                {
                    Region = location.RegionIndex,
                    Pixel = MapsFile.LongitudeLatitudeToMapPixel(location.MapTableData.Longitude, location.MapTableData.Latitude),
                    QuestUid = place.ParentQuest.UID,
                    Name = TextManager.Instance.GetLocalizedLocationName(location.MapTableData.MapId, location.Name),
                });
            }
        }

        public override void Draw()
        {
            base.Draw();
            if (Event.current.type != EventType.Repaint)
                return;
            markerHits.Clear();
            if (!Enabled || !ModSettings.EnhancedMapEnabled || markerLabel == null)
                return;
            var shown = destinations.Where(destination => ModSettings.ShowAdditionalMapMarkers &&
                (!Tracker.TrackedMarkersOnly || Tracker.TrackedQuests.Contains(destination.QuestUid)));

            if (!RegionSelected)
            {
                if (regionPickerBitmap == null)
                    return;
                foreach (var group in shown.GroupBy(destination => destination.Region))
                {
                    int region = group.Key;
                    Vector2 position;
                    if (!overviewPositions.TryGetValue(region, out position))
                    {
                        position = FindRegionMarker(region);
                        overviewPositions.Add(region, position);
                    }
                    if (position.x < 0)
                        continue;

                    int count = group.Select(destination => destination.QuestUid).Distinct().Count();
                    DrawOverviewMarker(position, count, group.Any(destination => Tracker.TrackedQuests.Contains(destination.QuestUid)));
                }
                return;
            }

            if (selectedRegionMapNames == null || mapIndex < 0 || mapIndex >= selectedRegionMapNames.Length)
                return;
            Vector2 origin;
            if (!offsetLookup.TryGetValue(selectedRegionMapNames[mapIndex], out origin))
                return;

            Rect bounds = regionTextureOverlayPanelRect;
            var regionDestinations = shown.Where(destination => destination.Region == selectedRegion)
                .GroupBy(destination => new Vector2(destination.Pixel.X, destination.Pixel.Y));
            foreach (var destination in regionDestinations)
            {
                Vector2 pixel = GetRegionPixel(destination.Key, selectedRegion);
                Vector2 position = MapPosition(pixel, origin, bounds.height, zoom ? zoomfactor : 1, zoomOffset);
                if (position.x >= 0 && position.y >= 0 && position.x < bounds.width && position.y < bounds.height)
                {
                    float dotRadius = (zoom ? zoomfactor : 1) * 0.5f;
                    Vector2 padding = DaggerfallUnity.Settings.TravelMapLocationsOutline
                        ? new Vector2(1f / regionTextureOverlayPanel.LocalScale.x, 1f / regionTextureOverlayPanel.LocalScale.y)
                        : Vector2.zero;
                    Vector2 radius = new Vector2(2 * dotRadius + 0.65f, 2 * dotRadius + 0.65f) + padding;
                    bool tracked = destination.Any(target => Tracker.TrackedQuests.Contains(target.QuestUid));
                    DrawMarker(regionTextureOverlayPanel, position, tracked ? radius * 1.35f : radius);
                    DrawMarkerLabel(regionTextureOverlayPanel, position, radius.x, destination.First().Name);
                    markerHits.Add(new KeyValuePair<Vector2, Destination[]>(position + bounds.position, destination.ToArray()));
                }
            }

            if (showPoi && currentDFRegion.MapTable != null)
            {
                var reader = DaggerfallUnity.Instance.ContentReader;
                string regionName = reader.MapFileReader.GetRegionName(selectedRegion);
                for (int index = 0; index < currentDFRegion.MapTable.Length; index++)
                {
                    var location = currentDFRegion.MapTable[index];
                    bool regionSeat = currentDFRegion.MapNames != null && index < currentDFRegion.MapNames.Length &&
                        string.Equals(currentDFRegion.MapNames[index], regionName, System.StringComparison.OrdinalIgnoreCase);
                    if (!regionSeat && location.LocationType != DFRegion.LocationTypes.TownCity &&
                        location.LocationType != DFRegion.LocationTypes.ReligionTemple)
                        continue;
                    var point = MapsFile.LongitudeLatitudeToMapPixel(location.Longitude, location.Latitude);
                    ContentReader.MapSummary summary;
                    if (reader.MapFileReader.GetPoliticIndex(point.X, point.Y) - 128 != selectedRegion ||
                        !reader.HasLocation(point.X, point.Y, out summary) ||
                        summary.MapID != location.MapId || GetPixelColorIndex(summary.LocationType) < 0 ||
                        !checkLocationDiscovered(summary))
                        continue;
                    var position = MapPosition(GetRegionPixel(new Vector2(point.X, point.Y), selectedRegion),
                        origin, bounds.height, zoom ? zoomfactor : 1, zoomOffset);
                    if (position.x >= 0 && position.y >= 0 && position.x < bounds.width && position.y < bounds.height &&
                        !markerHits.Any(hit => (hit.Key - position - bounds.position).sqrMagnitude < 0.01f))
                        DrawMarker(regionTextureOverlayPanel, position, Vector2.one * (0.55f + (zoom ? zoomfactor : 1) * 0.85f),
                            poi: true, capital: regionSeat);
                }
            }

            bool overPlayer = DrawPlayerMarker(origin, bounds);
            if (overPlayer || (ModSettings.EnhancedJournalEnabled && !FindingLocation && IsOverQuestMarker(NativePanel.ScaledMousePosition)))
            {
                markerLabel.Text = overPlayer ? "You are here" : "Shift + click: Open quest journal";
                markerLabel.Position = new Vector2(bounds.center.x - markerLabel.TextWidth / 2f,
                    bounds.yMax - markerLabel.TextHeight - 3);
                markerLabel.Draw();
                markerLabel.Text = string.Empty;
            }
        }

        bool DrawPlayerMarker(Vector2 origin, Rect bounds)
        {
            if (!GameManager.HasInstance || GameManager.Instance.PlayerEntity == null || GetPlayerRegion() != selectedRegion)
                return false;

            var player = TravelTimeCalculator.GetPlayerTravelPosition();
            Vector2 pixel = GetRegionPixel(new Vector2(player.X, player.Y), selectedRegion);
            Vector2 position = MapPosition(pixel, origin, bounds.height, zoom ? zoomfactor : 1, zoomOffset);
            if (!new Rect(Vector2.zero, bounds.size).Contains(position))
                return false;

            var camera = GameManager.Instance.MainCamera;
            float heading = camera ? camera.transform.eulerAngles.y : GameManager.Instance.PlayerObject.transform.eulerAngles.y;
            int direction = Mathf.RoundToInt(Mathf.Repeat(heading, 360f) / 5f) % playerMarkerTextures.Length;
            if (!playerMarkerTextures[direction])
                playerMarkerTextures[direction] = CreateMarkerTexture(true, heading: direction * 5f);

            DrawMarker(regionTextureOverlayPanel, position, Vector2.one * 4f,
                texture: playerMarkerTextures[direction]);
            return (NativePanel.ScaledMousePosition - (position + bounds.position)).sqrMagnitude <= 16;
        }

        bool IsOverQuestMarker(Vector2 position) =>
            markerHits.Any(hit => (hit.Key - position).sqrMagnitude <= 16);

        static bool ShiftHeld => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        void SetWheelZoom(bool zoomIn)
        {
            if (!ModSettings.EnhancedMapEnabled || !RegionSelected || zoom == zoomIn)
                return;

            zoomPosition = NativePanel.ScaledMousePosition;
            zoom = zoomIn;
            base.ZoomMapTextures();
        }

        protected override void ZoomMapTextures()
        {
            // Keep the marker under the cursor while Shift is held to open its quest.
            if (zoom && ShiftHeld && ModSettings.EnhancedJournalEnabled && ModSettings.EnhancedMapEnabled &&
                ModSettings.ShowAdditionalMapMarkers && !FindingLocation &&
                !InputManager.Instance.GetMouseButtonUp(1) && IsOverQuestMarker(NativePanel.ScaledMousePosition))
                return;
            base.ZoomMapTextures();
        }

        protected override void ClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            if (RegionSelected && !FindingLocation && ShiftHeld && ModSettings.EnhancedJournalEnabled &&
                ModSettings.EnhancedMapEnabled && ModSettings.ShowAdditionalMapMarkers)
            {
                var hits = markerHits.Where(hit => (hit.Key - position).sqrMagnitude <= 16)
                    .SelectMany(hit => hit.Value).GroupBy(destination => destination.QuestUid)
                    .Select(group => group.First()).ToArray();
                if (hits.Length == 1)
                {
                    OpenQuest(hits[0].QuestUid);
                    return;
                }
                if (hits.Length > 1)
                {
                    var picker = new DaggerfallListPickerWindow(uiManager, this, DaggerfallUI.SmallFont, 12);
                    foreach (var hit in hits)
                    {
                        var quest = QuestMachine.Instance.GetQuest(hit.QuestUid);
                        picker.ListBox.AddItem(quest == null ? hit.Name : EnhancedQuestJournal.GetMapQuestSummary(quest));
                    }
                    picker.OnItemPicked += (index, label) =>
                    {
                        uiManager.PopWindow();
                        OpenQuest(hits[index].QuestUid);
                    };
                    uiManager.PushWindow(picker);
                    return;
                }
            }
            base.ClickHandler(sender, position);
        }

        void OpenQuest(ulong uid)
        {
            var journal = new EnhancedQuestJournal(uiManager) { QuestToOpen = uid };
            uiManager.PushWindow(journal);
        }

        internal static Vector2 MapPosition(Vector2 pixel, Vector2 origin, float height, int zoomFactor, Vector2 crop)
        {
            Vector2 local = pixel - origin + new Vector2(0.5f, 0.5f);
            if (zoomFactor == 1)
                return local;
            return new Vector2((local.x - crop.x) * zoomFactor,
                               (local.y - height + height / zoomFactor + crop.y) * zoomFactor);
        }

        Vector2 FindRegionMarker(int region)
        {
            int width = regionPickerBitmap.Width;
            var data = regionPickerBitmap.Data;
            var center = Vector2.zero;
            int count = 0;
            for (int i = 0; i < data.Length; ++i)
            {
                if (data[i] - 128 != region)
                    continue;
                center += new Vector2(i % width, i / width);
                count++;
            }
            if (count == 0)
                return new Vector2(-1, -1);

            center /= count;
            var closest = center;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < data.Length; ++i)
            {
                if (data[i] - 128 != region)
                    continue;
                var point = new Vector2(i % width, i / width);
                float currentDistance = (point - center).sqrMagnitude;
                if (currentDistance < distance)
                {
                    closest = point;
                    distance = currentDistance;
                }
            }
            return closest;
        }

        void DrawOverviewMarker(Vector2 position, int count, bool tracked)
        {
            var scale = NativePanel.LocalScale;
            Rect bounds = NativePanel.Rectangle;
            Vector2 size = Vector2.one * (tracked ? 3f : 2.2f);
            position.x = Mathf.Clamp(position.x, size.x, bounds.width / scale.x - size.x);
            position.y = Mathf.Clamp(position.y, size.y, bounds.height / scale.y - size.y);
            DrawMarker(NativePanel, position, size);
            DrawMarkerLabel(NativePanel, position, size.x, count.ToString());
        }

        void DrawMarkerLabel(Panel panel, Vector2 position, float radius, string text)
        {
            markerLabel.Text = text;
            var scale = panel.LocalScale;
            Rect bounds = panel.Rectangle;
            Vector2 center = bounds.position + Vector2.Scale(position, scale);
            float width = markerLabel.TextWidth * NativePanel.LocalScale.x;
            float height = markerLabel.TextHeight * NativePanel.LocalScale.y;
            float gap = (radius + 1.5f) * scale.x;
            float x = center.x + gap;
            if (x + width > bounds.xMax)
                x = center.x - gap - width;
            float y = Mathf.Clamp(center.y - height / 2, bounds.yMin, bounds.yMax - height);
            if (x >= bounds.xMin && x + width <= bounds.xMax)
            {
                markerLabel.Position = NativePanel.ScreenToLocal(new Vector2(x, y));
                markerLabel.Draw();
            }
            markerLabel.Text = string.Empty;
        }

        static void DrawMarker(Panel panel, Vector2 position, Vector2 radius, bool poi = false, bool capital = false, Texture2D texture = null)
        {
            Rect bounds = panel.Rectangle;
            Vector2 center = bounds.position + Vector2.Scale(position, panel.LocalScale);
            Vector2 extent = Vector2.Scale(radius, panel.LocalScale);
            Rect full = new Rect(center - extent, extent * 2);
            Rect clipped = Rect.MinMaxRect(Mathf.Max(full.xMin, bounds.xMin), Mathf.Max(full.yMin, bounds.yMin),
                                          Mathf.Min(full.xMax, bounds.xMax), Mathf.Min(full.yMax, bounds.yMax));
            if (clipped.width <= 0 || clipped.height <= 0)
                return;

            if (!texture)
            {
                if (capital && !capitalTexture)
                    capitalTexture = CreateMarkerTexture(false, true, true);
                if (poi && !capital && !poiTexture)
                    poiTexture = CreateMarkerTexture(false, true);
                if (!poi && !markerTexture)
                    markerTexture = CreateMarkerTexture(false);
                texture = capital ? capitalTexture : poi ? poiTexture : markerTexture;
            }
            var uv = new Rect((clipped.xMin - full.xMin) / full.width, (full.yMax - clipped.yMax) / full.height,
                              clipped.width / full.width, clipped.height / full.height);
            DaggerfallUI.DrawTextureWithTexCoords(clipped, texture, uv, true);
        }

        static Texture2D CreateMarkerTexture(bool player, bool poi = false, bool capital = false, float heading = 0f)
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[size * size];
            float sin = Mathf.Sin(heading * Mathf.Deg2Rad);
            float cos = Mathf.Cos(heading * Mathf.Deg2Rad);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2 - 1;
                    float v = (y + 0.5f) / size * 2 - 1;
                    float xLocal = u * cos - v * sin;
                    float yLocal = u * sin + v * cos;
                    float distance = player
                        ? Mathf.Max(-yLocal - 0.38f, (Mathf.Abs(xLocal) + 0.36f * (yLocal - 0.76f)) * 0.941f)
                        : poi ? Mathf.Sqrt(u * u + v * v) - 0.77f : Mathf.Abs(u) + Mathf.Abs(v) - 0.87f;
                    Color color = player || capital ? new Color(1f, 0.23f, 0.23f) : DaggerfallUI.DaggerfallDefaultTextColor;
                    color.a = Mathf.Clamp01((0.16f - Mathf.Abs(distance)) * 20f);
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
