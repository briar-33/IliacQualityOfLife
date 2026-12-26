using System;
using System.Reflection;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DFU_QoL
{
    public sealed class EnhancedRestWindow : DaggerfallRestWindow
    {
        const int secondsPerTick = minutesPerTick * DaggerfallDateTime.SecondsPerMinute;
        const int secondsPerHour = DaggerfallDateTime.SecondsPerHour;
        const int secondsPerDay = DaggerfallDateTime.SecondsPerDay;
        const int daylightHour = DaggerfallDateTime.DawnHour + 1;
        static readonly string[] presets = { "Morning (6 AM)", "Daylight (" + FormatTime(daylightHour, 0) + ")",
            "Noon (12 PM)", "Evening (6 PM)", "Midnight (12 AM)", "All shops open (10 AM)" };
        static readonly int[] presetHours = { 6, daylightHour, 12, 18, 0, 10 };

        readonly Func<bool, bool> canRest;
        readonly Action moveToBed;
        readonly Action endRest;
        TextLabel clock;
        Panel controls;
        Button modeButton;
        Button timeButton;
        ListBox modeMenu;
        ListBox timeMenu;
        VerticalScrollBar timeScrollbar;
        bool loiter;
        int targetHour = 6;
        ulong targetTime;

        public EnhancedRestWindow(IUserInterfaceManager uiManager, bool ignoreAllocatedBed)
            : base(uiManager, ignoreAllocatedBed)
        {
            canRest = Bind<Func<bool, bool>>("CanRest");
            moveToBed = Bind<Action>("MoveToBed");
            endRest = Bind<Action>("EndRest");
        }

        T Bind<T>(string name) where T : class
        {
            var method = typeof(DaggerfallRestWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            return method == null ? null : Delegate.CreateDelegate(typeof(T), this, method, false) as T;
        }

        protected override void Setup()
        {
            base.Setup();
            clock = new TextLabel { Position = new Vector2(0, 36), HorizontalAlignment = HorizontalAlignment.Center };
            NativePanel.Components.Add(clock);

            float controlsTop = Mathf.Max(92f, mainPanel.Position.y + mainPanel.Size.y + 3f);
            controls = new Panel { Position = new Vector2(0, controlsTop), Size = new Vector2(218, NativePanel.Size.y - controlsTop),
                HorizontalAlignment = HorizontalAlignment.Center };
            NativePanel.Components.Add(controls);
            modeButton = AddButton(new Rect(0, 0, 56, 13));
            timeButton = AddButton(new Rect(60, 0, 118, 13));
            var startButton = AddButton(new Rect(182, 0, 36, 13));
            startButton.Label.Text = "Start";

            modeMenu = AddMenu(0, 56);
            modeMenu.AddItem("Rest");
            modeMenu.AddItem("Loiter");
            timeMenu = AddMenu(60, 111);
            foreach (string preset in presets)
                timeMenu.AddItem(preset);
            for (int hour = 0; hour < 24; hour++)
                timeMenu.AddItem(FormatTime(hour, 0));

            timeScrollbar = new VerticalScrollBar { Position = new Vector2(171, 14), Size = new Vector2(7, 0),
                TotalUnits = timeMenu.Count, Enabled = false };
            controls.Components.Add(timeScrollbar);
            timeMenu.OnScroll += () => timeScrollbar.SetScrollIndexWithoutRaisingScrollEvent(timeMenu.ScrollIndex);
            timeScrollbar.OnScroll += () => timeMenu.ScrollIndex = timeScrollbar.ScrollIndex;
            FitMenus();

            modeButton.OnMouseClick += (sender, position) => ToggleMenu(modeMenu, timeMenu);
            timeButton.OnMouseClick += (sender, position) => ToggleMenu(timeMenu, modeMenu);
            startButton.OnMouseClick += (sender, position) => StartScheduledRest();
            modeMenu.OnSelectItem += () =>
            {
                if (modeMenu.SelectedIndex < 0)
                    return;
                loiter = modeMenu.SelectedIndex == 1;
                CloseMenus();
            };
            timeMenu.OnSelectItem += () =>
            {
                int selection = timeMenu.SelectedIndex;
                if (selection < 0)
                    return;
                targetHour = selection < presets.Length ? presetHours[selection] : selection - presets.Length;
                CloseMenus();
            };
        }

        Button AddButton(Rect rect)
        {
            var button = DaggerfallUI.AddButton(rect, controls);
            button.BackgroundColor = new Color32(55, 39, 29, 255);
            return button;
        }

        ListBox AddMenu(float x, float width)
        {
            var menu = new ListBox { Position = new Vector2(x, 14), Size = new Vector2(width, controls.Size.y - 14),
                BackgroundColor = new Color32(31, 23, 18, 255), Enabled = false };
            controls.Components.Add(menu);
            return menu;
        }

        void ToggleMenu(ListBox menu, ListBox other)
        {
            other.Enabled = false;
            menu.Enabled = !menu.Enabled;
            timeScrollbar.Enabled = timeMenu.Enabled;
        }

        void FitMenus()
        {
            // ListBox hit testing uses native coordinates, as does the controls panel.
            FitMenu(modeMenu, 0);
            FitMenu(timeMenu, 2);
            timeScrollbar.DisplayUnits = timeMenu.RowsDisplayed;
            timeScrollbar.Size = new Vector2(timeScrollbar.Size.x, timeMenu.Size.y);
            timeScrollbar.SetScrollIndexWithoutRaisingScrollEvent(timeMenu.ScrollIndex);
        }

        void FitMenu(ListBox menu, int reservedRows)
        {
            float available = controls.Size.y - menu.Position.y;
            int rowHeight = menu.Font.GlyphHeight + menu.RowSpacing;
            int rows = Mathf.Clamp(Mathf.FloorToInt(available / rowHeight) - reservedRows, 1, menu.Count);
            menu.RowsDisplayed = rows;
            menu.Size = new Vector2(menu.Size.x, rows * rowHeight);
            menu.ScrollIndex = Mathf.Clamp(menu.ScrollIndex, 0, menu.Count - rows);
        }

        void CloseMenus()
        {
            modeMenu.Enabled = false;
            timeMenu.Enabled = false;
            timeScrollbar.Enabled = false;
        }

        public override void OnPush()
        {
            base.OnPush();
            targetTime = 0;
            if (IsSetup)
                CloseMenus();
        }

        static string FormatTime(int hour, int minute)
        {
            return string.Format("{0}:{1:00} {2}", (hour + 11) % 12 + 1, minute, hour < 12 ? "AM" : "PM");
        }

        public override void Update()
        {
            if (!IsSetup)
            {
                base.Update();
                return;
            }

            var now = DaggerfallUnity.Instance.WorldTime.Now;
            var game = GameManager.Instance;
            if (targetTime != 0 && currentRestMode != RestModes.Selection && uiManager.TopWindow == this)
            {
                long secondsLeft = (long)targetTime - (long)now.ToSeconds();
                float cadence = currentRestMode == RestModes.Loiter ? loiterWaitTimePerHour : restWaitTimePerHour;
                if (secondsLeft <= 0)
                {
                    targetTime = 0;
                    endRest();
                    return;
                }
                // DFU advances in ten-minute ticks. Only shorten the last tick.
                if (secondsLeft < secondsPerTick && Time.realtimeSinceStartup > waitTimer + cadence / minutesPerTick &&
                    !InputManager.Instance.GetKeyUp(toggleClosedBinding) && !InputManager.Instance.GetBackButtonUp() &&
                    !game.PlayerDeath.DeathInProgress && !abortRestForEnemySpawn && game.GetPreventedRestMessage() == null)
                {
                    waitTimer = Time.realtimeSinceStartup;
                    now.RaiseTime(Mathf.Max(0f, secondsLeft - (now.Second - (int)now.Second)));
                    QuestMachine.Instance.Tick();
                    enemyBrokeRest = abortRestForEnemySpawn || game.AreEnemiesNearby(true);
                    preventedRestMessage = game.GetPreventedRestMessage();
                    if (uiManager.TopWindow == this)
                    {
                        targetTime = 0;
                        endRest();
                    }
                    return;
                }
            }

            base.Update();
            if (endedRest || currentRestMode == RestModes.Selection)
                targetTime = 0;

            clock.Enabled = ModSettings.EnhancedRestEnabled;
            controls.Enabled = clock.Enabled && mainPanel.Enabled && !endedRest && endRest != null && canRest != null && moveToBed != null;
            if (!controls.Enabled)
                CloseMenus();
            if (clock.Enabled)
                clock.Text = now.DateString() + ", " + now.Year + "  " + FormatTime(now.Hour, now.Minute);
            if (controls.Enabled)
            {
                modeButton.Label.Text = loiter ? "Loiter" : "Rest";
                timeButton.Label.Text = "Until " + FormatTime(targetHour, 0);
            }
        }

        void StartScheduledRest()
        {
            if (canRest == null || moveToBed == null || endRest == null)
                return;
            CloseMenus();
            var game = GameManager.Instance;
            if (game.AreEnemiesNearby(true))
            {
                game.PlayerEntity.SetEnemyAlert(true);
                DaggerfallUI.MessageBox(354);
                return;
            }

            if (!loiter && DaggerfallUnity.Settings.IllegalRestWarning && game.PlayerGPS.IsPlayerInTown(true, true))
            {
                var confirm = DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("illegalRestWarning"));
                confirm.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                confirm.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
                confirm.OnButtonClick += (sender, button) =>
                {
                    sender.CloseWindow();
                    if (button == DaggerfallMessageBox.MessageBoxButtons.Yes)
                        BeginScheduledRest(true);
                };
                return;
            }
            BeginScheduledRest(false);
        }

        void BeginScheduledRest(bool alreadyWarned)
        {
            ulong now = DaggerfallUnity.Instance.WorldTime.Now.ToSeconds();
            int seconds = targetHour * secondsPerHour - (int)(now % secondsPerDay);
            if (seconds <= 0)
                seconds += secondsPerDay;
            if (loiter && seconds > DaggerfallUnity.Settings.LoiterLimitInHours * secondsPerHour)
            {
                DaggerfallUI.MessageBox(new[] {
                    TextManager.Instance.GetLocalizedText("cannotLoiterMoreThanXHours1"),
                    string.Format(TextManager.Instance.GetLocalizedText("cannotLoiterMoreThanXHours2"),
                        DaggerfallUnity.Settings.LoiterLimitInHours) });
                return;
            }
            if (!loiter && !canRest(alreadyWarned))
                return;

            targetTime = now + (ulong)seconds;
            hoursRemaining = (seconds + secondsPerHour - 1) / secondsPerHour;
            waitTimer = Time.realtimeSinceStartup;
            currentRestMode = loiter ? RestModes.Loiter : RestModes.TimedRest;
            if (loiter)
                playerEntity.IsLoitering = true;
            else
                moveToBed();
        }
    }
}
