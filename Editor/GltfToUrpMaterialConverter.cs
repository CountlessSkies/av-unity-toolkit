using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AVUnityToolkit.Editor
{
    public class GltfToUrpMaterialConverter : EditorWindow
    {
        [MenuItem("Tools/Ascend Visual Toolkit/glTF to URP Material Converter")]
        public static void ShowWindow()
        {
            GltfToUrpMaterialConverter window = GetWindow<GltfToUrpMaterialConverter>("glTF to URP Converter");
            window.minSize = new Vector2(350, 170);
            window.maxSize = new Vector2(350, 170);
        }

        private void OnGUI()
        {
            // Title Header Styling
            GUILayout.Space(10);
            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel);
            titleStyle.fontSize = 15;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            GUILayout.Label("glTF to URP Material Converter", titleStyle);
            GUILayout.Label("Ascend Visual Toolkit", EditorStyles.centeredGreyMiniLabel);
            GUILayout.Space(15);

            // Conversion Options GUI Layout
            if (GUILayout.Button("Convert Selected (Object / Material)", GUILayout.Height(35)))
            {
                ConvertSelected();
            }

            GUILayout.Space(5);

            if (GUILayout.Button("Convert All in Current Active Scene", GUILayout.Height(35)))
            {
                if (EditorUtility.DisplayDialog("Confirm Action", 
                    "Are you sure you want to convert ALL materials on all GameObjects in the current active scene?", "Yes, Convert All", "Cancel"))
                {
                    ConvertAllInScene();
                }
            }

            GUILayout.Space(10);
            GUILayout.Label("Note: Standalone material assets are modified in-place.", EditorStyles.wordWrappedMiniLabel);
        }

        private static void ConvertSelected()
        {
            Material[] selectedMatAssets = Selection.GetFiltered<Material>(SelectionMode.Assets);
            GameObject[] selectedObjects = Selection.gameObjects;

            if (selectedMatAssets.Length == 0 && selectedObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("No Selection", "Please select at least one GameObject (Scene/Prefab) or Material Asset (Project Window).", "OK");
                return;
            }

            int convertedCount = 0;
            int totalProcessed = 0;
            Dictionary<Material, Material> cache = new Dictionary<Material, Material>();

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Convert Selected glTF to URP");
            int undoGroup = Undo.GetCurrentGroup();

            // Direct Material Assets Selection
            foreach (Material mat in selectedMatAssets)
            {
                if (mat != null && IsGltfMaterial(mat))
                {
                    totalProcessed++;
                    if (ConvertOrModifyMaterial(mat, cache) != null) convertedCount++;
                }
            }

            // GameObject Selection
            foreach (GameObject go in selectedObjects)
            {
                ProcessGameObjectMaterials(go, cache, ref totalProcessed, ref convertedCount);
            }

            Undo.CollapseUndoOperations(undoGroup);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog("Success", 
                $"Material Conversion Complete!\n\n" +
                $"Processed: {totalProcessed} glTF materials.\n" +
                $"Successfully converted/modified: {convertedCount} materials.", "OK");
        }

        private static void ConvertAllInScene()
        {
#if UNITY_2023_1_OR_NEWER
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include);
#else
            Renderer[] renderers = FindObjectsOfType<Renderer>(true);
#endif
            if (renderers.Length == 0)
            {
                EditorUtility.DisplayDialog("Info", "No renderers found in the current scene.", "OK");
                return;
            }

            int convertedCount = 0;
            int totalProcessed = 0;
            Dictionary<Material, Material> cache = new Dictionary<Material, Material>();

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Convert All Scene glTF to URP");
            int undoGroup = Undo.GetCurrentGroup();

            foreach (Renderer renderer in renderers)
            {
                Undo.RecordObject(renderer, "Change Renderer Materials");
                Material[] sharedMaterials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < sharedMaterials.Length; i++)
                {
                    Material mat = sharedMaterials[i];
                    if (mat != null && IsGltfMaterial(mat))
                    {
                        totalProcessed++;
                        Material convertedMat = ConvertOrModifyMaterial(mat, cache);
                        if (convertedMat != null)
                        {
                            if (convertedMat != mat)
                            {
                                sharedMaterials[i] = convertedMat;
                                changed = true;
                            }
                            convertedCount++;
                        }
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = sharedMaterials;
                    EditorUtility.SetDirty(renderer);
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog("Success", 
                $"Scene Conversion Complete!\n\n" +
                $"Processed: {totalProcessed} glTF materials.\n" +
                $"Successfully converted/modified: {convertedCount} materials in the active scene.", "OK");
        }

        private static void ProcessGameObjectMaterials(GameObject go, Dictionary<Material, Material> cache, ref int totalProcessed, ref int convertedCount)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Undo.RecordObject(renderer, "Change Renderer Materials");
                
                Material[] sharedMaterials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < sharedMaterials.Length; i++)
                {
                    Material mat = sharedMaterials[i];
                    if (mat == null) continue;

                    if (IsGltfMaterial(mat))
                    {
                        totalProcessed++;
                        
                        Material convertedMat = ConvertOrModifyMaterial(mat, cache);
                        if (convertedMat != null)
                        {
                            if (convertedMat != mat)
                            {
                                sharedMaterials[i] = convertedMat;
                                changed = true;
                            }
                            convertedCount++;
                        }
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = sharedMaterials;
                    EditorUtility.SetDirty(renderer);
                }
            }
        }

        private static bool IsGltfMaterial(Material mat)
        {
            if (mat.shader == null) return false;
            string shaderName = mat.shader.name;
            return shaderName.Contains("glTF") || shaderName.Contains("gltfast") || shaderName.Contains("Gltf");
        }

        private static Material ConvertOrModifyMaterial(Material srcMat, Dictionary<Material, Material> cache)
        {
            if (srcMat == null) return null;
            if (cache.ContainsKey(srcMat)) return cache[srcMat];

            Shader urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpShader == null)
            {
                Debug.LogError("URP Lit Shader ('Universal Render Pipeline/Lit') not found.");
                return null;
            }

            string srcPath = AssetDatabase.GetAssetPath(srcMat);
            bool isReadOnly = false;
            if (!string.IsNullOrEmpty(srcPath))
            {
                string ext = Path.GetExtension(srcPath).ToLower();
                isReadOnly = AssetDatabase.IsSubAsset(srcMat) || ext == ".glb" || ext == ".gltf" || ext == ".fbx";
            }
            else
            {
                isReadOnly = true;
            }

            Material targetMat;
            string targetPath = "";

            if (isReadOnly)
            {
                // Put new materials in a subfolder named 'Materials' relative to the original source model path
                string targetDir = "Assets/Materials";
                if (!string.IsNullOrEmpty(srcPath) && srcPath.StartsWith("Assets"))
                {
                    targetDir = Path.Combine(Path.GetDirectoryName(srcPath), "Materials").Replace("\\", "/");
                }

                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                    AssetDatabase.Refresh();
                }

                string targetName = srcMat.name + "_URP.mat";
                targetPath = Path.Combine(targetDir, targetName).Replace("\\", "/");
                targetPath = AssetDatabase.GenerateUniqueAssetPath(targetPath);

                targetMat = new Material(urpShader);
                targetMat.name = srcMat.name + "_URP";
                Undo.RegisterCreatedObjectUndo(targetMat, "Create Converted Material");
            }
            else
            {
                targetMat = srcMat;
                Undo.RecordObject(targetMat, "Convert Material to URP");
                targetMat.shader = urpShader;
            }

            // --- Read source properties (supporting both glTFast specific names and standard names) ---
            
            // 1. Base Color
            Color baseColor = Color.white;
            if (srcMat.HasProperty("baseColorFactor"))
                baseColor = srcMat.GetColor("baseColorFactor");
            else if (srcMat.HasProperty("_BaseColor"))
                baseColor = srcMat.GetColor("_BaseColor");
            else if (srcMat.HasProperty("_Color"))
                baseColor = srcMat.GetColor("_Color");

            // 2. Base Color Map
            Texture baseMap = null;
            if (srcMat.HasProperty("baseColorTexture"))
                baseMap = srcMat.GetTexture("baseColorTexture");
            else if (srcMat.HasProperty("_BaseColorMap"))
                baseMap = srcMat.GetTexture("_BaseColorMap");
            else if (srcMat.HasProperty("_MainTex"))
                baseMap = srcMat.GetTexture("_MainTex");

            // 3. Normal Map
            Texture normalMap = null;
            if (srcMat.HasProperty("normalTexture"))
                normalMap = srcMat.GetTexture("normalTexture");
            else if (srcMat.HasProperty("_NormalMap"))
                normalMap = srcMat.GetTexture("_NormalMap");
            else if (srcMat.HasProperty("_BumpMap"))
                normalMap = srcMat.GetTexture("_BumpMap");

            // 4. Normal Scale
            float normalScale = 1.0f;
            if (srcMat.HasProperty("normalTexture_scale"))
                normalScale = srcMat.GetFloat("normalTexture_scale");
            else if (srcMat.HasProperty("_NormalScale"))
                normalScale = srcMat.GetFloat("_NormalScale");
            else if (srcMat.HasProperty("_BumpScale"))
                normalScale = srcMat.GetFloat("_BumpScale");

            // 5. Emission Color
            Color emissionColor = Color.black;
            if (srcMat.HasProperty("emissiveFactor"))
                emissionColor = srcMat.GetColor("emissiveFactor");
            else if (srcMat.HasProperty("_EmissionColor"))
                emissionColor = srcMat.GetColor("_EmissionColor");

            // 6. Emission Map
            Texture emissionMap = null;
            if (srcMat.HasProperty("emissiveTexture"))
                emissionMap = srcMat.GetTexture("emissiveTexture");
            else if (srcMat.HasProperty("_EmissionMap"))
                emissionMap = srcMat.GetTexture("_EmissionMap");

            // 7. Occlusion Map
            Texture occlusionMap = null;
            if (srcMat.HasProperty("occlusionTexture"))
                occlusionMap = srcMat.GetTexture("occlusionTexture");
            else if (srcMat.HasProperty("_OcclusionMap"))
                occlusionMap = srcMat.GetTexture("_OcclusionMap");

            // 8. Occlusion Strength
            float occlusionStrength = 1.0f;
            if (srcMat.HasProperty("occlusionTexture_strength"))
                occlusionStrength = srcMat.GetFloat("occlusionTexture_strength");
            else if (srcMat.HasProperty("_OcclusionStrength"))
                occlusionStrength = srcMat.GetFloat("_OcclusionStrength");

            // 9. Metallic-Roughness Map
            Texture mrMap = null;
            if (srcMat.HasProperty("metallicRoughnessTexture"))
                mrMap = srcMat.GetTexture("metallicRoughnessTexture");
            else if (srcMat.HasProperty("_MetallicRoughnessMap"))
                mrMap = srcMat.GetTexture("_MetallicRoughnessMap");

            // 10. Metallic Factor
            float metallic = 0.0f;
            if (srcMat.HasProperty("metallicFactor"))
                metallic = srcMat.GetFloat("metallicFactor");
            else if (srcMat.HasProperty("_Metallic"))
                metallic = srcMat.GetFloat("_Metallic");

            // 11. Roughness Factor
            float roughness = 0.5f;
            if (srcMat.HasProperty("roughnessFactor"))
                roughness = srcMat.GetFloat("roughnessFactor");
            else if (srcMat.HasProperty("_Roughness"))
                roughness = srcMat.GetFloat("_Roughness");

            // 12. Cutoff & Alpha Mode
            float alphaCutoff = 0.5f;
            if (srcMat.HasProperty("alphaCutoff"))
                alphaCutoff = srcMat.GetFloat("alphaCutoff");
            else if (srcMat.HasProperty("_Cutoff"))
                alphaCutoff = srcMat.GetFloat("_Cutoff");

            float alphaMode = 0.0f;
            if (srcMat.HasProperty("alphaMode"))
                alphaMode = srcMat.GetFloat("alphaMode");
            else if (srcMat.HasProperty("_AlphaMode"))
                alphaMode = srcMat.GetFloat("_AlphaMode");
            else if (srcMat.renderQueue >= 3000)
                alphaMode = 2.0f; // Fallback to transparent based on queue
            else if (srcMat.renderQueue >= 2440 && srcMat.renderQueue <= 2500)
                alphaMode = 1.0f; // Fallback to cutout based on queue

            // 13. Double Sided
            bool doubleSided = false;
            if (srcMat.HasProperty("doubleSided"))
                doubleSided = srcMat.GetFloat("doubleSided") == 1.0f;
            else if (srcMat.HasProperty("_DoubleSided"))
                doubleSided = srcMat.GetFloat("_DoubleSided") == 1.0f;

            // --- Apply properties to URP Material ---
            
            targetMat.SetColor("_BaseColor", baseColor);
            targetMat.SetTexture("_BaseMap", baseMap);

            if (normalMap != null)
            {
                targetMat.SetTexture("_BumpMap", normalMap);
                targetMat.SetFloat("_BumpScale", normalScale);
                targetMat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                targetMat.DisableKeyword("_NORMALMAP");
            }

            bool hasEmission = emissionColor.r > 0 || emissionColor.g > 0 || emissionColor.b > 0 || emissionMap != null;
            if (hasEmission)
            {
                targetMat.SetColor("_EmissionColor", emissionColor);
                targetMat.SetTexture("_EmissionMap", emissionMap);
                targetMat.EnableKeyword("_EMISSION");
                targetMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                targetMat.DisableKeyword("_EMISSION");
            }

            if (occlusionMap != null)
            {
                targetMat.SetTexture("_OcclusionMap", occlusionMap);
                targetMat.SetFloat("_OcclusionStrength", occlusionStrength);
            }

            if (mrMap != null)
            {
                Texture2D convertedGlossMap = ConvertGltfMRToUrpMetallicGloss(mrMap as Texture2D);
                if (convertedGlossMap != null)
                {
                    targetMat.SetTexture("_MetallicGlossMap", convertedGlossMap);
                    targetMat.SetFloat("_Metallic", 1.0f);
                    targetMat.SetFloat("_Smoothness", 1.0f);
                    targetMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
            else
            {
                targetMat.SetTexture("_MetallicGlossMap", null);
                targetMat.SetFloat("_Metallic", metallic);
                targetMat.SetFloat("_Smoothness", 1.0f - roughness);
                targetMat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }

            // Configure URP Surface and Blending (Opaque, Cutout, or Transparent)
            SetupUrpMaterialTransparency(targetMat, alphaMode, alphaCutoff);

            if (doubleSided)
            {
                targetMat.SetFloat("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                targetMat.SetInt("_DoubleSidedEnable", 1);
                targetMat.EnableKeyword("_DOUBLE_SIDED_ON");
            }
            else
            {
                targetMat.SetFloat("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
                targetMat.SetInt("_DoubleSidedEnable", 0);
                targetMat.DisableKeyword("_DOUBLE_SIDED_ON");
            }

            if (isReadOnly)
            {
                AssetDatabase.CreateAsset(targetMat, targetPath);
            }
            else
            {
                EditorUtility.SetDirty(targetMat);
            }

            cache[srcMat] = targetMat;
            return targetMat;
        }

        private static void SetupUrpMaterialTransparency(Material mat, float alphaMode, float alphaCutoff)
        {
            if (alphaMode == 1.0f) // Cutout (Masked)
            {
                mat.SetFloat("_Surface", 0.0f);
                mat.SetFloat("_Blend", 0.0f);
                mat.SetFloat("_AlphaClip", 1.0f);
                mat.SetFloat("_Cutoff", alphaCutoff);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                mat.SetInt("_ZWrite", 1);
                
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else if (alphaMode == 2.0f) // Transparent (Blend)
            {
                mat.SetFloat("_Surface", 1.0f);
                mat.SetFloat("_Blend", 0.0f);
                mat.SetFloat("_AlphaClip", 0.0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else // Opaque
            {
                mat.SetFloat("_Surface", 0.0f);
                mat.SetFloat("_Blend", 0.0f);
                mat.SetFloat("_AlphaClip", 0.0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                mat.SetInt("_ZWrite", 1);
                
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = -1;
            }
        }

        private static Texture2D ConvertGltfMRToUrpMetallicGloss(Texture2D srcTex)
        {
            if (srcTex == null) return null;

            string srcPath = AssetDatabase.GetAssetPath(srcTex);
            
            // Determine where to save the converted texture
            string targetPath = "";
            if (!string.IsNullOrEmpty(srcPath) && srcPath.StartsWith("Assets"))
            {
                // Put textures in the 'Materials' subfolder alongside the materials
                string dir = Path.Combine(Path.GetDirectoryName(srcPath), "Materials").Replace("\\", "/");
                string ext = Path.GetExtension(srcPath).ToLower();
                
                if (ext == ".glb" || ext == ".gltf" || ext == ".fbx")
                {
                    string targetName = srcTex.name + "_URP_MetallicGloss.png";
                    targetPath = Path.Combine(dir, targetName).Replace("\\", "/");
                }
                else
                {
                    string fileBase = Path.GetFileNameWithoutExtension(srcPath);
                    if (string.IsNullOrEmpty(ext)) ext = ".png";
                    targetPath = Path.Combine(dir, fileBase + "_URP_MetallicGloss" + ext).Replace("\\", "/");
                }
            }
            else
            {
                // Fallback directory
                string targetDir = "Assets/Materials";
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                    AssetDatabase.Refresh();
                }
                targetPath = Path.Combine(targetDir, srcTex.name + "_URP_MetallicGloss.png").Replace("\\", "/");
            }

            // Create directories if they do not exist
            string folder = Path.GetDirectoryName(targetPath);
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }

            targetPath = AssetDatabase.GenerateUniqueAssetPath(targetPath);

            // Create a readable copy using RenderTexture
            RenderTexture tempRT = RenderTexture.GetTemporary(
                srcTex.width,
                srcTex.height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);

            Graphics.Blit(srcTex, tempRT);

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture.active = tempRT;

            Texture2D readableTex = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, true, true);
            readableTex.ReadPixels(new Rect(0, 0, tempRT.width, tempRT.height), 0, 0);
            readableTex.Apply();

            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(tempRT);

            // Create target converted texture and copy/re-channel pixels
            Texture2D targetTex = new Texture2D(readableTex.width, readableTex.height, TextureFormat.RGBA32, true, true);
            Color[] srcPixels = readableTex.GetPixels();
            Color[] dstPixels = new Color[srcPixels.Length];

            for (int i = 0; i < srcPixels.Length; i++)
            {
                Color c = srcPixels[i];
                float metallic = c.b;
                float roughness = c.g;
                float smoothness = 1.0f - roughness;

                dstPixels[i] = new Color(metallic, 0, 0, smoothness);
            }

            targetTex.SetPixels(dstPixels);
            targetTex.Apply();

            // Encode and save file
            byte[] bytes;
            if (targetPath.ToLower().EndsWith(".jpg") || targetPath.ToLower().EndsWith(".jpeg"))
                bytes = targetTex.EncodeToJPG();
            else
                bytes = targetTex.EncodeToPNG();

            File.WriteAllBytes(targetPath, bytes);

            // Clean up temporary textures from memory immediately
            DestroyImmediate(readableTex);
            DestroyImmediate(targetTex);

            AssetDatabase.ImportAsset(targetPath);

            // Set URP texture import properties (Linear / sRGB = false)
            TextureImporter targetImporter = AssetImporter.GetAtPath(targetPath) as TextureImporter;
            if (targetImporter != null)
            {
                targetImporter.sRGBTexture = false;
                targetImporter.textureType = TextureImporterType.Default;
                targetImporter.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(targetPath);
        }
    }
}
