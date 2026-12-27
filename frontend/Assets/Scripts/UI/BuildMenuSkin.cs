using UnityEngine;

namespace ResortIsland.UI
{
    /// ResortEmpire UI sprites of the build menu. The copy in Resources/BuildMenuSkin is used for every
    /// sprite the BuildModeHud component does not have assigned.
    [CreateAssetMenu(fileName = "BuildMenuSkin", menuName = "ResortIsland/UI/BuildMenuSkin")]
    public class BuildMenuSkin : ScriptableObject
    {
        [SerializeField] private Sprite buttonOrange;
        [SerializeField] private Sprite buttonPurple;
        [SerializeField] private Sprite buttonBlue;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite hammerIcon;
        [SerializeField] private Sprite padlockIcon;

        [Header("Bottom bar")]
        [SerializeField] private Sprite buttonTeal;
        [SerializeField] private Sprite shipIcon;
        [SerializeField] private Sprite workersIcon;
        [Tooltip("Icon per need id (rooms, food, drinks, relax, ocean_view) for the wave forecast.")]
        [SerializeField] private NeedIcon[] needIcons = new NeedIcon[0];

        [System.Serializable]
        public class NeedIcon
        {
            public string needId;
            public Sprite icon;
        }

        [Header("Game HUD (predloha)")]
        [SerializeField] private Sprite toolbarPlank;
        [SerializeField] private Sprite buttonGrey;
        [SerializeField] private Sprite buttonRoundGreen;
        [SerializeField] private Sprite spyglassIcon;
        [SerializeField] private Sprite gearIcon;
        [SerializeField] private Sprite energyIcon;
        [SerializeField] private Sprite crownIcon;
        [SerializeField] private Sprite gemIcon;
        [Header("Wave Complete")]
        [SerializeField] private Sprite starIcon;
        [SerializeField] private Sprite starEmptyIcon;
        [SerializeField] private Sprite coinPileIcon;
        [SerializeField] private Sprite guestsIcon;
        [SerializeField] private Sprite smileIcon;
        public Sprite StarIcon => starIcon;
        public Sprite StarEmptyIcon => starEmptyIcon;
        public Sprite CoinPileIcon => coinPileIcon;
        public Sprite GuestsIcon => guestsIcon;
        public Sprite SmileIcon => smileIcon;
        public Sprite ToolbarPlank => toolbarPlank;
        public Sprite ButtonGrey => buttonGrey;
        public Sprite ButtonRoundGreen => buttonRoundGreen;
        public Sprite SpyglassIcon => spyglassIcon;
        public Sprite GearIcon => gearIcon;
        public Sprite EnergyIcon => energyIcon;
        public Sprite CrownIcon => crownIcon;
        public Sprite GemIcon => gemIcon;

        public Sprite ButtonTeal => buttonTeal;
        public Sprite ShipIcon => shipIcon;
        public Sprite WorkersIcon => workersIcon;

        public Sprite NeedIconFor(string needId)
        {
            foreach (NeedIcon entry in needIcons)
                if (entry != null && entry.needId == needId) return entry.icon;
            return null;
        }

        [Header("Guest needs panel")]
        [SerializeField] private Sprite stopwatchIcon;
        [Tooltip("Guest sprites drawn as the small queue figures.")]
        [SerializeField] private CharacterFigure[] guestFigures = new CharacterFigure[0];
        [Tooltip("Worker sprite per building id (reception, restaurant ...); an empty id = a worker without a building.")]
        [SerializeField] private CharacterFigure[] workerFigures = new CharacterFigure[0];

        /// A character frame and where the figure is in it: pixels from the frame's top-left corner,
        /// x = left, y = top, z = right, w = bottom (inclusive).
        [System.Serializable]
        public class CharacterFigure
        {
            public string id;
            public Sprite sprite;
            public Vector4 figure;
        }

        public Sprite StopwatchIcon => stopwatchIcon;
        public int GuestFigureCount => guestFigures.Length;
        public CharacterFigure GuestFigure(int index)
            => guestFigures.Length == 0 ? null : guestFigures[((index % guestFigures.Length) + guestFigures.Length) % guestFigures.Length];

        public CharacterFigure WorkerFigureFor(string buildingId)
        {
            CharacterFigure staff = null;
            foreach (CharacterFigure entry in workerFigures)
            {
                if (entry == null) continue;
                if (!string.IsNullOrEmpty(buildingId) && entry.id == buildingId) return entry;
                if (string.IsNullOrEmpty(entry.id)) staff = entry;
            }
            return staff;
        }

        public Sprite ButtonOrange => buttonOrange;
        public Sprite ButtonPurple => buttonPurple;
        public Sprite ButtonBlue => buttonBlue;
        public Sprite CoinIcon => coinIcon;
        public Sprite HammerIcon => hammerIcon;
        public Sprite PadlockIcon => padlockIcon;
    }
}
