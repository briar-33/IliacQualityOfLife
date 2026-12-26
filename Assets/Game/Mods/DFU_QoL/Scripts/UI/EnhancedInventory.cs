using System;
using System.Collections.Generic;
using System.Linq;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.FallExe;
using DaggerfallConnect.Save;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DFU_QoL
{
    public sealed class EnhancedInventory : DaggerfallInventoryWindow
    {
        const int defaultSort = 0, nameSort = 1, weightSort = 2, valueSort = 3, conditionSort = 4;

        static readonly string[] sortLabels = { "Default", "Name", "Weight", "Value", "Condition" };
        string search = string.Empty;
        int sort;
        bool questItemsOnly;
        Button optionsButton;
        Panel itemCard;
        Rect hoverArea;
        bool hoveringPaperDoll;


        public EnhancedInventory(IUserInterfaceManager manager, DaggerfallBaseWindow previous = null)
            : base(manager, previous) { }

        protected override void Setup()
        {
            base.Setup();
            optionsButton = DaggerfallUI.AddButton(new Rect(48, 188, 54, 10), NativePanel);
            optionsButton.Label.TextScale = 0.65f;
            optionsButton.OnMouseClick += (sender, position) => ShowOptions();
            itemCard = new Panel { BackgroundColor = new Color(0.09f, 0.07f, 0.04f, 0.97f), Enabled = false };
            NativePanel.Components.Add(itemCard);
            if (itemInfoPanelLabel == null)
            {
                localItemListScroller.OnItemHover += LocalItemListScroller_OnHover;
                remoteItemListScroller.OnItemHover += RemoteItemListScroller_OnHover;
                foreach (var button in accessoryButtons.Where(button => button != null))
                    button.OnMouseEnter += AccessoryItemsButton_OnMouseEnter;
            }
            UpdateControls();
            UpdateItemToolTips();
        }

        public override void OnPush()
        {
            if (itemCard != null)
                itemCard.Enabled = false;
            base.OnPush();
            UpdateControls();
            UpdateItemToolTips();
        }

        public override void Update()
        {
            base.Update();
            if (itemCard != null && itemCard.Enabled &&
                (!ModSettings.EnhancedInventoryEnabled || !hoverArea.Contains(NativePanel.MousePosition) ||
                 (hoveringPaperDoll && string.IsNullOrEmpty(paperDoll.ToolTipText))))
                itemCard.Enabled = false;
        }

        public override void Refresh(bool refreshPaperDoll = true)
        {
            if (itemCard != null)
                itemCard.Enabled = false;
            base.Refresh(refreshPaperDoll);
        }

        void UpdateItemToolTips()
        {
            bool suppress = ModSettings.EnhancedInventoryEnabled;
            paperDoll.SuppressToolTip = suppress;
            foreach (var button in accessoryButtons.Where(button => button != null))
                button.SuppressToolTip = suppress;
            SetItemToolTips(localItemListScroller, suppress);
            SetItemToolTips(remoteItemListScroller, suppress);
        }

        static void SetItemToolTips(Panel panel, bool suppress)
        {
            if (panel == null)
                return;

            foreach (var child in panel.Components)
            {
                if (child is Button && child.Tag is int)
                    child.SuppressToolTip = suppress;
                else if (child is Panel)
                    SetItemToolTips((Panel)child, suppress);
            }
        }

        void UpdateControls()
        {
            if (optionsButton == null)
                return;
            bool enabled = ModSettings.EnhancedInventoryEnabled;
            optionsButton.Enabled = enabled;
            optionsButton.Label.Text = string.IsNullOrEmpty(search) && !questItemsOnly && sort == defaultSort
                ? "Inventory Tools" : "Inventory Tools *";
        }

        void ShowOptions()
        {
            var picker = new DaggerfallListPickerWindow(uiManager, this);
            picker.ListBox.AddItem("Search" + (search.Length == 0 ? "" : " (" + search + ")"));
            picker.ListBox.AddItem("Quest items only (" + (questItemsOnly ? "On" : "Off") + ")");
            foreach (string label in sortLabels)
                picker.ListBox.AddItem("Sort: " + label);
            picker.ListBox.AddItem("Reset search and filters");
            picker.OnItemPicked += (index, label) =>
            {
                uiManager.PopWindow();
                if (index == 0)
                {
                    var input = new DaggerfallInputMessageBox(uiManager, this);
                    input.SetTextBoxLabel("Find items by name:");
                    input.TextBox.Text = search;
                    input.OnGotUserInput += (sender, text) =>
                    {
                        search = (text ?? string.Empty).Trim();
                        RefreshTools();
                    };
                    input.Show();
                    return;
                }
                if (index == 1)
                    questItemsOnly = !questItemsOnly;
                else if (index < sortLabels.Length + 2)
                    sort = index - 2;
                else
                {
                    search = string.Empty;
                    questItemsOnly = false;
                    sort = defaultSort;
                }
                RefreshTools();
            };
            uiManager.PushWindow(picker);
        }

        void RefreshTools()
        {
            if (itemCard != null)
                itemCard.Enabled = false;
            Refresh(false);
            UpdateControls();
        }

        protected override void FilterLocalItems()
        {
            base.FilterLocalItems();
            if (!ModSettings.EnhancedInventoryEnabled)
                return;
            if ((questItemsOnly || search.Length != 0) && localItems != null)
            {
                localItemsFiltered.Clear();
                for (int i = 0; i < localItems.Count; i++)
                {
                    var item = localItems.GetItem(i);
                    if (!item.IsEquipped)
                        localItemsFiltered.Add(item);
                }
            }
            ApplyView(localItemsFiltered);
        }

        protected override void FilterRemoteItems()
        {
            base.FilterRemoteItems();
            if (ModSettings.EnhancedInventoryEnabled)
                ApplyView(remoteItemsFiltered);
        }

        void ApplyView(List<DaggerfallUnityItem> items)
        {
            items.RemoveAll(item => (questItemsOnly && !item.IsQuestItem) ||
                (search.Length != 0 && item.LongName.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) < 0));
            IEnumerable<DaggerfallUnityItem> ordered;
            switch (sort)
            {
                case nameSort: ordered = items.OrderBy(item => item.LongName, StringComparer.CurrentCultureIgnoreCase); break;
                case weightSort: ordered = items.OrderByDescending(item => item.EffectiveUnitWeightInKg() * item.stackCount); break;
                case valueSort: ordered = items.OrderByDescending(item => (long)item.value * item.stackCount); break;
                case conditionSort: ordered = items.OrderBy(item => item.ConditionPercentage); break;
                default: return;
            }
            var result = ordered.ToArray();
            items.Clear();
            items.AddRange(result);
        }

        protected override void RaiseOnItemHoverEvent(DaggerfallUnityItem item, ItemHoverLocation location)
        {
            base.RaiseOnItemHoverEvent(item, location);
            if (itemCard == null || !ModSettings.EnhancedInventoryEnabled)
                return;
            itemCard.Enabled = false;
            if (item == null)
                return;

            Vector2 mouse = NativePanel.MousePosition;
            hoveringPaperDoll = location == ItemHoverLocation.Paperdoll;
            switch (location)
            {
                case ItemHoverLocation.LocalList: hoverArea = FindHoverArea(localItemListScroller, mouse); break;
                case ItemHoverLocation.RemoteList: hoverArea = FindHoverArea(remoteItemListScroller, mouse); break;
                case ItemHoverLocation.Accessories: hoverArea = accessoryButtons.FirstOrDefault(button =>
                    button != null && button.Rectangle.Contains(mouse))?.Rectangle ?? NativePanel.Rectangle; break;
                default: hoverArea = paperDoll.Rectangle; break;
            }
            ShowItemCard(item, mouse);
        }

        static Rect FindHoverArea(Panel panel, Vector2 mouse)
        {
            foreach (var child in panel.Components)
            {
                if (!child.Enabled || !child.Rectangle.Contains(mouse))
                    continue;
                if (child is Button && child.Tag is int)
                    return child.Rectangle;
                var nested = child as Panel;
                if (nested != null)
                    return FindHoverArea(nested, mouse);
            }
            return panel.Rectangle;
        }

        void ShowItemCard(DaggerfallUnityItem item, Vector2 mouse)
        {
            foreach (var child in itemCard.Components)
                child.Dispose();
            itemCard.Components.Clear();

            float y = 4;
            int width = 0;
            AddCardRow(item.LongName, null, ref y, ref width);
            if (item.IsQuestItem)
                AddCardRow("Quest item", null, ref y, ref width);
            if (item.stackCount > 1)
                AddCardRow("Quantity  " + item.stackCount, null, ref y, ref width);

            var table = GameManager.Instance.PlayerEntity.ItemEquipTable;
            var slot = item.IsEquipped ? item.EquipSlot : table.GetEquipSlot(item);
            var equipped = slot == EquipSlots.None ? null : table.GetItem(slot);
            bool compare = !item.IsEquipped && slot != EquipSlots.None;
            float weight = item.EffectiveUnitWeightInKg();
            AddCardRow("Weight  " + weight.ToString("0.##") + " kg", null, ref y, ref width);
            AddCardRow("Value  " + item.value + " gold", null, ref y, ref width);
            if (item.maxCondition > 0)
                AddCardRow("Condition  " + item.ConditionPercentage + "%",
                    compare && equipped != null && equipped.maxCondition > 0
                        ? item.ConditionPercentage - equipped.ConditionPercentage : (float?)null, ref y, ref width);

            if (item.ItemGroup == ItemGroups.Weapons && slot != EquipSlots.None)
            {
                var oldWeapon = equipped != null && equipped.ItemGroup == ItemGroups.Weapons ? equipped : null;
                int material = item.GetWeaponMaterialModifier();
                int oldMaterial = oldWeapon?.GetWeaponMaterialModifier() ?? 0;
                int min = item.GetBaseDamageMin() + material;
                int max = item.GetBaseDamageMax() + material;
                AddCardRow("Min damage  " + min, compare ? min - (oldWeapon?.GetBaseDamageMin() ?? 0) - oldMaterial : (float?)null,
                    ref y, ref width);
                AddCardRow("Max damage  " + max, compare ? max - (oldWeapon?.GetBaseDamageMax() ?? 0) - oldMaterial : (float?)null,
                    ref y, ref width);
                int hit = FormulaHelper.CalculateWeaponToHit(item);
                int oldHit = oldWeapon == null ? 0 : FormulaHelper.CalculateWeaponToHit(oldWeapon);
                if (hit != 0 || oldHit != 0)
                    AddCardRow("Hit modifier  " + hit, compare ? hit - oldHit : (float?)null, ref y, ref width);
            }
            if (item.ItemGroup == ItemGroups.Armor)
            {
                int armor = item.GetMaterialArmorValue();
                int oldArmor = equipped != null && equipped.ItemGroup == ItemGroups.Armor ? equipped.GetMaterialArmorValue() : 0;
                AddCardRow("Armor  " + armor, compare ? armor - oldArmor : (float?)null, ref y, ref width);
                if (item.IsShield)
                    AddCardRow("Covers  " + string.Join(", ", item.GetShieldProtectedBodyParts()), null, ref y, ref width);
            }

            var skills = GetSkillBonuses(item);
            var oldSkills = compare ? GetSkillBonuses(equipped) : new Dictionary<DFCareer.Skills, int>();
            foreach (var skill in skills.Keys.Union(oldSkills.Keys).OrderBy(value => value))
            {
                int bonus, oldBonus;
                skills.TryGetValue(skill, out bonus);
                oldSkills.TryGetValue(skill, out oldBonus);
                string name = DaggerfallUnity.Instance.TextProvider.GetSkillName(skill);
                int change = bonus - oldBonus;
                int current = GameManager.Instance.PlayerEntity.Skills.GetLiveSkillValue(skill);
                if (!compare || change != 0)
                    AddCardRow(name + "  " + (compare ? current + change : current), compare ? (float?)change : null,
                        ref y, ref width, 4, item.IsEquipped && bonus != 0 ? (Color?)ChangeColor(bonus) : null, null);
            }
            AddCharacterStats(item, equipped, compare, 4, ref y, ref width);
            AddCarryAllowance(item, equipped, compare, ref y, ref width);
            AddEnchantmentDescriptions(item, ref y, ref width);
            itemCard.Size = new Vector2(width + 8, y + 3);
            Vector2 point = NativePanel.ScreenToLocal(mouse);
            float x = point.x + 10;
            if (x + itemCard.Size.x > NativePanel.Size.x)
                x = point.x - itemCard.Size.x - 6;
            itemCard.Position = new Vector2(Mathf.Clamp(x, 0, Mathf.Max(0, NativePanel.Size.x - itemCard.Size.x)),
                Mathf.Clamp(point.y + 7, 0, Mathf.Max(0, NativePanel.Size.y - itemCard.Size.y)));
            itemCard.Enabled = true;
        }

        static Color ChangeColor(float delta) =>
            delta > 0 ? new Color(0.51f, 1f, 0.52f) : new Color(1f, 0.43f, 0.43f);

        void AddCardRow(string text, float? delta, ref float y, ref int width)
        {
            AddCardRow(text, delta, ref y, ref width, 4, null, null);
        }

        void AddCardRow(string text, float? delta, ref float y, ref int width,
            int x, Color? color, string suffix)
        {
            const float scale = 0.7f;
            var label = DaggerfallUI.AddTextLabel(DaggerfallUI.SmallFont, new Vector2(x, y), text, itemCard);
            label.TextScale = scale;
            if (color.HasValue)
                label.TextColor = color.Value;
            int rowWidth = label.TextWidth;
            if (suffix != null || (delta.HasValue && Math.Abs(delta.Value) >= 0.005f))
            {
                var change = DaggerfallUI.AddTextLabel(DaggerfallUI.SmallFont, new Vector2(x + 4 + rowWidth, y),
                    suffix ?? delta.Value.ToString("+0.##;-0.##"), itemCard);
                change.TextScale = scale;
                if (delta.HasValue)
                    change.TextColor = ChangeColor(delta.Value);
                rowWidth += change.TextWidth + 4;
            }
            width = Math.Max(width, rowWidth);
            y += label.TextHeight + 2;
        }

        struct AttributeRow
        {
            public string Text;
            public float? Direction;
            public string Delta;
        }

        void AddCharacterStats(DaggerfallUnityItem item, DaggerfallUnityItem equipped, bool compare,
            int x, ref float y, ref int width)
        {
            var game = GameManager.Instance;
            var player = game.PlayerEntity;
            var bundles = game.PlayerEffectManager?.EffectBundles ?? Array.Empty<LiveEffectBundle>();
            var currentEffects = bundles.SelectMany(bundle => bundle.liveEffects.OfType<BaseEntityEffect>()).ToArray();
            var source = item.IsEquipped ? item : equipped;
            var itemEffects = source == null ? Array.Empty<BaseEntityEffect>() : bundles
                .Where(bundle => bundle.fromEquippedItem != null && bundle.fromEquippedItem.UID == source.UID)
                .SelectMany(bundle => bundle.liveEffects.OfType<BaseEntityEffect>()).ToArray();
            var preview = compare ? GetAttributePreview(item) : new Dictionary<DFCareer.Stats, Vector2Int>();

            var rows = new AttributeRow[8];
            for (int i = 0; i < rows.Length; i++)
            {
                var stat = (DFCareer.Stats)i;
                int current = player.Stats.GetLiveStatValue(stat);
                int contribution = itemEffects.Sum(effect => effect.GetAttributeMod(stat));
                if (!compare)
                {
                    rows[i] = new AttributeRow
                    {
                        Text = stat + "  " + current,
                        Direction = contribution == 0 ? (float?)null : contribution,
                    };
                    continue;
                }

                Vector2Int roll;
                preview.TryGetValue(stat, out roll);
                int currentCap = FormulaHelper.MaxStatValue() + currentEffects.Sum(effect => effect.GetAttributeMaximumMod(stat));
                int capChange = itemEffects.Sum(effect => effect.GetAttributeMaximumMod(stat));
                int cap = Mathf.Max(0, currentCap - capChange);
                int raw = current > 0 && current < currentCap ? current :
                    player.Stats.GetPermanentStatValue(stat) + currentEffects.Sum(effect => effect.GetAttributeMod(stat));
                int baseline = raw - contribution;
                if (roll == Vector2Int.zero && contribution == 0 && capChange == 0)
                {
                    rows[i].Text = stat + "  " + current;
                    continue;
                }

                int low = Mathf.Clamp(baseline + roll.x, 0, cap);
                int high = Mathf.Clamp(baseline + roll.y, 0, cap);
                int lowDelta = low - current;
                int highDelta = high - current;
                float? direction = lowDelta >= 0 && highDelta > 0 ? (float?)1
                    : highDelta <= 0 && lowDelta < 0 ? (float?)-1 : null;
                string delta = lowDelta == 0 && highDelta == 0 ? null
                    : "(" + FormatStatRange(lowDelta, highDelta, "+0;-0;0") + ")";
                rows[i] = new AttributeRow
                {
                    Text = stat + "  " + FormatStatRange(low, high, "0"),
                    Direction = direction,
                    Delta = delta,
                };
            }

            if (!rows.Any(row => row.Direction.HasValue || row.Delta != null))
                return;

            foreach (var row in rows.Where(row => row.Direction.HasValue || row.Delta != null))
                AddCardRow(row.Text, row.Delta != null ? row.Direction : null, ref y, ref width, x,
                    row.Direction.HasValue ? (Color?)ChangeColor(row.Direction.Value) : null, row.Delta);
        }

        void AddCarryAllowance(DaggerfallUnityItem item, DaggerfallUnityItem equipped, bool compare, ref float y, ref int width)
        {
            float itemAllowance = GetCarryAllowance(item);
            float removedAllowance = compare ? GetCarryAllowance(equipped) : 0;
            if (itemAllowance == 0 && removedAllowance == 0)
                return;

            var player = GameManager.Instance.PlayerEntity;
            float otherAllowance = player.ItemEquipTable.EquipTable.Where(other => other != null &&
                other != item && other != equipped).Select(GetCarryAllowance).DefaultIfEmpty().Max();
            float projectedAllowance = Mathf.Max(otherAllowance, itemAllowance);
            int current = player.MaxEncumbrance;
            int baseLimit = FormulaHelper.MaxEncumbrance(player.Stats.LiveStrength);
            int projected = baseLimit + (int)(baseLimit * projectedAllowance);
            int change = projected - current;
            if (compare && change == 0)
                return;
            AddCardRow("Carry limit  " + (compare ? projected : current) + " kg",
                compare ? (float?)change : null, ref y, ref width, 4,
                item.IsEquipped && itemAllowance > otherAllowance ? (Color?)ChangeColor(itemAllowance) : null, null);
        }

        static float GetCarryAllowance(DaggerfallUnityItem item)
        {
            return item == null || !item.IsIdentified || item.LegacyEnchantments == null ? 0 :
                item.LegacyEnchantments.Where(effect => effect.type == EnchantmentTypes.IncreasedWeightAllowance)
                    .Select(effect => effect.param == 0 ? 0.25f : effect.param == 1 ? 0.5f : 0f)
                    .DefaultIfEmpty().Max();
        }

        void AddEnchantmentDescriptions(DaggerfallUnityItem item, ref float y, ref int width)
        {
            if (!item.IsEnchanted)
                return;
            if (!item.IsIdentified && !item.IsArtifact)
            {
                AddCardRow("Unidentified enchantment", null, ref y, ref width);
                return;
            }

            if (item.IsArtifact || item.LegacyEnchantments != null)
            {
                var powers = item.GetMacroDataSource().MagicPowers(TextFile.Formatting.NewLine);
                if (powers != null)
                    foreach (var token in powers.Where(token => !string.IsNullOrWhiteSpace(token.text)).Take(8))
                        AddCardRow(token.text.Trim(), null, ref y, ref width);
            }
            if (item.CustomEnchantments != null)
                foreach (var enchantment in item.CustomEnchantments.Take(8))
                {
                    var effect = GameManager.Instance.EntityEffectBroker.GetEffectTemplate(enchantment.EffectKey);
                    if (effect != null)
                        AddCardRow(effect.DisplayName, null, ref y, ref width);
                }
        }

        static string FormatStatRange(int low, int high, string format) =>
            low == high ? low.ToString(format) : low.ToString(format) + " to " + high.ToString(format);

        static Dictionary<DFCareer.Stats, Vector2Int> GetAttributePreview(DaggerfallUnityItem item)
        {
            var totals = new Dictionary<DFCareer.Stats, Vector2Int>();
            if (!item.IsIdentified || item.LegacyEnchantments == null)
                return totals;

            var game = GameManager.Instance;
            var broker = game.EntityEffectBroker;
            foreach (var enchantment in item.LegacyEnchantments)
            {
                SpellRecord.SpellRecordData spell;
                EffectBundleSettings bundle;
                if (enchantment.type != EnchantmentTypes.CastWhenHeld ||
                    !broker.GetClassicSpellRecord(enchantment.param, out spell) ||
                    !broker.ClassicSpellRecordDataToEffectBundleSettings(spell, BundleTypes.HeldMagicItem, out bundle) ||
                    bundle.TargetType != TargetTypes.CasterOnly || bundle.Effects == null)
                    continue;

                foreach (var entry in bundle.Effects)
                {
                    const string prefix = "Fortify-";
                    DFCareer.Stats stat;
                    if (entry.Key == null || !entry.Key.StartsWith(prefix, StringComparison.Ordinal) ||
                        !Enum.TryParse(entry.Key.Substring(prefix.Length), out stat) || stat == DFCareer.Stats.None)
                        continue;
                    var settings = entry.Settings;
                    int levels = FormulaHelper.CalculateCasterLevel(game.PlayerEntity, broker.GetEffectTemplate(entry.Key))
                        / Mathf.Max(1, settings.MagnitudePerLevel);
                    var range = new Vector2Int(settings.MagnitudeBaseMin + levels * settings.MagnitudePlusMin,
                        settings.MagnitudeBaseMax + levels * settings.MagnitudePlusMax);
                    Vector2Int previous;
                    totals.TryGetValue(stat, out previous);
                    totals[stat] = previous + range;
                }
            }
            return totals;
        }

        static Dictionary<DFCareer.Skills, int> GetSkillBonuses(DaggerfallUnityItem item)
        {
            var bonuses = new Dictionary<DFCareer.Skills, int>();
            if (item == null || !item.IsIdentified || item.LegacyEnchantments == null)
                return bonuses;
            foreach (var enchantment in item.LegacyEnchantments)
            {
                if (enchantment.type != EnchantmentTypes.EnhancesSkill ||
                    !Enum.IsDefined(typeof(DFCareer.Skills), (DFCareer.Skills)enchantment.param))
                    continue;
                // DFU's Enhances Skill enchantment applies a fixed +15.
                bonuses[(DFCareer.Skills)enchantment.param] = 15;
            }
            return bonuses;
        }
    }
}
