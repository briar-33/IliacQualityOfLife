using System.Collections.Generic;
using System.Linq;
using DaggerfallWorkshop.Utility;
using BuildingType = DaggerfallConnect.DFLocation.BuildingTypes;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DFU_QoL
{
    public sealed class QuestExteriorMap : DaggerfallExteriorAutomapWindow
    {
        HashSet<int> questBuildings = new HashSet<int>();
        readonly List<KeyValuePair<Texture2D, string>> legend = new List<KeyValuePair<Texture2D, string>>();
        TextLabel legendText;
        static readonly Color iconTint = new Color(0.94f, 0.9f, 0.77f);

        public QuestExteriorMap(IUserInterfaceManager uiManager) : base(uiManager) { }

        public override void OnPush()
        {
            base.OnPush();
            questBuildings.Clear();
            var game = GameManager.Instance;
            var nameplates = game.ExteriorAutomap.buildingNameplates;
            if (nameplates != null && game.PlayerGPS.HasCurrentLocation)
                questBuildings = CompassMarkers.GetQuestBuildings(game.PlayerGPS.CurrentLocation,
                    nameplates.Select(plate => plate.textLabel?.Tag).OfType<BuildingSummary>());
        }

        public override void Draw()
        {
            base.Draw();
            if (!ModSettings.EnhancedMapEnabled || !ModSettings.ShowAdditionalMapMarkers ||
                !Enabled || Event.current.type != EventType.Repaint || !GameManager.HasInstance)
                return;

            var game = GameManager.Instance;
            var gps = game.PlayerGPS;
            var nameplates = game.ExteriorAutomap.buildingNameplates;
            if (!gps.HasCurrentLocation || PanelRenderAutomap == null)
                return;

            legend.Clear();
            DrawDungeonEntrances(game);
            foreach (var plate in nameplates ?? new ExteriorAutomap.BuildingNameplate[0])
            {
                var label = plate.textLabel;
                if (plate.nameplateReplaced || label == null || !label.Enabled || label.Parent == null ||
                    string.IsNullOrEmpty(label.Text) || !(label.Tag is BuildingSummary))
                    continue;

                var building = (BuildingSummary)label.Tag;
                bool quest = questBuildings.Contains(building.buildingKey);
                if (!gps.HasDiscoveredBuilding(building.buildingKey) &&
                    !(quest && CompassMarkers.WasMarkedOnMap(gps.CurrentMapID, building.buildingKey)))
                    continue;

                var texture = CompassMarkers.GetBuildingIcon(building.BuildingType, quest);
                Rect bounds = label.RectRestrictedRenderArea;
                Rect text = label.Rectangle;
                float size = Mathf.Max(7, label.TextHeight);
                float gap = Mathf.Max(2, size * 0.2f);
                var icon = new Rect(text.xMin - size - gap, text.yMin, size, size);
                if (icon.xMin < bounds.xMin)
                    icon.x = text.xMin + label.TextWidth + gap;
                if (icon.xMin < bounds.xMin || icon.xMax > bounds.xMax ||
                    icon.yMin < bounds.yMin || icon.yMax > bounds.yMax ||
                    text.xMin < bounds.xMin || text.xMin + label.TextWidth > bounds.xMax)
                    continue;

                Color tint = quest ? new Color(1f, 0.82f, 0.32f) : iconTint;
                AddLegend(texture, quest ? "Quest objective" : BuildingLegendName(building.BuildingType));
                DaggerfallUI.DrawTexture(icon, texture,
                    ScaleMode.StretchToFill, true, tint);
            }
            DrawLegend();
        }

        void DrawDungeonEntrances(GameManager game)
        {
            var map = game.ExteriorAutomap;
            if (!map.CameraExteriorAutomap || !map.GameobjectPlayerMarkerArrow)
                return;
            var texture = CompassMarkers.DungeonEntranceIcon;
            Rect bounds = PanelRenderAutomap.Rectangle;
            float size = 9 * NativePanel.LocalScale.x;
            Vector3 origin = game.PlayerGPS.transform.position;
            Vector3 mapOrigin = map.GameobjectPlayerMarkerArrow.transform.position;
            foreach (var entrance in CompassMarkers.GetDungeonEntrances(game.StreamingWorld.CurrentPlayerLocationObject))
            {
                Vector3 offset = entrance - origin;
                Vector3 mapPoint = mapOrigin + new Vector3(offset.x * map.BlockSizeWidth / RMBLayout.RMBSide, 0,
                    offset.z * map.BlockSizeHeight / RMBLayout.RMBSide);
                Vector3 point = map.CameraExteriorAutomap.WorldToViewportPoint(mapPoint);
                var center = new Vector2(bounds.x + point.x * bounds.width, bounds.y + (1 - point.y) * bounds.height);
                var rect = new Rect(center - Vector2.one * size / 2, Vector2.one * size);
                if (rect.xMin >= bounds.xMin && rect.xMax <= bounds.xMax &&
                    rect.yMin >= bounds.yMin && rect.yMax <= bounds.yMax)
                {
                    AddLegend(texture, "Dungeon entrance");
                    DaggerfallUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true, iconTint);
                }
            }
        }

        void AddLegend(Texture2D icon, string name)
        {
            if (!legend.Any(entry => entry.Key == icon))
                legend.Add(new KeyValuePair<Texture2D, string>(icon, name));
        }

        static string BuildingLegendName(BuildingType type)
        {
            switch (type)
            {
                case BuildingType.ClothingStore: return "Clothing";
                case BuildingType.FurnitureStore: return "Furniture";
                case BuildingType.GemStore: return "Jeweler";
                case BuildingType.GeneralStore: return "General store";
                case BuildingType.GuildHall: return "Guild hall";
                case BuildingType.PawnShop: return "Pawn shop";
                case BuildingType.WeaponSmith: return "Weaponsmith";
                case BuildingType.HouseForSale: return "House for sale";
                default: return type.ToString().StartsWith("House") ? "Residence" : type.ToString();
            }
        }

        void DrawLegend()
        {
            if (legend.Count == 0)
                return;
            if (legendText == null)
            {
                legendText = DaggerfallUI.AddTextLabel(DaggerfallUI.SmallFont, Vector2.zero, string.Empty, NativePanel);
                legendText.ShadowColor = Color.black;
                legendText.TextScale = 0.7f;
            }

            var panel = PanelRenderAutomap.Rectangle;
            var scale = NativePanel.LocalScale;
            float rowHeight = 8 * scale.y;
            int rows = Mathf.Min(legend.Count, Mathf.Max(1, Mathf.FloorToInt((panel.height - 8 * scale.y) / rowHeight)));
            float columnWidth = 68 * scale.x;
            float x = panel.xMin + 4 * scale.x;
            float y = panel.yMax - (rows * rowHeight + 4 * scale.y);
            for (int i = 0; i < legend.Count; i++)
            {
                var entry = legend[i];
                var pos = new Vector2(x + (i / rows) * columnWidth, y + (i % rows) * rowHeight);
                DaggerfallUI.DrawTexture(new Rect(pos, 7 * scale), entry.Key, ScaleMode.StretchToFill, true,
                    entry.Value == "Quest objective" ? new Color(1f, 0.82f, 0.32f) : iconTint);
                legendText.Position = NativePanel.ScreenToLocal(pos + new Vector2(9 * scale.x, 0));
                legendText.Text = entry.Value;
                legendText.Draw();
            }
            legendText.Text = string.Empty;
        }
    }
}
