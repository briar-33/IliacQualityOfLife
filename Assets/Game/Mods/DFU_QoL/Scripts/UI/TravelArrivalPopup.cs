using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DFU_QoL
{
    public sealed class TravelArrivalPopup : DaggerfallTravelPopUp
    {
        TextLabel arrival;

        public TravelArrivalPopup(IUserInterfaceManager manager, IUserInterfaceWindow previous, DaggerfallTravelMapWindow map)
            : base(manager, previous, map)
        {
        }

        protected override void Setup()
        {
            base.Setup();
            var footer = DaggerfallUI.AddPanel(new Rect(49, 128, 223, 14), NativePanel);
            arrival = new TextLabel { Position = new Vector2(0, 3), HorizontalAlignment = HorizontalAlignment.Center };
            footer.Components.Add(arrival);
            UpdateArrival();
        }

        protected override void UpdateLabels()
        {
            base.UpdateLabels();
            UpdateArrival();
        }

        void UpdateArrival()
        {
            if (arrival == null)
                return;

            var game = GameManager.Instance;
            var date = new DaggerfallDateTime(DaggerfallUnity.WorldTime.Now);
            date.RaiseTime(travelTimeTotalMins * DaggerfallDateTime.SecondsPerMinute);

            // Match the native travel window's daylight rules.
            if (game.PlayerEffectManager.HasVampirism() || game.PlayerEntity.Career.DamageFromSunlight)
            {
                if (date.IsDay)
                    date.RaiseTime((DaggerfallDateTime.DuskHour - date.Hour) * DaggerfallDateTime.SecondsPerHour);
            }
            else if (SpeedCautious)
            {
                const int morning = 7 * 60 + 10;
                int minutes = date.MinuteOfDay;
                if (minutes < morning)
                    date.RaiseTime((morning - minutes) * 60 - date.Second);
                else if (date.Hour >= DaggerfallDateTime.DuskHour)
                    date.RaiseTime((DaggerfallDateTime.MinutesPerDay + morning - minutes) * 60 - date.Second);
            }

            arrival.Text = string.Format("Arrival: {0}, {1}  {2}:{3:00} {4}", date.DateString(), date.Year,
                (date.Hour + 11) % 12 + 1, date.Minute, date.Hour < 12 ? "AM" : "PM");
        }
    }
}
