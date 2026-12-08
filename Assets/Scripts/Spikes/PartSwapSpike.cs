using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Spikes
{
    public class PartSwapSpike : MonoBehaviour
    {
        [Tooltip("Renderer on the knight in the scene, e.g. Head_Mesh")]
        [SerializeField] private SkinnedMeshRenderer target;

        [Tooltip("Renderer inside a source FBX in the Project window")]
        [SerializeField] private SkinnedMeshRenderer source;

        [Tooltip("Root transform of the knight rig: FemaleSharedRig/Root")]
        [SerializeField] private Transform rigRoot;

        [Tooltip("Off: swap mesh on the target renderer (disable/enable around it). " +
                 "On: hide target and create a new SkinnedMeshRenderer next to it")]
        [SerializeField] private bool createNewRenderer;

        // Renderer created by the last swap in 'new renderer' mode, replaced on the next swap
        private SkinnedMeshRenderer spawnedRenderer;

        [ContextMenu("Swap")]
        private void Swap()
        {
            // 0. Guard
            if (target == null || source == null || rigRoot == null)
            {
                Debug.LogError($"{name}: target, source and rigRoot must all be assigned", this);
                return;
            }

            if (source.sharedMesh == null)
            {
                Debug.LogError($"{name}: source '{source.name}' has no mesh", this);
                return;
            }

            if (source.bones.Length == 0)
            {
                Debug.LogError($"{name}: source '{source.name}' has no bones (not skinned?)", this);
                return;
            }

            if (source.sharedMesh.bindposes.Length != source.bones.Length)
                Debug.LogWarning($"{name}: bindposes ({source.sharedMesh.bindposes.Length}) != bones ({source.bones.Length})", this);

            Dictionary<string, Transform> boneMap = BuildBoneMap();

            Transform[] sourceBones = source.bones;
            Transform[] newBones = new Transform[sourceBones.Length];
            int missingCount = 0;

            for (int i = 0; i < sourceBones.Length; i++)
            {
                Transform sourceBone = sourceBones[i];
                if (sourceBone == null)
                {
                    Debug.LogError($"{name}: source bone [{i}] is null", this);
                    missingCount++;
                    continue;
                }

                if (!boneMap.TryGetValue(sourceBone.name, out Transform bone))
                {
                    Debug.LogError($"{name}: bone '{sourceBone.name}' not found under '{rigRoot.name}'", this);
                    missingCount++;
                    continue;
                }

                newBones[i] = bone;
            }

            if (missingCount > 0)
            {
                Debug.LogError($"{name}: {missingCount}/{sourceBones.Length} bones missing, swap aborted", this);
                return;
            }

            // 3. rootBone by name
            if (source.rootBone == null)
            {
                Debug.LogError($"{name}: source '{source.name}' has no rootBone", this);
                return;
            }

            if (!boneMap.TryGetValue(source.rootBone.name, out Transform newRootBone))
            {
                Debug.LogError($"{name}: rootBone '{source.rootBone.name}' not found under '{rigRoot.name}'", this);
                return;
            }


            // Diagnostic: compare vertex layouts (stride error = layouts differ)
            if (target.sharedMesh != null)
                LogLayout("target (old)", target.sharedMesh);
            LogLayout("source (new)", source.sharedMesh);

            // 4. Apply
            SkinnedMeshRenderer applied = createNewRenderer
                ? ApplyToNewRenderer(newBones, newRootBone)
                : ApplyToExistingRenderer(target, newBones, newRootBone);

            // 5. Summary
            Debug.Log($"{name}: swapped ({(createNewRenderer ? "new renderer" : "existing renderer")}) " +
                      $"'{applied.name}' -> mesh '{source.sharedMesh.name}', " +
                      $"{newBones.Length} bones, rootBone '{newRootBone.name}'", this);
        }

        // Option A: reuse the target renderer. Disable/enable forces Unity
        // to rebuild its skinning buffers for the new mesh layout.
        private SkinnedMeshRenderer ApplyToExistingRenderer(SkinnedMeshRenderer smr, Transform[] bones, Transform rootBone)
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(smr, "Part Swap");
#endif
            smr.enabled = false;
            AssignPart(smr, bones, rootBone);
            smr.enabled = true;
            return smr;
        }

        // Option B: hide the target and build a fresh renderer next to it,
        // so no buffer from the old mesh is ever reused.
        private SkinnedMeshRenderer ApplyToNewRenderer(Transform[] bones, Transform rootBone)
        {
            // Swap again -> replace the renderer created last time instead of stacking a new one
            if (spawnedRenderer != null)
                DestroyObject(spawnedRenderer.gameObject);

            GameObject go = new GameObject($"{source.name}_Swapped");
            go.transform.SetParent(target.transform.parent, false);
            go.transform.SetLocalPositionAndRotation(target.transform.localPosition, target.transform.localRotation);
            go.transform.localScale = target.transform.localScale;
            go.layer = target.gameObject.layer;

            SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.shadowCastingMode = target.shadowCastingMode;
            smr.receiveShadows = target.receiveShadows;
            smr.updateWhenOffscreen = target.updateWhenOffscreen;
            AssignPart(smr, bones, rootBone);

#if UNITY_EDITOR
            UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Part Swap");
            UnityEditor.Undo.RecordObject(target.gameObject, "Part Swap");
#endif
            target.gameObject.SetActive(false);
            spawnedRenderer = smr;
            return smr;
        }

        private void AssignPart(SkinnedMeshRenderer smr, Transform[] bones, Transform rootBone)
        {
            smr.sharedMesh = source.sharedMesh;
            smr.bones = bones;
            smr.rootBone = rootBone;
            smr.sharedMaterials = source.sharedMaterials;
            smr.localBounds = source.localBounds;
        }

        private void DestroyObject(GameObject go)
        {
            if (Application.isPlaying)
                Destroy(go);
            else
                DestroyImmediate(go);
        }

        private void LogLayout(string label, Mesh mesh)
        {
            var attrs = mesh.GetVertexAttributes();
            string list = string.Join(", ", System.Array.ConvertAll(attrs, a => $"{a.attribute}:{a.format}x{a.dimension}(s{a.stream})"));
            Debug.Log($"{name}: {label} '{mesh.name}' verts={mesh.vertexCount} streams={mesh.vertexBufferCount} " +
                      $"stride0={mesh.GetVertexBufferStride(0)} bones={mesh.bindposes.Length} " +
                      $"blendShapes={mesh.blendShapeCount} attrs=[{list}]", this);
        }

        private Dictionary<string, Transform> BuildBoneMap()
        {
            Dictionary<string, Transform> boneMap = new Dictionary<string, Transform>();

            foreach (Transform bone in rigRoot.GetComponentsInChildren<Transform>(true))
            {
                if (boneMap.TryGetValue(bone.name, out Transform existing))
                {
                    Debug.LogWarning($"{name}: duplicate bone name '{bone.name}', keeping '{GetPath(existing)}', " +
                                     $"ignoring '{GetPath(bone)}'", this);
                    continue;
                }

                boneMap.Add(bone.name, bone);
            }

            return boneMap;
        }

        private string GetPath(Transform t)
        {
            string path = t.name;
            while (t != rigRoot && t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
