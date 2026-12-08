using System;
using UnityEngine;

namespace Assets.Scripts.Units.Appearance
{
    /// <summary>
    /// Default look of a character: one part per slot, used when the loadout leaves a slot empty.
    /// The rig and Animator belong to the Unit prefab, not to this data (decision D7).
    /// </summary>
    [CreateAssetMenu(fileName = "New Unit Body", menuName = "Game/Appearance/Unit Body")]
    public class UnitBodySO : ScriptableObject
    {
        [SerializeField] private string displayName;

        [Header("Default parts")]
        [SerializeField] private UnitPartSO head;
        [SerializeField] private UnitPartSO upperTorso;
        [SerializeField] private UnitPartSO lowerTorso;
        [SerializeField] private UnitPartSO armLeft;
        [SerializeField] private UnitPartSO armRight;

        public string DisplayName => displayName;

        public UnitPartSO GetDefault(UnitPartSlot slot)
        {
            switch (slot)
            {
                case UnitPartSlot.Head: return head;
                case UnitPartSlot.UpperTorso: return upperTorso;
                case UnitPartSlot.LowerTorso: return lowerTorso;
                case UnitPartSlot.ArmLeft: return armLeft;
                case UnitPartSlot.ArmRight: return armRight;
                default: throw new ArgumentOutOfRangeException(nameof(slot), slot, "Unhandled UnitPartSlot");
            }
        }

        private void OnValidate()
        {
            foreach (UnitPartSlot slot in Enum.GetValues(typeof(UnitPartSlot)))
            {
                UnitPartSO part = GetDefault(slot);

                if (part == null)
                    Debug.LogWarning($"{name}: default part for slot {slot} is not assigned", this);
                else if (part.Slot != slot)
                    Debug.LogWarning($"{name}: part '{part.name}' is slot {part.Slot} but assigned to {slot}", this);
            }
        }
    }
}
