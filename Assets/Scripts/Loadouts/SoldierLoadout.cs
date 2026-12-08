using Assets.Scripts.Items;
using Assets.Scripts.Soldiers;
using Assets.Scripts.Traits;
using Assets.Scripts.Units.Appearance;
using Assets.Scripts.Weapons;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Burst.CompilerServices;

namespace Assets.Scripts.Loadouts
{
    public class SoldierLoadout
    {
        public SoldierSO Soldier { get; }
        public WeaponSO Weapon { get; private set; }
        public ItemSO Item { get; private set; }

        private readonly LoadoutOptionsSO options;

        // Override per slot, indexed by (int)slot. Null = use the body's default part
        private readonly UnitPartSO[] partOverrides
            = new UnitPartSO[Enum.GetValues(typeof(UnitPartSlot)).Length];

        /// <summary>Default appearance, fixed per soldier. Parts override individual slots.</summary>
        public UnitBodySO Body => Soldier.Body;

        /// <summary>Override parts indexed by slot, null entries = body default. Pass to UnitAppearance.Apply(Body, PartOverrides).</summary>
        public IReadOnlyList<UnitPartSO> PartOverrides => partOverrides;

        public SoldierLoadout(SoldierSO soldier, LoadoutOptionsSO options)
        {
            if (soldier == null)
            {
                throw new ArgumentNullException(nameof(soldier));
            }

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            Soldier = soldier;
            this.options = options;

            ResetToDefaults();
        }

        /// <summary>
        /// Weapon is required: null or a weapon outside AvailableWeapons is rejected.
        /// </summary>
        public bool TrySetWeapon(WeaponSO weapon)
        {
            if (weapon == null)
                return false;

            if (!options.AvailableWeapons.Contains(weapon))
                return false;

            Weapon = weapon;
            return true;
        }

        public bool TrySetItem(ItemSO item)
        {
            if (item == null)
            {
                Item = null;
                return true;
            }

            if (!options.AvailableItems.Contains(item))
                return false;

            Item = item;
            return true;
        }

        public void ResetToDefaults()
        {
            Weapon = Soldier.DefaultWeapon;
            Item = Soldier.DefaultItem;
            Array.Clear(partOverrides, 0, partOverrides.Length);
        }

        /// <summary>
        /// Override for a slot, or null if the slot uses the body default.
        /// </summary>
        public UnitPartSO GetPartOverride(UnitPartSlot slot)
        {
            return partOverrides[(int)slot];
        }

        /// <summary>
        /// Part that will actually be shown: the override if set, else the body default (for UI).
        /// Null if neither exists (no override and no body).
        /// </summary>
        public UnitPartSO GetEffectivePart(UnitPartSlot slot)
        {
            UnitPartSO part = partOverrides[(int)slot];
            if (part != null)
                return part;

            return Body != null ? Body.GetDefault(slot) : null;
        }

        /// <summary>
        /// Puts a part into its own slot (part.Slot). Null or a part outside AvailableParts is rejected.
        /// To go back to the body default, use ClearPart.
        /// </summary>
        public bool TrySetPart(UnitPartSO part)
        {
            if (part == null)
                return false;

            if (!options.AvailableParts.Contains(part))
                return false;

            partOverrides[(int)part.Slot] = part;
            return true;
        }

        /// <summary>
        /// Removes the override so the slot falls back to the body default. Never fails.
        /// </summary>
        public void ClearPart(UnitPartSlot slot)
        {
            partOverrides[(int)slot] = null;
        }

        public List<TraitEffectSO> GetAllTraits()
        {
            List<TraitEffectSO> listTraits = new List<TraitEffectSO>();

            listTraits.AddRange(Soldier.InnateTraits.Where(t => t != null));

            if (Item != null)
            {
                listTraits.AddRange(Item.Traits.Where(t => t != null));
            }

            return listTraits;
        }
    }

}
