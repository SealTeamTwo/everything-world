using System.Collections.Generic;
using UnityEngine;

namespace EverythingWorld.World
{
    /// What a land needs to grow dense nature by rule round its designed places: how far every spot is from the
    /// nearest path or place (so growth can be thin beside them and thick away from them), how far inside the land it
    /// is (so growth can thin toward the border and the coast), and a way-finder for new trails through it. The look
    /// of the growth is each land's own; only this measuring is shared.
    public class GrowthField
    {
        public const float Cell = 2f, BCell = 6f;
        public readonly float Reach;
        readonly float[] d, b; readonly int nx, nz, bnx, bnz; readonly float minX, minZ;

        public GrowthField(LandContext ctx, float reach = 16f, float thin = 34f, float full = 70f)
        {
            Reach = reach; minX = ctx.MinX; minZ = ctx.MinZ;
            nx = Mathf.CeilToInt((ctx.MaxX - ctx.MinX) / Cell) + 1; nz = Mathf.CeilToInt((ctx.MaxZ - ctx.MinZ) / Cell) + 1;
            d = new float[nx * nz]; for (var i = 0; i < d.Length; i++) d[i] = reach;
            bnx = Mathf.CeilToInt((ctx.MaxX - ctx.MinX) / BCell) + 1; bnz = Mathf.CeilToInt((ctx.MaxZ - ctx.MinZ) / BCell) + 1; b = new float[bnx * bnz];
            for (var j = 0; j < bnz; j++) for (var i = 0; i < bnx; i++)
            {
                float x = minX + i * BCell, z = minZ + j * BCell;
                b[j * bnx + i] = !ctx.IsLand(x, z, 10f) ? 0f : !ctx.IsLand(x, z, thin) ? .42f : !ctx.IsLand(x, z, full) ? .7f : 1f;
            }
        }

        /// Metres to the nearest path or place (up to Reach).
        public float Clear(float x, float z)
        {
            int i = Mathf.RoundToInt((x - minX) / Cell), j = Mathf.RoundToInt((z - minZ) / Cell);
            if (i < 0 || j < 0 || i >= nx || j >= nz) return Reach;
            return d[j * nx + i];
        }

        /// How far inside the land a spot is: 1 well inside, less toward the border and the coast, 0 at the border.
        public float Border(float x, float z)
        {
            int i = Mathf.RoundToInt((x - minX) / BCell), j = Mathf.RoundToInt((z - minZ) / BCell);
            if (i < 0 || j < 0 || i >= bnx || j >= bnz) return 0f;
            return b[j * bnx + i];
        }

        /// Mark clear ground: a circle of radius r0, the distance growing outside it ('scale' above 1 lets the growth
        /// close in sooner, 'offset' starts it part-way).
        public void Stamp(float x, float z, float r0, float scale = 1f, float offset = 0f)
        {
            var reach = r0 + Reach / scale; int ci = Mathf.RoundToInt((x - minX) / Cell), cj = Mathf.RoundToInt((z - minZ) / Cell), n = Mathf.CeilToInt(reach / Cell);
            for (var j = Mathf.Max(0, cj - n); j <= Mathf.Min(nz - 1, cj + n); j++)
                for (var i = Mathf.Max(0, ci - n); i <= Mathf.Min(nx - 1, ci + n); i++)
                {
                    float dx = minX + i * Cell - x, dz = minZ + j * Cell - z;
                    var v = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - r0) * scale + offset;
                    if (v < d[j * nx + i]) d[j * nx + i] = v;
                }
        }

        /// How shut in by growth a spot is, 0 to 1, from the thickness 'r' metres round it.
        public static float Enclosed(System.Func<float, float, float> thick, Vector3 p, float r = 14f)
        {
            var sum = 0f; for (var k = 0; k < 8; k++) { var a = k * Mathf.PI / 4f; sum += thick(p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r); }
            return Mathf.Clamp01(sum / 8f * 1.7f);
        }

        /// The highest minus the lowest ground 'r' metres round a spot.
        public static float Lean(LandContext ctx, float x, float z, float r)
        {
            float a = ctx.Ground(x + r, z), b2 = ctx.Ground(x - r, z), c = ctx.Ground(x, z + r), e = ctx.Ground(x, z - r);
            return Mathf.Max(Mathf.Max(a, b2), Mathf.Max(c, e)) - Mathf.Min(Mathf.Min(a, b2), Mathf.Min(c, e));
        }

        /// A walking line from one spot to another over the easiest ground. 'cost' gives each spot's extra cost per
        /// metre (0 = easy), or below 0 for somewhere a trail may not go; spots within 'free' metres of either end
        /// are always allowed. Null when there is no way, or none shorter than 'maxRatio' times the straight line.
        public static List<Vector2> FindWay(LandContext ctx, Vector2 from, Vector2 to, System.Func<float, float, float> cost, float cell = 4f, float maxRatio = 2.2f, float free = 7f)
        {
            int w = Mathf.CeilToInt((ctx.MaxX - ctx.MinX) / cell) + 1, h = Mathf.CeilToInt((ctx.MaxZ - ctx.MinZ) / cell) + 1;
            int Ix(Vector2 p) => Mathf.Clamp(Mathf.RoundToInt((p.x - ctx.MinX) / cell), 0, w - 1) + Mathf.Clamp(Mathf.RoundToInt((p.y - ctx.MinZ) / cell), 0, h - 1) * w;
            Vector2 At(int i) => new Vector2(ctx.MinX + (i % w) * cell, ctx.MinZ + (i / w) * cell);
            int start = Ix(from), goal = Ix(to); if (start == goal) return null;
            var straight = Vector2.Distance(from, to); var limit = straight * maxRatio + 20f;
            var g = new Dictionary<int, float> { [start] = 0f }; var came = new Dictionary<int, int>(); var done = new HashSet<int>();
            var open = new SortedSet<(float f, int i)> { (straight, start) };
            var heights = new Dictionary<int, float>();
            float H(int i) { if (!heights.TryGetValue(i, out var y)) { var p = At(i); heights[i] = y = ctx.Ground(p.x, p.y); } return y; }
            while (open.Count > 0)
            {
                var (_, cur) = open.Min; open.Remove(open.Min);
                if (cur == goal) break;
                if (!done.Add(cur)) continue;
                var gc = g[cur]; var pc = At(cur); int cx = cur % w, cz = cur / w;
                for (var dx = -1; dx <= 1; dx++)
                for (var dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= w || z >= h) continue;
                    var nb = z * w + x; if (done.Contains(nb)) continue;
                    var pn = At(nb); var step = cell * (dx != 0 && dz != 0 ? 1.414f : 1f);
                    var grade = Mathf.Abs(H(nb) - H(cur)) / step; if (grade > .5f) continue;
                    var extra = 0f;
                    if (Vector2.Distance(pn, from) > free && Vector2.Distance(pn, to) > free) { extra = cost(pn.x, pn.y); if (extra < 0f) continue; }
                    var gn = gc + step * (1f + extra + Mathf.Max(0f, grade - .16f) * 9f);
                    if (gn > limit * 2.4f) continue;
                    if (g.TryGetValue(nb, out var old) && old <= gn) continue;
                    g[nb] = gn; came[nb] = cur; open.Add((gn + Vector2.Distance(pn, to), nb));
                }
            }
            if (!came.ContainsKey(goal)) return null;
            var way = new List<Vector2> { to }; var at = goal; var len = 0f;
            while (at != start) { var prev = came[at]; len += Vector2.Distance(At(at), At(prev)); at = prev; if (at != start) way.Add(At(at)); }
            way.Add(from); way.Reverse();
            return len > limit ? null : way;
        }
    }

    /// Shapes for grown things, shared between lands (each land gives them its own proportions and colours).
    public static class Grown
    {
        /// A trunk or limb through the given points, each with its own radius: it can bend, flare at the root and
        /// taper, where a plain prism is one straight piece.
        public static void Tube(MeshKit mk, Material m, IList<Vector3> c, IList<float> r, int sides, bool cap = true)
        {
            var prev = new Vector3[sides]; var cur = new Vector3[sides]; var n = c.Count;
            for (var i = 0; i < n; i++)
            {
                var dir = i == 0 ? c[1] - c[0] : i == n - 1 ? c[i] - c[i - 1] : (c[i + 1] - c[i]).normalized + (c[i] - c[i - 1]).normalized;
                var rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                for (var k = 0; k < sides; k++) { var a = k * Mathf.PI * 2f / sides; cur[k] = c[i] + rot * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r[i]; }
                if (i > 0) { var mid = (c[i - 1] + c[i]) / 2f; for (var k = 0; k < sides; k++) { var j = (k + 1) % sides; mk.Quad(m, prev[k], prev[j], cur[j], cur[k], mid); } }
                (prev, cur) = (cur, prev);
            }
            if (!cap) return;
            var top = c[n - 1]; var below = c[n - 2]; var tip = top + (top - below).normalized * r[n - 1] * .6f;
            for (var k = 0; k < sides; k++) mk.Tri(m, prev[k], prev[(k + 1) % sides], tip, below);
        }

        /// A tier of drooping boughs round a trunk: 'lobes' boughs fused into one star-shaped skirt, each tip
        /// hanging 'droop' below the tier and the whole rising 'rise' to the trunk above. Every tip its own length.
        public static void Skirt(MeshKit mk, Material m, Vector3 c, float r, float rise, float droop, int lobes, float yaw, System.Random rng)
        {
            var n = lobes * 2; var ring = new Vector3[n]; var apex = c + Vector3.up * rise; var under = c + Vector3.up * rise * .12f;
            for (var k = 0; k < n; k++)
            {
                var a = yaw + k * Mathf.PI * 2f / n; var tip = k % 2 == 0; var j = .86f + (float)rng.NextDouble() * .3f;
                ring[k] = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r * (tip ? j : .56f) + Vector3.up * (tip ? -droop * j : rise * .1f);
            }
            var inside = c + Vector3.up * rise * .4f;
            for (var k = 0; k < n; k++)
            {
                var j = (k + 1) % n;
                mk.Tri(m, ring[k], ring[j], apex, inside);
                mk.Tri(m, ring[k], ring[j], under, apex);
            }
        }

        /// A flat leaf pad (a squashed diamond), turned and tilted: a layer of leaves, a moss cushion, a bracket fungus.
        public static void Pad(MeshKit mk, Material m, Vector3 c, Vector3 radii, float yaw, float tiltX = 0f, float tiltZ = 0f)
        {
            var rot = Quaternion.Euler(tiltX, yaw, tiltZ);
            Vector3 px = rot * Vector3.right * radii.x, py = rot * Vector3.up * radii.y, pz = rot * Vector3.forward * radii.z;
            Vector3 e = c + px, w = c - px, n = c + pz, s = c - pz, t = c + py, d = c - py;
            mk.Tri(m, e, n, t, c); mk.Tri(m, n, w, t, c); mk.Tri(m, w, s, t, c); mk.Tri(m, s, e, t, c);
            mk.Tri(m, e, n, d, c); mk.Tri(m, n, w, d, c); mk.Tri(m, w, s, d, c); mk.Tri(m, s, e, d, c);
        }

        /// A strand hanging straight down from a point (moss off a limb).
        public static void Strand(MeshKit mk, Material m, Vector3 top, float len, float r, float yaw)
        {
            var tip = top - Vector3.up * len; var p = new Vector3[3]; var inside = top - Vector3.up * len * .2f;
            for (var k = 0; k < 3; k++) { var a = yaw + k * Mathf.PI * 2f / 3f; p[k] = top + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r; }
            for (var k = 0; k < 3; k++) mk.Tri(m, p[k], p[(k + 1) % 3], tip, inside);
            mk.Tri(m, p[0], p[1], p[2], tip);
        }
    }
}
