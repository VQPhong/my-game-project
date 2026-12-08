using System;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Units.Appearance
{
    /// <summary>
    /// Shows one UnitPartSO per slot on the unit's rig.
    /// Each slot owns a fixed SkinnedMeshRenderer; applying a part swaps mesh, bones and material on it
    /// (decision D5). Bones are remapped by name onto this unit's rig (decision D6).
    /// </summary>
    public class UnitAppearance : MonoBehaviour
    {
        [Tooltip("Root of the shared rig on this unit: FemaleSharedRig/Root")]
        [SerializeField] private Transform rigRoot;

        [Tooltip("Body applied on Awake. Also the fallback for ResetPart. Leave empty to keep the prefab's meshes")]
        [SerializeField] private UnitBodySO defaultBody;

        [Header("Slot renderers")]
        [SerializeField] private SkinnedMeshRenderer headRenderer;
        [SerializeField] private SkinnedMeshRenderer upperTorsoRenderer;
        [SerializeField] private SkinnedMeshRenderer lowerTorsoRenderer;
        [SerializeField] private SkinnedMeshRenderer armLeftRenderer;
        [SerializeField] private SkinnedMeshRenderer armRightRenderer;

        private static readonly UnitPartSlot[] AllSlots = (UnitPartSlot[])Enum.GetValues(typeof(UnitPartSlot));

        private Dictionary<string, Transform> boneMap;

        private readonly UnitPartSO[] currentParts = new UnitPartSO[AllSlots.Length];

        private UnitBodySO currentBody;

        public UnitBodySO CurrentBody => currentBody;

        private void Awake()
        {
            if (defaultBody != null)
                ApplyBody(defaultBody);
        }

        public void ApplyBody(UnitBodySO body)
        {
            if (body == null)
            {
                Debug.LogWarning($"{name}: ApplyBody called with null body", this);
                return;
            }

            currentBody = body;

            foreach (UnitPartSlot slot in AllSlots)
            {
                UnitPartSO part = body.GetDefault(slot);
                if (part == null)
                {
                    Debug.LogWarning($"{name}: body '{body.name}' has no default part for {slot}", this);
                    continue;
                }

                TryApplyPart(part);
            }
        }

        /// <summary>
        /// Applies a body, then overrides slots with the given parts. Null entries are skipped,
        /// so empty loadout slots keep the body's default part.
        /// </summary>
        public void Apply(UnitBodySO body, IEnumerable<UnitPartSO> overrideParts)
        {
            ApplyBody(body);

            if (overrideParts == null)
                return;

            foreach (UnitPartSO part in overrideParts)
            {
                if (part != null)
                    TryApplyPart(part);
            }
        }

        public bool TryApplyPart(UnitPartSO part)
        {
            if (part == null)
            {
                Debug.LogWarning($"{name}: TryApplyPart called with null part", this);
                return false;
            }

            SkinnedMeshRenderer smr = GetRenderer(part.Slot);
            if (smr == null)
            {
                Debug.LogError($"{name}: renderer for slot {part.Slot} is not assigned", this);
                return false;
            }

            // Guard against wiring a renderer from the Project window (an FBX/prefab asset):
            // swapping on it would modify the shared asset, not this unit
            if (!smr.transform.IsChildOf(transform))
            {
                Debug.LogError($"{name}: renderer for slot {part.Slot} ('{smr.name}') is not a child of this unit. " +
                               "Drag it from the prefab hierarchy, not from the Project window", this);
                return false;
            }

            if (part.Mesh == null)
            {
                Debug.LogError($"{name}: part '{part.name}' has no mesh (check its sourceRenderer)", part);
                return false;
            }

            if (!TryMapBones(part, out Transform[] bones, out Transform rootBone))
                return false;

            bool wasEnabled = smr.enabled;
            smr.enabled = false;

            smr.sharedMesh = part.Mesh;
            smr.bones = bones;
            smr.rootBone = rootBone;
            smr.sharedMaterial = part.Material;
            smr.localBounds = part.SourceLocalBounds;

            smr.enabled = wasEnabled;
            smr.gameObject.SetActive(true);

            currentParts[(int)part.Slot] = part;
            return true;
        }

        public bool ResetPart(UnitPartSlot slot)
        {
            UnitBodySO body = currentBody != null ? currentBody : defaultBody;
            if (body == null)
            {
                Debug.LogWarning($"{name}: cannot reset {slot}, no body applied and defaultBody is empty", this);
                return false;
            }

            UnitPartSO part = body.GetDefault(slot);
            if (part == null)
            {
                Debug.LogWarning($"{name}: body '{body.name}' has no default part for {slot}", this);
                return false;
            }

            return TryApplyPart(part);
        }

        public UnitPartSO GetCurrentPart(UnitPartSlot slot) => currentParts[(int)slot];

        private bool TryMapBones(UnitPartSO part, out Transform[] bones, out Transform rootBone)
        {
            bones = null;
            rootBone = null;

            Dictionary<string, Transform> map = GetBoneMap();
            if (map == null)
                return false;

            Transform[] sourceBones = part.SourceBones;
            if (sourceBones.Length == 0)
            {
                Debug.LogError($"{name}: part '{part.name}' has no bones", part);
                return false;
            }

            Transform[] mapped = new Transform[sourceBones.Length];
            int missingCount = 0;

            for (int i = 0; i < sourceBones.Length; i++)
            {
                Transform sourceBone = sourceBones[i];
                if (sourceBone == null || !map.TryGetValue(sourceBone.name, out Transform bone))
                {
                    string boneName = sourceBone != null ? sourceBone.name : $"<null #{i}>";
                    Debug.LogError($"{name}: part '{part.name}' needs bone '{boneName}', not found under '{rigRoot.name}'", this);
                    missingCount++;
                    continue;
                }

                mapped[i] = bone;
            }

            if (missingCount > 0)
            {
                Debug.LogError($"{name}: part '{part.name}' skipped, {missingCount}/{sourceBones.Length} bones missing", this);
                return false;
            }

            Transform sourceRoot = part.SourceRootBone;
            if (sourceRoot == null || !map.TryGetValue(sourceRoot.name, out rootBone))
            {
                string rootName = sourceRoot != null ? sourceRoot.name : "<null>";
                Debug.LogError($"{name}: part '{part.name}' rootBone '{rootName}' not found under '{rigRoot.name}'", this);
                return false;
            }

            bones = mapped;
            return true;
        }

        private Dictionary<string, Transform> GetBoneMap()
        {
            if (boneMap != null)
                return boneMap;

            if (rigRoot == null)
            {
                Debug.LogError($"{name}: rigRoot is not assigned", this);
                return null;
            }

            boneMap = new Dictionary<string, Transform>();
            foreach (Transform bone in rigRoot.GetComponentsInChildren<Transform>(true))
            {
                if (boneMap.ContainsKey(bone.name))
                {
                    Debug.LogWarning($"{name}: duplicate bone name '{bone.name}' under '{rigRoot.name}', keeping the first", this);
                    continue;
                }

                boneMap.Add(bone.name, bone);
            }

            return boneMap;
        }

        private SkinnedMeshRenderer GetRenderer(UnitPartSlot slot)
        {
            switch (slot)
            {
                case UnitPartSlot.Head: return headRenderer;
                case UnitPartSlot.UpperTorso: return upperTorsoRenderer;
                case UnitPartSlot.LowerTorso: return lowerTorsoRenderer;
                case UnitPartSlot.ArmLeft: return armLeftRenderer;
                case UnitPartSlot.ArmRight: return armRightRenderer;
                default: throw new ArgumentOutOfRangeException(nameof(slot), slot, "Unhandled UnitPartSlot");
            }
        }

        private void OnValidate()
        {
            if (rigRoot == null)
                Debug.LogWarning($"{name}: rigRoot is not assigned", this);
            else if (!rigRoot.IsChildOf(transform))
                Debug.LogWarning($"{name}: rigRoot '{rigRoot.name}' is not a child of this unit", this);

            foreach (UnitPartSlot slot in AllSlots)
            {
                SkinnedMeshRenderer smr = GetRenderer(slot);
                if (smr == null)
                    Debug.LogWarning($"{name}: renderer for slot {slot} is not assigned", this);
                else if (!smr.transform.IsChildOf(transform))
                    Debug.LogWarning($"{name}: renderer for slot {slot} ('{smr.name}') is not a child of this unit " +
                                     "(dragged from the Project window?)", this);
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Apply Default Body")]
        private void ContextApplyDefaultBody()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning($"{name}: run this in Play mode (edit-mode swaps would be saved into the prefab/scene)", this);
                return;
            }

            ApplyBody(defaultBody);
        }
#endif
    }
}
