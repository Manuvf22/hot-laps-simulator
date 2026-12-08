using System;
using System.Collections.Generic;
using UnityEngine;

namespace HotLaps.Track
{
    public struct TrackMaterials
    {
        public Material Asphalt, CurbRed, CurbWhite, Dirt, Grass, Barrier, Line, SplitLine;
    }

    /// <summary>
    /// Arma la geometría del circuito a partir de la línea central (R5): asfalto, pianos en las curvas,
    /// trampas de tierra en horquilla y chicana, pasto alrededor, barreras exteriores y líneas de meta e intermedios.
    /// Cada superficie lleva su collider y su componente Surface. Lo usan el menú del editor y los tests.
    /// </summary>
    public static class TrackBuilder
    {
        public const float CurbWidth = 1.2f;            // m
        public const float CurbMinCurvature = 1f / 200f; // 1/m: hay piano donde el radio es menor que 200 m
        public const int CurbExtension = 8;             // puntos (≈ m) antes y después de la curva
        public const float StripeLength = 2f;           // m, franjas rojo/blanco
        public const float DirtWidth = 14f;             // m después del piano
        public const float BarrierOffset = 26f;         // m desde el centro, del lado exterior (izquierda en sentido horario)
        public const float BarrierHeight = 1.0f;        // m
        public const float BarrierClearance = 14f;      // m mínimos a cualquier punto de la línea central
        public const float GrassMargin = 250f;          // m alrededor del circuito

        public const float AsphaltY = 0f, CurbY = 0f, DirtY = -0.02f, GrassY = -0.03f, LineY = 0.015f;
        public const float GrassVisualY = -0.10f; // m: el pasto se dibuja más abajo que su collider para no pelear con la tierra

        /// <summary>Crea todo bajo root y devuelve las mallas generadas (el editor las guarda como assets).</summary>
        public static List<Mesh> Build(Transform root, TrackLayout layout, TrackPath path, TrackMaterials m)
        {
            var meshes = new List<Mesh>();
            float half = TrackLayout.Width * 0.5f;
            int n = path.Count;

            // Asfalto: cinta cerrada de 10 m.
            meshes.Add(AddSurface(root, "Asphalt", Strip(path, i => true, -half, half, AsphaltY), m.Asphalt, SurfaceType.Asphalt));

            // Pianos: donde |κ| > 1/200, extendidos unos metros; franjas alternadas cada 2 m.
            bool[] curve = Dilate(path, i => Mathf.Abs(path.Curvature(i)) > CurbMinCurvature, CurbExtension);
            Func<int, bool> red = i => curve[i] && Mathf.FloorToInt(i * path.Step / StripeLength) % 2 == 0;
            Func<int, bool> white = i => curve[i] && !red(i);
            meshes.Add(AddSurface(root, "CurbRedLeft", Strip(path, red, -half - CurbWidth, -half, CurbY), m.CurbRed, SurfaceType.Curb));
            meshes.Add(AddSurface(root, "CurbWhiteLeft", Strip(path, white, -half - CurbWidth, -half, CurbY), m.CurbWhite, SurfaceType.Curb));
            meshes.Add(AddSurface(root, "CurbRedRight", Strip(path, red, half, half + CurbWidth, CurbY), m.CurbRed, SurfaceType.Curb));
            meshes.Add(AddSurface(root, "CurbWhiteRight", Strip(path, white, half, half + CurbWidth, CurbY), m.CurbWhite, SurfaceType.Curb));

            // Trampas de tierra: horquilla (afuera = izquierda) y chicana (ambos lados).
            bool[] hairpin = Dilate(path, i => SegmentAt(layout, i * path.Step).Name == "Horquilla", 15);
            bool[] chicane = Dilate(path, i => SegmentAt(layout, i * path.Step).Name.StartsWith("Chicana"), 15);
            float d0 = half + CurbWidth, d1 = d0 + DirtWidth;
            meshes.Add(AddSurface(root, "DirtLeft", Strip(path, i => (hairpin[i] || chicane[i]) && Fits(path, i, -d1), -d1, -d0, DirtY),
                m.Dirt, SurfaceType.Dirt));
            meshes.Add(AddSurface(root, "DirtRight", Strip(path, i => chicane[i] && Fits(path, i, d1), d0, d1, DirtY),
                m.Dirt, SurfaceType.Dirt));

            // Pasto: un plano grande debajo de todo.
            meshes.Add(AddGrass(root, path, m.Grass));

            // Barreras exteriores, salvo donde el desplazamiento se pliega o queda cerca de otro tramo.
            bool[] wall = new bool[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = path.Point(i) + path.Right(i) * -BarrierOffset;
                wall[i] = Fits(path, i, -BarrierOffset) && ClearOfTrack(path, p, BarrierClearance);
            }
            meshes.Add(AddWall(root, "Barrier", path, i => wall[i] && wall[path.Wrap(i + 1)], -BarrierOffset, m.Barrier));

            // Líneas de meta e intermedios (sin collider).
            meshes.Add(AddLine(root, "FinishLine", path, TrackLayout.FinishDistance, 1.0f, m.Line));
            meshes.Add(AddLine(root, "Split1Line", path, TrackLayout.Split1Distance, 0.5f, m.SplitLine));
            meshes.Add(AddLine(root, "Split2Line", path, TrackLayout.Split2Distance, 0.5f, m.SplitLine));
            return meshes;
        }

        public static TrackSegment SegmentAt(TrackLayout layout, float s)
        {
            float acc = 0f;
            foreach (TrackSegment seg in layout.Segments)
            {
                acc += seg.ArcLength;
                if (s < acc) return seg;
            }
            return layout.Segments[layout.Segments.Count - 1];
        }

        /// <summary>
        /// Un desplazamiento lateral o es válido si la curva no se pliega: el radio local escala con
        /// 1 − o·κ (o positivo a la derecha, κ positiva a la derecha); se pide que quede por encima de 0,3.
        /// </summary>
        private static bool Fits(TrackPath path, int i, float offset) => 1f - offset * path.Curvature(i) > 0.3f;

        private static bool ClearOfTrack(TrackPath path, Vector3 p, float clearance)
        {
            float sq = clearance * clearance;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 d = path.Point(i) - p;
                if (d.x * d.x + d.z * d.z < sq) return false;
            }
            return true;
        }

        private static bool[] Dilate(TrackPath path, Func<int, bool> predicate, int extension)
        {
            int n = path.Count;
            var raw = new bool[n];
            for (int i = 0; i < n; i++) raw[i] = predicate(i);
            var result = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (!raw[i]) continue;
                for (int k = -extension; k <= extension; k++) result[path.Wrap(i + k)] = true;
            }
            return result;
        }

        /// <summary>Cinta horizontal entre los desplazamientos a y b (a &lt; b); un cuadrilátero por tramo i → i+1.</summary>
        private static Mesh Strip(TrackPath path, Func<int, bool> include, float a, float b, float y)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i < path.Count; i++)
            {
                if (!include(i)) continue;
                int j = path.Wrap(i + 1);
                int k = v.Count;
                Vector3 up = Vector3.up * y;
                v.Add(path.Point(i) + path.Right(i) * a + up);
                v.Add(path.Point(i) + path.Right(i) * b + up);
                v.Add(path.Point(j) + path.Right(j) * a + up);
                v.Add(path.Point(j) + path.Right(j) * b + up);
                float s0 = i * path.Step / 4f, s1 = (i + 1) * path.Step / 4f;
                uv.Add(new Vector2(0f, s0)); uv.Add(new Vector2(1f, s0)); uv.Add(new Vector2(0f, s1)); uv.Add(new Vector2(1f, s1));
                // Horario visto desde arriba: izq0 → izq1 → der1, izq0 → der1 → der0.
                t.Add(k); t.Add(k + 2); t.Add(k + 3);
                t.Add(k); t.Add(k + 3); t.Add(k + 1);
            }
            return MakeMesh(v, uv, t);
        }

        private static Mesh MakeMesh(List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh AddSurface(Transform root, string name, Mesh mesh, Material material, SurfaceType type)
        {
            mesh.name = name;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<Surface>().Type = type;
            return mesh;
        }

        private static Mesh AddGrass(Transform root, TrackPath path, Material material)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < path.Count; i++)
            {
                min = Vector3.Min(min, path.Point(i));
                max = Vector3.Max(max, path.Point(i));
            }
            min -= Vector3.one * GrassMargin;
            max += Vector3.one * GrassMargin;
            var v = new List<Vector3>
            {
                new Vector3(min.x, GrassVisualY, min.z), new Vector3(max.x, GrassVisualY, min.z),
                new Vector3(min.x, GrassVisualY, max.z), new Vector3(max.x, GrassVisualY, max.z)
            };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            var t = new List<int> { 0, 2, 3, 0, 3, 1 };
            Mesh mesh = MakeMesh(v, uv, t);
            mesh.name = "Grass";
            var go = new GameObject("Grass");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            // Caja de 1 m de espesor con la cara de arriba en GrassY (un plano de dos triángulos enormes es inestable en PhysX).
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3((min.x + max.x) * 0.5f, GrassY - 0.5f, (min.z + max.z) * 0.5f);
            box.size = new Vector3(max.x - min.x, 1f, max.z - min.z);
            go.AddComponent<Surface>().Type = SurfaceType.Grass;
            return mesh;
        }

        /// <summary>Pared vertical de doble cara sobre el desplazamiento dado.</summary>
        private static Mesh AddWall(Transform root, string name, TrackPath path, Func<int, bool> include, float offset, Material material)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i < path.Count; i++)
            {
                if (!include(i)) continue;
                int j = path.Wrap(i + 1);
                Vector3 a = path.Point(i) + path.Right(i) * offset;
                Vector3 b = path.Point(j) + path.Right(j) * offset;
                Vector3 h = Vector3.up * BarrierHeight;
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(a + h); v.Add(b + h);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                t.Add(k); t.Add(k + 2); t.Add(k + 3); t.Add(k); t.Add(k + 3); t.Add(k + 1);
                t.Add(k); t.Add(k + 3); t.Add(k + 2); t.Add(k); t.Add(k + 1); t.Add(k + 3);
            }
            Mesh mesh = MakeMesh(v, uv, t);
            mesh.name = name;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return mesh;
        }

        private static Mesh AddLine(Transform root, string name, TrackPath path, float s, float length, Material material)
        {
            float half = TrackLayout.Width * 0.5f;
            Vector3 c = path.PositionAt(s), f = path.ForwardAt(s);
            Vector3 r = Vector3.Cross(Vector3.up, f);
            Vector3 up = Vector3.up * LineY;
            var v = new List<Vector3>
            {
                c - r * half + up, c + r * half + up, c - r * half + f * length + up, c + r * half + f * length + up
            };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            var t = new List<int> { 0, 2, 3, 0, 3, 1 };
            Mesh mesh = MakeMesh(v, uv, t);
            mesh.name = name;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return mesh;
        }
    }
}
