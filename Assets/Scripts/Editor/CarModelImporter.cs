using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HotLaps.EditorTools
{
    /// <summary>
    /// HotLaps/Preparar modelo MX-5: ajusta la importación del FBX de R8 (escala 1, sin animación)
    /// y reemplaza sus materiales por materiales URP Lit en Assets/Models/MX5/Materials.
    /// Se puede correr varias veces: los .mat que ya existen no se pisan.
    /// </summary>
    public static class CarModelImporter
    {
        public const string ModelPath = "Assets/Models/MX5/MX5_NA.fbx";
        private const string MaterialFolder = "Assets/Models/MX5/Materials";

        // El FBX deja las luces en blanco: se tiñen para que se distingan.
        // La óptica trasera va en un rojo oscuro y brillante, distinto de la pintura (0,55; 0,03; 0,05).
        private static readonly Dictionary<string, Color> ColorOverrides = new Dictionary<string, Color>
        {
            { "MX5_LightAmber", new Color(1f, 0.55f, 0.05f) },
            { "MX5_LightRear", new Color(0.22f, 0f, 0.01f) }
        };

        // Ópticas que CarLights enciende por emisión
        private static readonly string[] EmissiveMaterials = { "MX5_LightRear", "MX5_LightClear" };

        [MenuItem("HotLaps/Preparar modelo MX-5")]
        public static void PrepareMenu()
        {
            GameObject model = LoadCarModel();
            Debug.Log(model != null ? $"Modelo listo: {ModelPath}" : $"No se encontró {ModelPath}");
        }

        /// <summary>Prepara el FBX y lo devuelve; null si no está (los builders usan entonces las primitivas).</summary>
        public static GameObject LoadCarModel()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) return null;

            bool changed = false;
            if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
            if (importer.globalScale != 1f) { importer.globalScale = 1f; changed = true; }
            if (!importer.useFileScale) { importer.useFileScale = true; changed = true; }
            if (importer.addCollider) { importer.addCollider = false; changed = true; }

            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Models/MX5", "Materials");
            Dictionary<string, Material> remaps = importer.GetExternalObjectMap()
                .Where(kv => kv.Value is Material)
                .ToDictionary(kv => kv.Key.name, kv => (Material)kv.Value);

            // Materiales embebidos que todavía no tienen su .mat URP
            foreach (Material source in AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Material>())
            {
                if (remaps.ContainsKey(source.name)) continue;
                Material urp = GetOrCreateUrpMaterial(source);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), urp);
                changed = true;
            }

            ApplyLightOverrides();
            if (changed) importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        }

        /// <summary>Color y emisión de las ópticas; se aplica también a los .mat ya creados.</summary>
        private static void ApplyLightOverrides()
        {
            foreach (KeyValuePair<string, Color> kv in ColorOverrides)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{kv.Key}.mat");
                if (mat == null) continue;
                mat.SetColor("_BaseColor", kv.Value);
                if (kv.Key == "MX5_LightRear") mat.SetFloat("_Smoothness", 0.95f);
                EditorUtility.SetDirty(mat);
            }
            foreach (string name in EmissiveMaterials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");
                if (mat == null) continue;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Pasa el material físico de 3ds Max a URP Lit: color base, metal, suavidad = 1 − rugosidad, transparencia.</summary>
        private static Material GetOrCreateUrpMaterial(Material source)
        {
            string path = $"{MaterialFolder}/{source.name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = source.name };
            Color baseColor = source.HasProperty("_BASE_COLOR") ? source.GetColor("_BASE_COLOR") : Color.gray;
            if (ColorOverrides.TryGetValue(source.name, out Color overrideColor)) baseColor = overrideColor;
            float roughness = source.HasProperty("_REFLECTIONS_ROUGHNESS") ? source.GetFloat("_REFLECTIONS_ROUGHNESS") : 0.5f;
            float metalness = source.HasProperty("_METALNESS") ? source.GetFloat("_METALNESS") : 0f;
            float transparency = source.HasProperty("_TRANSPARENCY") ? source.GetFloat("_TRANSPARENCY") : 0f;

            mat.SetFloat("_Metallic", metalness);
            mat.SetFloat("_Smoothness", 1f - roughness);
            if (transparency > 0f)
            {
                baseColor.a = 1f - transparency;
                mat.SetFloat("_Surface", 1f);   // Transparent
                mat.SetFloat("_Blend", 0f);     // Alpha
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            mat.SetColor("_BaseColor", baseColor);

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
