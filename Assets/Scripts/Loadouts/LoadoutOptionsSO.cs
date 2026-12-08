using Assets.Scripts.Items;
using Assets.Scripts.Units.Appearance;
using Assets.Scripts.Weapons;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Assets.Scripts.Loadouts
{
    [CreateAssetMenu(fileName = "New Loadout Options", menuName = "Game/Loadout Options")]
    public class LoadoutOptionsSO : ScriptableObject
    {
        [Min(1)][SerializeField] private int maxSquadSize = 4;
        [SerializeField] private List<WeaponSO> availableWeapons = new List<WeaponSO>();
        [SerializeField] private List<ItemSO> availableItems = new List<ItemSO>();
        [SerializeField] private List<UnitPartSO> availableParts = new List<UnitPartSO>();

        public int MaxSquadSize => maxSquadSize;
        public IReadOnlyList<WeaponSO> AvailableWeapons => availableWeapons;
        public IReadOnlyList<ItemSO> AvailableItems => availableItems;
        public IReadOnlyList<UnitPartSO> AvailableParts => availableParts;

        public IEnumerable<UnitPartSO> GetAvailableParts(UnitPartSlot slot)
        {
            return availableParts.Where(p => p != null && p.Slot == slot);
        }

        private void OnValidate()
        {
            if (availableWeapons.Contains(null))
                Debug.LogWarning($"{name}: availableWeapons contains an empty slot", this);

            if (availableItems.Contains(null))
                Debug.LogWarning($"{name}: availableItems contains an empty slot", this);

            if (availableParts.Contains(null))
                Debug.LogWarning($"{name}: availableParts contains an empty slot", this);

            if (availableParts.Where(p => p != null).Distinct().Count() != availableParts.Count(p => p != null))
                Debug.LogWarning($"{name}: availableParts contains the same part more than once", this);
        }
    }
}
