namespace Assets.Scripts.Units.Appearance
{
    /// <summary>
    /// Body slot a part occupies. A character always has exactly one part per slot.
    /// Serialized as int: only append new values at the end, never reorder or remove.
    /// </summary>
    public enum UnitPartSlot
    {
        Head = 0,
        UpperTorso = 1,
        LowerTorso = 2,
        ArmLeft = 3,
        ArmRight = 4,
    }
}
