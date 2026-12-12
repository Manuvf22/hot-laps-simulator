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
    /// trampas de tierra donde lo pide la definición, pasto alrededor, barreras y líneas de meta e intermedios.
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

        public const float GrassStripMax = 40f;          // m a cada lado del centro (circuitos con altura)
        public const float TerrainCell = 10f;            // m entre vértices del terreno base
        public const float TerrainDrop = 0.5f;           // m que el terreno base queda por debajo de la pista
        public const float TerrainClampRadius = 45f;     // m: más cerca que esto, el terreno no supera a la pista

        /// <summary>Circuito propio desde su trazado (lo usan los tests de siempre).</summary>
        public static List<Mesh> Build(Transform root, TrackLayout layout, TrackPath path, TrackMaterials m)
            => Build(root, TrackCatalog.FromLayout(layout), path, m);

        /// <summary>Crea todo bajo root y devuelve las mallas generadas (el editor las guarda como assets).</summary>
        public static List<Mesh> Build(Transform root, TrackDefinition def, TrackPath path, TrackMaterials m, bool baseTerrain = true)
        {
            var meshes = new List<Mesh>();
            float half = def.Width * 0.5f;
            int n = path.Count;

            // Asfalto: cinta cerrada del ancho del circuito.
            meshes.Add(AddSurface(root, "Asphalt", Strip(path, i => true, -half, half, AsphaltY), m.Asphalt, SurfaceType.Asphalt));

            // Pianos: donde |κ| > 1/200, extendidos unos metros; franjas alternadas cada 2 m.
            bool[] curve = Dilate(path, i => Mathf.Abs(path.Curvature(i)) > CurbMinCurvature, CurbExtension);
            Func<int, bool> red = i => curve[i] && Mathf.FloorToInt(i * path.Step / StripeLength) % 2 == 0;
            Func<int, bool> white = i => curve[i] && !red(i);
            meshes.Add(AddSurface(root, "CurbRedLeft", Strip(path, red, -half - CurbWidth, -half, CurbY), m.CurbRed, SurfaceType.Curb));
            meshes.Add(AddSurface(root, "CurbWhiteLeft", Strip(path, white, -half - CurbWidth, -half, CurbY), m.CurbWhite, SurfaceType.Curb));
            meshes.Add(AddSurface(root, "CurbRedRight", Strip(path, red, half, half + CurbWidth, CurbY), m.CurbRed, SurfaceType.Curb));
            meshes.Add(AddSurface(root, "CurbWhiteRight", Strip(path, white, half, half + CurbWidth, CurbY), m.CurbWhite, SurfaceType.Curb));

            // Trampas de tierra: las zonas de la definición, extendidas 15 m.
            bool[] dirtLeft = Dilate(path, i => def.IsDirt(i * path.Step, true), 15);
            bool[] dirtRight = Dilate(path, i => def.IsDirt(i * path.Step, false), 15);
            float d0 = half + CurbWidth, d1 = d0 + DirtWidth;
            meshes.Add(AddSurface(root, "DirtLeft", Strip(path, i => dirtLeft[i] && Fits(path, i, -d1), -d1, -d0, DirtY),
                m.Dirt, SurfaceType.Dirt));
            meshes.Add(AddSurface(root, "DirtRight", Strip(path, i => dirtRight[i] && Fits(path, i, d1), d0, d1, DirtY),
                m.Dirt, SurfaceType.Dirt));

            // Pasto: plano en y = 0 o, si el circuito tiene altura, franjas que la siguen más un terreno base.
            float[] grassLeft = null, grassRight = null;
            if (def.FollowsTerrain)
            {
                grassLeft = FreeWidth(path, -1f);
                grassRight = FreeWidth(path, 1f);
                meshes.AddRange(AddGrassStrips(root, path, grassLeft, grassRight, m.Grass));
                if (baseTerrain) meshes.Add(AddTerrain(root, path, m.Grass));
            }
            else meshes.Add(AddGrass(root, path, m.Grass));

            // Barreras, salvo donde el desplazamiento se pliega, queda cerca de otro tramo o fuera del pasto.
            if (def.BarrierLeft) meshes.Add(AddBarrier(root, "Barrier", path, -BarrierOffset, grassLeft, m.Barrier));
            if (def.BarrierRight) meshes.Add(AddBarrier(root, def.BarrierLeft ? "BarrierRight" : "Barrier", path, BarrierOffset, grassRight, m.Barrier));

            // Líneas de meta e intermedios (sin collider).
            meshes.Add(AddLine(root, "FinishLine", path, def.FinishDistance, 1.0f, def.Width, m.Line));
            meshes.Add(AddLine(root, "Split1Line", path, def.Split1Distance, 0.5f, def.Width, m.SplitLine));
            meshes.Add(AddLine(root, "Split2Line", path, def.Split2Distance, 0.5f, def.Width, m.SplitLine));
            return meshes;
        }

        private static Mesh AddBarrier(Transform root, string name, TrackPath path, float offset, float[] free, Material material)
        {
            int n = path.Count;
            bool[] wall = new bool[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = path.At(i, offset);
                wall[i] = Fits(path, i, offset) && ClearOfTrack(path, p, BarrierClearance)
                          && (free == null || free[i] >= Mathf.Abs(offset));
            }
            return AddWall(root, name, path, i => wall[i] && wall[path.Wrap(i + 1)], offset, material);
        }

        /// <summary>
        /// Ancho libre de cada punto hacia un lado (signo −1 izquierda, +1 derecha): la mitad de la distancia en planta
        /// al tramo de pista más cercano de ese lado (separado más de 60 m por la pista), con tope GrassStripMax.
        /// Así las franjas de pasto de dos tramos vecinos a distinta altura no se pisan.
        /// </summary>
        public static float[] FreeWidth(TrackPath path, float side)
        {
            int n = path.Count;
            var result = new float[n];
            int skip = Mathf.CeilToInt(60f / path.Step);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = path.Point(i), r = path.Right(i) * side;
                float best = 2f * GrassStripMax;
                for (int j = 0; j < n; j += 2)
                {
                    int gap = Mathf.Abs(i - j);
                    if (Mathf.Min(gap, n - gap) < skip) continue;
                    Vector3 d = path.Point(j) - p;
                    d.y = 0f;
                    if (Vector3.Dot(d, r) <= 0f) continue;
                    best = Mathf.Min(best, d.magnitude);
                }
                float w = Mathf.Min(GrassStripMax, best * 0.5f - 1f);
                // Tampoco más allá de donde la franja se pliega sobre sí misma en una curva cerrada.
                while (w > 0f && !Fits(path, i, side * w)) w -= 1f;
                result[i] = Mathf.Max(0f, w);
            }
            return result;
        }

        private static List<Mesh> AddGrassStrips(Transform root, TrackPath path, float[] left, float[] right, Material material)
        {
            // Malla visual un poco más abajo y malla de colisión en GrassY, como el plano del circuito propio.
            Mesh visual = VariableStrip(path, left, right, GrassVisualY);
            visual.name = "Grass";
            Mesh collision = VariableStrip(path, left, right, GrassY);
            collision.name = "GrassCollider";
            var go = new GameObject("Grass");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = visual;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<MeshCollider>().sharedMesh = collision;
            go.AddComponent<Surface>().Type = SurfaceType.Grass;
            return new List<Mesh> { visual, collision };
        }

        /// <summary>Cinta de −left[i] a +right[i]; UV en metros del mundo (x, z) para que el pasto no se estire.</summary>
        private static Mesh VariableStrip(TrackPath path, float[] left, float[] right, float y)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            // Con peralte la sección tiene quiebres en ±BankEdge: sin ellos el pasto atravesaría el asfalto
            int cols = path.Banked ? 4 : 2;
            for (int i = 0; i < path.Count; i++)
            {
                int j = path.Wrap(i + 1);
                int k = v.Count;
                Vector3 up = Vector3.up * y;
                foreach (int p in new[] { i, j })
                {
                    float a = -left[p], b = right[p];
                    v.Add(path.At(p, a) + up);
                    if (cols == 4)
                    {
                        v.Add(path.At(p, Mathf.Max(a, -path.BankEdge)) + up);
                        v.Add(path.At(p, Mathf.Min(b, path.BankEdge)) + up);
                    }
                    v.Add(path.At(p, b) + up);
                }
                for (int q = k; q < v.Count; q++) uv.Add(new Vector2(v[q].x / 10f, v[q].z / 10f));
                for (int c = 0; c + 1 < cols; c++)
                {
                    int q = k + c, r = k + cols + c;   // q en el punto i, r en el i + 1
                    t.Add(q); t.Add(r); t.Add(r + 1);
                    t.Add(q); t.Add(r + 1); t.Add(q + 1);
                }
            }
            return MakeMesh(v, uv, t);
        }

        /// <summary>
        /// Terreno base: grilla cada 10 m que cubre el circuito con margen. La altura de cada vértice es un promedio
        /// de la línea central pesado por 1/(d² + 25 m²) (interpolación por distancia inversa), sin pasar la altura más baja
        /// de la pista a menos de 45 m, menos 0,5 m para quedar debajo de la pista y del pasto. Tiene collider de pasto por si el auto se va lejos.
        /// </summary>
        private static Mesh AddTerrain(Transform root, TrackPath path, Material material)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < path.Count; i++)
            {
                min = Vector3.Min(min, path.Point(i));
                max = Vector3.Max(max, path.Point(i));
            }
            min -= Vector3.one * GrassMargin;
            max += Vector3.one * GrassMargin;
            int nx = Mathf.CeilToInt((max.x - min.x) / TerrainCell) + 1;
            int nz = Mathf.CeilToInt((max.z - min.z) / TerrainCell) + 1;
            var samples = new List<Vector3>();
            for (int i = 0; i < path.Count; i += 5) samples.Add(path.Point(i));

            var v = new List<Vector3>(nx * nz);
            var uv = new List<Vector2>(nx * nz);
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = min.x + ix * TerrainCell, z = min.z + iz * TerrainCell;
                    double sw = 0, sh = 0;
                    float nearMin = float.MaxValue;
                    foreach (Vector3 s in samples)
                    {
                        float dx = s.x - x, dz = s.z - z;
                        float d2 = dx * dx + dz * dz;
                        double w = 1.0 / (d2 + 25.0);
                        sw += w;
                        sh += w * s.y;
                        if (d2 < TerrainClampRadius * TerrainClampRadius) nearMin = Mathf.Min(nearMin, s.y);
                    }
                    // El promedio sube en los pozos de la pista (abajo del Corkscrew, T3): cerca de la pista el terreno
                    // queda por debajo del punto más bajo de la pista en ese radio, así nunca asoma sobre el asfalto.
                    float h = Mathf.Min((float)(sh / sw), nearMin) - TerrainDrop;
                    v.Add(new Vector3(x, h, z));
                    uv.Add(new Vector2(x / 10f, z / 10f));
                }
            }
            var t = new List<int>();
            for (int iz = 0; iz < nz - 1; iz++)
            {
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int a = iz * nx + ix, b = a + 1, c = a + nx, d = c + 1;
                    t.Add(a); t.Add(c); t.Add(d);
                    t.Add(a); t.Add(d); t.Add(b);
                }
            }
            Mesh mesh = MakeMesh(v, uv, t);
            mesh.name = "Terrain";
            var go = new GameObject("Terrain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<Surface>().Type = SurfaceType.Grass;
            return mesh;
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
                v.Add(path.At(i, a) + up);
                v.Add(path.At(i, b) + up);
                v.Add(path.At(j, a) + up);
                v.Add(path.At(j, b) + up);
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
                Vector3 a = path.At(i, offset);
                Vector3 b = path.At(j, offset);
                Vector3 h = Vector3.up * BarrierHeight;
                // u = distancia recorrida / 4 m: la textura de franjas se repite cada 4 m.
                float u0 = i * path.Step / 4f, u1 = u0 + path.Step / 4f;
                // Cada cara con sus propios vértices: si las dos caras los compartieran, las normales se anularían
                // y el muro se vería negro.
                for (int side = 0; side < 2; side++)
                {
                    int k = v.Count;
                    v.Add(a); v.Add(b); v.Add(a + h); v.Add(b + h);
                    uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u0, 1)); uv.Add(new Vector2(u1, 1));
                    if (side == 0) { t.Add(k); t.Add(k + 2); t.Add(k + 3); t.Add(k); t.Add(k + 3); t.Add(k + 1); }
                    else { t.Add(k); t.Add(k + 3); t.Add(k + 2); t.Add(k); t.Add(k + 1); t.Add(k + 3); }
                }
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

        private static Mesh AddLine(Transform root, string name, TrackPath path, float s, float length, float width, Material material)
        {
            float half = width * 0.5f;
            Vector3 c = path.PositionAt(s), f = path.ForwardAt(s);
            Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
            Vector3 up = Vector3.up * LineY;
            var v = new List<Vector3>
            {
                c - r * half + up + Vector3.up * path.LateralHeightAt(s, -half),
                c + r * half + up + Vector3.up * path.LateralHeightAt(s, half),
                c - r * half + f * length + up + Vector3.up * path.LateralHeightAt(s + length, -half),
                c + r * half + f * length + up + Vector3.up * path.LateralHeightAt(s + length, half)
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
