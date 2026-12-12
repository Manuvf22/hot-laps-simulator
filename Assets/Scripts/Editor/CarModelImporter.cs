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
        // Fase 9i: BMW M3 E30 Sport Evolution (preparado en 3ds Max con las mismas reglas de R8)
        public const string E30ModelPath = "Assets/Models/E30/E30.fbx";
        private const string E30MaterialFolder = "Assets/Models/E30/Materials";

        // El FBX deja las luces en blanco: se tiñen para que se distingan.
        // La óptica trasera va en un rojo oscuro y brillante, distinto de la pintura (0,55; 0,03; 0,05).
        private static readonly Dictionary<string, Color> ColorOverrides = new Dictionary<string, Color>
        {
            { "MX5_LightAmber", new Color(1f, 0.55f, 0.05f) },
            { "MX5_LightRear", new Color(0.22f, 0f, 0.01f) }
        };

        // Ópticas que CarLights enciende por emisión
        private static readonly string[] EmissiveMaterials = { "MX5_LightRear", "MX5_LightClear", "E30_LightRear", "E30_LightClear" };

        [MenuItem("HotLaps/Preparar modelo MX-5")]
        public static void PrepareMenu()
        {
            GameObject model = LoadCarModel();
            Debug.Log(model != null ? $"Modelo listo: {ModelPath}" : $"No se encontró {ModelPath}");
        }

        /// <summary>Prepara el FBX y lo devuelve; null si no está (los builders usan entonces las primitivas).</summary>
        public static GameObject LoadCarModel() => Prepare(ModelPath, MaterialFolder);

        /// <summary>El modelo del E30, o null si todavía no está (el E30 usa entonces el del MX-5).</summary>
        public static GameObject LoadE30Model() => Prepare(E30ModelPath, E30MaterialFolder);

        [MenuItem("HotLaps/Preparar modelo E30")]
        public static void PrepareE30Menu()
        {
            GameObject model = LoadE30Model();
            Debug.Log(model != null ? $"Modelo listo: {E30ModelPath}" : $"No se encontró {E30ModelPath}");
        }

        private static GameObject Prepare(string modelPath, string materialFolder)
        {
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) return null;

            bool changed = false;
            if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
            if (importer.globalScale != 1f) { importer.globalScale = 1f; changed = true; }
            if (!importer.useFileScale) { importer.useFileScale = true; changed = true; }
            if (importer.addCollider) { importer.addCollider = false; changed = true; }
            if (!importer.isReadable) { importer.isReadable = true; changed = true; }   // D14: se separa la palanca al jugar

            if (!AssetDatabase.IsValidFolder(materialFolder))
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(materialFolder).Replace('\\', '/'), "Materials");
            Dictionary<string, Material> remaps = importer.GetExternalObjectMap()
                .Where(kv => kv.Value is Material)
                .ToDictionary(kv => kv.Key.name, kv => (Material)kv.Value);

            // Materiales embebidos que todavía no tienen su .mat URP
            foreach (Material source in AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>())
            {
                if (remaps.ContainsKey(source.name)) continue;
                Material urp = GetOrCreateUrpMaterial(source, materialFolder);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), urp);
                changed = true;
            }

            ApplyLightOverrides(materialFolder);
            ApplyLooks(materialFolder);
            if (changed) importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        }

        /// <summary>Color y emisión de las ópticas; se aplica también a los .mat ya creados.</summary>
        private static void ApplyLightOverrides(string materialFolder)
        {
            foreach (KeyValuePair<string, Color> kv in ColorOverrides)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{materialFolder}/{kv.Key}.mat");
                if (mat == null) continue;
                mat.SetColor("_BaseColor", kv.Value);
                if (kv.Key.EndsWith("_LightRear")) mat.SetFloat("_Smoothness", 0.95f);
                EditorUtility.SetDirty(mat);
            }
            foreach (string name in EmissiveMaterials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{materialFolder}/{name}.mat");
                if (mat == null) continue;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Aspecto de cada material (bloque E); idempotente, también sobre los .mat ya creados.</summary>
        private static void ApplyLooks(string materialFolder)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { materialFolder }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null) continue;
                string name = mat.name;

                // E30: la tela y el plástico vienen casi negros (albedo ≈ 0,04 lineal) y el "Base" en negro puro
                if (name.Contains("InteriorA_Material"))
                {
                    mat.SetColor("_BaseColor", new Color(1.55f, 1.55f, 1.55f));
                    mat.SetTexture("_EmissionMap",
                        AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/E30/Textures/E30_Dash_Emission.png"));
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else if (name.Contains("Base_Material")) mat.SetColor("_BaseColor", new Color(0.13f, 0.13f, 0.135f));
                else if (name == "MX5_InteriorDark") mat.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.14f));
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Pasa el material físico de 3ds Max a URP Lit: color base, metal, suavidad = 1 − rugosidad, transparencia.</summary>
        private static Material GetOrCreateUrpMaterial(Material source, string materialFolder)
        {
            string path = $"{materialFolder}/{source.name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            // Modelo con texturas (E30, exportado desde Blender): Unity ya lo importó como URP Lit con sus mapas; se copia tal cual
            if (source.shader != null && source.shader.name.StartsWith("Universal Render Pipeline"))
            {
                var copy = new Material(source) { name = source.name };
                if (source.name.Contains("Window") || source.name.Contains("glass") || source.name.Contains("TailGlass"))
                    MakeTransparent(copy, source.name.Contains("Window") ? 0.18f : 0.75f);
                // El original deja la pintura en negro (el juego de origen la tiñe en ejecución): blanco alpino del Evo
                if (source.name.Contains("Paint_Material")) copy.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.90f));
                // Tela y plástico del interior: con el brillo del glTF el mapa de normales se ve granulado en el cockpit
                if (source.name.Contains("InteriorA_Material")) copy.SetFloat("_Smoothness", 0.15f);
                // Capa emisiva de las ópticas: invisible apagada (alfa 0, premultiplicado), solo suma la emisión de CarLights
                if (source.name == "E30_LightClear" || source.name == "E30_LightRear")
                {
                    MakeTransparent(copy, 0f);
                    copy.SetFloat("_Blend", 1f);   // Premultiply: el albedo se multiplica por alfa, la emisión no
                    copy.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    copy.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    copy.SetFloat("_Smoothness", 0f);
                }
                AssetDatabase.CreateAsset(copy, path);
                return copy;
            }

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

        /// <summary>Vidrio: transparencia alfa con la opacidad dada (0 a 1).</summary>
        private static void MakeTransparent(Material mat, float alpha)
        {
            Color c = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            c.a = alpha;
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
