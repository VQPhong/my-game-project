using System;
using UnityEngine;

namespace Assets.Scripts.Units.Appearance
{
    /// <summary>
    /// One swappable body part: a skinned mesh from a source FBX plus the material to render it with.
    /// Same mesh in a different color = a different UnitPartSO asset (decision D3).
    /// </summary>
    [CreateAssetMenu(fileName = "New Unit Part", menuName = "Game/Appearance/Unit Part")]
    public class UnitPartSO : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private UnitPartSlot slot;

        [Tooltip("SkinnedMeshRenderer inside the source FBX (drag the child GameObject from the Project window). " +
                 "Provides the mesh, bone names and root bone name. The FBX must use the shared rig.")]
        [SerializeField] private SkinnedMeshRenderer sourceRenderer;

        [SerializeField] private Material material;

        public string DisplayName => displayName;
        public UnitPartSlot Slot => slot;
        public Material Material => material;

        public Mesh Mesh => sourceRenderer != null ? sourceRenderer.sharedMesh : null;

        /// <summary>Bones of the source rig, in the order the mesh's bindposes expect. Allocates a new array on each call.</summary>
        public Transform[] SourceBones => sourceRenderer != null ? sourceRenderer.bones : Array.Empty<Transform>();

        public Transform SourceRootBone => sourceRenderer != null ? sourceRenderer.rootBone : null;

        public Bounds SourceLocalBounds => sourceRenderer != null ? sourceRenderer.localBounds : default;

        private void OnValidate()
        {
            if (material == null)
                Debug.LogWarning($"{name}: material is not assigned", this);

            if (sourceRenderer == null)
            {
                Debug.LogWarning($"{name}: sourceRenderer is not assigned", this);
                return;
            }

            Mesh mesh = sourceRenderer.sharedMesh;
            if (mesh == null)
            {
                Debug.LogWarning($"{name}: sourceRenderer '{sourceRenderer.name}' has no mesh", this);
                return;
            }

            if (mesh.subMeshCount != 1)
                Debug.LogWarning($"{name}: mesh '{mesh.name}' has {mesh.subMeshCount} submeshes, only one material will be applied", this);

            Transform[] bones = sourceRenderer.bones;
            if (bones.Length == 0)
            {
                Debug.LogWarning($"{name}: sourceRenderer '{sourceRenderer.name}' has no bones", this);
                return;
            }

            if (Array.IndexOf(bones, null) >= 0)
                Debug.LogWarning($"{name}: sourceRenderer '{sourceRenderer.name}' has missing (null) bones", this);

            int bindposeCount = mesh.bindposes.Length;
            if (bindposeCount != bones.Length)
                Debug.LogWarning($"{name}: mesh '{mesh.name}' has {bindposeCount} bindposes but renderer has {bones.Length} bones", this);

            if (sourceRenderer.rootBone == null)
                Debug.LogWarning($"{name}: sourceRenderer '{sourceRenderer.name}' has no rootBone", this);
        }
    }
}
