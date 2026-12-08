#if UNITY_EDITOR
using Assets.Scripts.Units.Appearance;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.EditorTools
{
    /// <summary>
    /// Creates UnitPartSO assets (and optionally a UnitBodySO) from the skinned meshes of a model (FBX).
    /// Slot is guessed from the mesh GameObject name. One part per mesh per material variant (decision D3).
    /// Existing assets with the same name are reused, never overwritten.
    /// </summary>
    public class UnitPartGenerator : EditorWindow
    {
        private const string LogPrefix = "[UnitPartGenerator]";

        [SerializeField] private GameObject sourceModel;
        [SerializeField] private string namePrefix = "";
        [Tooltip("One set of parts per material. Leave empty to use each mesh's own material from the FBX.")]
        [SerializeField] private List<Material> materialVariants = new List<Material>();
        [SerializeField] private string partsFolder = "Assets/Data/Appearance/Parts";
        [Tooltip("Create a UnitBodySO per material variant when all 5 slots are found.")]
        [SerializeField] private bool createBody = true;
        [SerializeField] private string bodiesFolder = "Assets/Data/Appearance/Bodies";

        private SerializedObject serializedWindow;
        private List<DetectedPart> detected;
        private Vector2 scroll;

        private class DetectedPart
        {
            public SkinnedMeshRenderer Renderer;
            public UnitPartSlot? Slot;
            public string Issue;

            public bool IsValid => Issue == null;
        }

        [MenuItem("Tools/Appearance/Unit Part Generator")]
        private static void Open()
        {
            UnitPartGenerator window = GetWindow<UnitPartGenerator>("Unit Part Generator");

            if (Selection.activeObject is GameObject selected && IsModelAsset(selected))
            {
                window.sourceModel = selected;
                window.OnSourceChanged();
            }

            window.Show();
        }

        private void OnEnable()
        {
            serializedWindow = new SerializedObject(this);
        }

        private void OnGUI()
        {
            serializedWindow.Update();

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedWindow.FindProperty(nameof(sourceModel)));
            bool sourceChanged = EditorGUI.EndChangeCheck();

            EditorGUILayout.PropertyField(serializedWindow.FindProperty(nameof(namePrefix)));
            EditorGUILayout.PropertyField(serializedWindow.FindProperty(nameof(materialVariants)), true);
            EditorGUILayout.PropertyField(serializedWindow.FindProperty(nameof(partsFolder)));
            EditorGUILayout.PropertyField(serializedWindow.FindProperty(nameof(createBody)));
            if (createBody)
                EditorGUILayout.PropertyField(serializedWindow.FindProperty(nameof(bodiesFolder)));

            serializedWindow.ApplyModifiedProperties();

            if (sourceChanged)
                OnSourceChanged();

            EditorGUILayout.Space();

            if (!IsModelAsset(sourceModel))
            {
                EditorGUILayout.HelpBox("Drag a model asset (FBX) from the Project window into Source Model.", MessageType.Info);
                return;
            }

            if (detected == null)
                detected = Detect(sourceModel);

            DrawPreview();
            DrawGenerateButton();
        }

        private void OnSourceChanged()
        {
            detected = IsModelAsset(sourceModel) ? Detect(sourceModel) : null;

            if (sourceModel != null)
                namePrefix = SanitizeFileName(sourceModel.name);
        }

        private void DrawPreview()
        {
            EditorGUILayout.LabelField("Detected meshes", EditorStyles.boldLabel);

            if (GUILayout.Button("Refresh", GUILayout.Width(80)))
                detected = Detect(sourceModel);

            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MaxHeight(200));
            foreach (DetectedPart part in detected)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.ObjectField(part.Renderer, typeof(SkinnedMeshRenderer), false, GUILayout.Width(200));
                    string status = part.IsValid ? part.Slot.ToString() : $"SKIPPED: {part.Issue}";
                    EditorGUILayout.LabelField(status);
                }
            }
            EditorGUILayout.EndScrollView();

            List<UnitPartSlot> missing = GetMissingSlots();
            if (missing.Count > 0)
            {
                string message = $"Missing slots: {string.Join(", ", missing)}.";
                if (createBody)
                    message += " No body will be created.";
                EditorGUILayout.HelpBox(message, MessageType.Warning);
            }
        }

        private void DrawGenerateButton()
        {
            int validCount = detected.Count(d => d.IsValid);
            int variantCount = Math.Max(1, materialVariants.Count(m => m != null));
            bool canGenerate = validCount > 0 && !string.IsNullOrWhiteSpace(namePrefix);

            if (string.IsNullOrWhiteSpace(namePrefix))
                EditorGUILayout.HelpBox("Name Prefix is required.", MessageType.Error);

            using (new EditorGUI.DisabledScope(!canGenerate))
            {
                if (GUILayout.Button($"Generate {validCount * variantCount} part(s)", GUILayout.Height(28)))
                    Generate();
            }
        }

        private List<UnitPartSlot> GetMissingSlots()
        {
            HashSet<UnitPartSlot> found = new HashSet<UnitPartSlot>(
                detected.Where(d => d.IsValid).Select(d => d.Slot.Value));

            return Enum.GetValues(typeof(UnitPartSlot))
                .Cast<UnitPartSlot>()
                .Where(s => !found.Contains(s))
                .ToList();
        }

        // ---------- Detection ----------

        private static bool IsModelAsset(GameObject go)
        {
            return go != null && PrefabUtility.GetPrefabAssetType(go) == PrefabAssetType.Model;
        }

        private static List<DetectedPart> Detect(GameObject model)
        {
            List<DetectedPart> result = new List<DetectedPart>();
            HashSet<UnitPartSlot> usedSlots = new HashSet<UnitPartSlot>();

            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                DetectedPart part = new DetectedPart
                {
                    Renderer = renderer,
                    Slot = GuessSlot(renderer.name) ?? GuessSlot(renderer.sharedMesh != null ? renderer.sharedMesh.name : "")
                };

                if (renderer.sharedMesh == null)
                    part.Issue = "no mesh";
                else if (renderer.bones.Length == 0)
                    part.Issue = "no bones (not skinned to a rig)";
                else if (part.Slot == null)
                    part.Issue = "name does not match any slot";
                else if (!usedSlots.Add(part.Slot.Value))
                    part.Issue = $"slot {part.Slot} already taken by another mesh";

                result.Add(part);
            }

            return result;
        }

        /// <summary>
        /// Maps a mesh name to a slot. Name is reduced to lowercase letters first,
        /// so "Arm_L", "arm.l" and "ArmLeft" all become "arml...".
        /// Order matters: arms before torso ("UpperArm_L"), lower before upper/torso ("LowerTorso").
        /// </summary>
        private static UnitPartSlot? GuessSlot(string objectName)
        {
            string key = new string(objectName.Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());

            if (key.Contains("arml") || key.Contains("leftarm"))
                return UnitPartSlot.ArmLeft;
            if (key.Contains("armr") || key.Contains("rightarm"))
                return UnitPartSlot.ArmRight;
            if (key.Contains("head"))
                return UnitPartSlot.Head;
            if (key.Contains("lower") || key.Contains("pelvis") || key.Contains("legs"))
                return UnitPartSlot.LowerTorso;
            if (key.Contains("upper") || key.Contains("torso") || key.Contains("chest"))
                return UnitPartSlot.UpperTorso;

            return null;
        }

        // ---------- Generation ----------

        private void Generate()
        {
            if (!partsFolder.StartsWith("Assets/") || (createBody && !bodiesFolder.StartsWith("Assets/")))
            {
                Debug.LogError($"{LogPrefix} output folders must start with 'Assets/'");
                return;
            }

            string prefix = SanitizeFileName(namePrefix);
            string modelPartsFolder = $"{partsFolder.TrimEnd('/')}/{prefix}";

            List<DetectedPart> validParts = detected.Where(d => d.IsValid).ToList();
            List<Material> variants = materialVariants.Where(m => m != null).Distinct().ToList();
            bool useOwnMaterial = variants.Count == 0;
            if (useOwnMaterial)
                variants.Add(null);

            EnsureFolder(modelPartsFolder);
            if (createBody)
                EnsureFolder(bodiesFolder.TrimEnd('/'));

            StringBuilder report = new StringBuilder();
            int created = 0;
            int reused = 0;

            foreach (Material variant in variants)
            {
                Dictionary<UnitPartSlot, UnitPartSO> partsBySlot = new Dictionary<UnitPartSlot, UnitPartSO>();

                foreach (DetectedPart detectedPart in validParts)
                {
                    UnitPartSlot slot = detectedPart.Slot.Value;
                    Material material = variant != null ? variant : detectedPart.Renderer.sharedMaterial;

                    if (material == null)
                    {
                        Debug.LogWarning($"{LogPrefix} '{detectedPart.Renderer.name}' has no material, skipped", detectedPart.Renderer);
                        continue;
                    }

                    string path = $"{modelPartsFolder}/{prefix}_{slot}_{SanitizeFileName(material.name)}.asset";
                    UnitPartSO part = AssetDatabase.LoadAssetAtPath<UnitPartSO>(path);

                    if (part != null)
                    {
                        reused++;
                        report.AppendLine($"  exists:  {path}");
                    }
                    else
                    {
                        part = CreatePart(path, $"{prefix} {slot} ({material.name})", slot, detectedPart.Renderer, material);
                        created++;
                        report.AppendLine($"  created: {path}");
                    }

                    partsBySlot[slot] = part;
                }

                if (createBody)
                {
                    string bodyName = useOwnMaterial ? $"{prefix}_Body" : $"{prefix}_Body_{SanitizeFileName(variant.name)}";
                    string bodyDisplayName = useOwnMaterial ? prefix : $"{prefix} ({variant.name})";
                    report.AppendLine(TryCreateBody($"{bodiesFolder.TrimEnd('/')}/{bodyName}.asset", bodyDisplayName, partsBySlot));
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"{LogPrefix} {created} part(s) created, {reused} already existed (left untouched)\n{report}");
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(modelPartsFolder));
        }

        private static UnitPartSO CreatePart(string path, string displayName, UnitPartSlot slot, SkinnedMeshRenderer source, Material material)
        {
            UnitPartSO part = CreateInstance<UnitPartSO>();

            SerializedObject so = new SerializedObject(part);
            FindRequired(so, "displayName").stringValue = displayName;
            FindRequired(so, "slot").intValue = (int)slot;
            FindRequired(so, "sourceRenderer").objectReferenceValue = source;
            FindRequired(so, "material").objectReferenceValue = material;
            so.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(part, path);
            return part;
        }

        private static string TryCreateBody(string path, string displayName, Dictionary<UnitPartSlot, UnitPartSO> partsBySlot)
        {
            if (AssetDatabase.LoadAssetAtPath<UnitBodySO>(path) != null)
                return $"  body exists:  {path}";

            List<UnitPartSlot> missing = Enum.GetValues(typeof(UnitPartSlot))
                .Cast<UnitPartSlot>()
                .Where(s => !partsBySlot.ContainsKey(s))
                .ToList();

            if (missing.Count > 0)
                return $"  body NOT created ({path}): missing {string.Join(", ", missing)}";

            UnitBodySO body = CreateInstance<UnitBodySO>();

            SerializedObject so = new SerializedObject(body);
            FindRequired(so, "displayName").stringValue = displayName;
            foreach (KeyValuePair<UnitPartSlot, UnitPartSO> pair in partsBySlot)
                FindRequired(so, BodyFieldName(pair.Key)).objectReferenceValue = pair.Value;
            so.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.CreateAsset(body, path);
            return $"  body created: {path}";
        }

        /// <summary>Serialized field names of UnitBodySO. Keep in sync with that class.</summary>
        private static string BodyFieldName(UnitPartSlot slot)
        {
            switch (slot)
            {
                case UnitPartSlot.Head: return "head";
                case UnitPartSlot.UpperTorso: return "upperTorso";
                case UnitPartSlot.LowerTorso: return "lowerTorso";
                case UnitPartSlot.ArmLeft: return "armLeft";
                case UnitPartSlot.ArmRight: return "armRight";
                default: throw new ArgumentOutOfRangeException(nameof(slot), slot, "Unhandled UnitPartSlot");
            }
        }

        // ---------- Helpers ----------

        private static SerializedProperty FindRequired(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property == null)
                throw new InvalidOperationException(
                    $"{LogPrefix} field '{propertyName}' not found on {so.targetObject.GetType().Name}. Was it renamed?");
            return property;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static string SanitizeFileName(string value)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            return new string(value.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }
    }
}
#endif
