using System.Collections.Generic;
using UnityEngine;
using static EverythingWorld.World.PlaceTools;

namespace EverythingWorld.World
{
    /// The Thicket: a belt of wood all the way round the fen, grown by rule rather than placed by hand, and shaped by
    /// what is designed. Every spot gets a thickness from 0 to 1: nothing by the water, rising through the bank into
    /// the belt, thinning again to open heath toward the coast, and falling to nothing within a few steps of any path
    /// or place. Layers follow the thickness: fern and tall growth first, flowering shrubs along the edges, then trees
    /// (stands of pale birch, dusky alder, dark spruce where it is deepest). Only trunks are solid, so nothing is
    /// closed off, but the lit paths are the plain way through: rides out from the bank like spokes, and one walk all
    /// the way round inside the wood. Three groves are hidden in it, each down a narrow gap marked by small lights.
    public partial class FensKit
    {
        const float DCell = 2f, DReach = 16f;
        const float BCell = 6f, TreesFar = 240f;
        float[] dfield; int dnx, dnz; float dminX, dminZ;
        float[] bfield; int bnx, bnz;
        MeshKit tk, tsoft;
        readonly List<Vector3> groves = new List<Vector3>();
        readonly List<List<Vector3>> deerPaths = new List<List<Vector3>>();
        Material birchBark, birchBand, alderBark, spruceBark;
        Material[] birchLeaf, alderLeaf, spruceLeaf;

        /// How thick the growth is at a spot, 0 (open) to 1 (deep wood).
        float Thick(float x, float z)
        {
            if (dfield == null || !shaped) return 0f;
            var t = Vector2.Distance(new Vector2(x, z), heart) - Edge(x, z);
            if (t < 12f) return 0f;
            var edgeOfLand = Border(x, z); if (edgeOfLand <= 0f) return 0f;
            var warp = (WindMesh.Patch(x, z, .012f, 21f) - .5f) * 56f;
            var belt = 1f - Mathf.SmoothStep(0f, 1f, (t + warp - 122f) / 40f);                              // the deep belt round the fen
            var outer = .64f * Mathf.SmoothStep(0f, 1f, (WindMesh.Patch(x, z, .0065f, 23f) - .33f) / .14f);   // beyond it, lighter wood with wide openings of heath
            var band = Mathf.SmoothStep(0f, 1f, (t - 14f) / 20f) * Mathf.Max(belt, outer) * edgeOfLand;
            if (band <= 0f) return 0f;
            band *= Mathf.SmoothStep(0f, 1f, (WindMesh.Patch(x, z, .021f, 22f) - .2f) / .16f);          // a few glades of its own
            return band * Mathf.SmoothStep(0f, 1f, (Clear(x, z) - 1.4f) / 6f);
        }

        /// How far inside the land a spot is: 1 well inside, less toward the land's border and the coast (the wood
        /// thins there), 0 at the border itself.
        float Border(float x, float z)
        {
            if (bfield == null) return 0f;
            int i = Mathf.RoundToInt((x - dminX) / BCell), j = Mathf.RoundToInt((z - dminZ) / BCell);
            if (i < 0 || j < 0 || i >= bnx || j >= bnz) return 0f;
            return bfield[j * bnx + i];
        }

        /// How shut in by the wood a spot is, 0 to 1 (from the growth 14 m round it: a path through deep wood counts).
        float Enclosed(Vector3 p)
        {
            var sum = 0f; for (var k = 0; k < 8; k++) { var a = k * Mathf.PI / 4f; sum += Thick(p.x + Mathf.Cos(a) * 14f, p.z + Mathf.Sin(a) * 14f); }
            return Mathf.Clamp01(sum / 8f * 1.7f);
        }

        /// Metres to the nearest path or place (up to DReach).
        float Clear(float x, float z)
        {
            int i = Mathf.RoundToInt((x - dminX) / DCell), j = Mathf.RoundToInt((z - dminZ) / DCell);
            if (i < 0 || j < 0 || i >= dnx || j >= dnz) return DReach;
            return dfield[j * dnx + i];
        }

        void Stamp(float x, float z, float r0, float scale, float offset)
        {
            var reach = r0 + DReach / scale; int ci = Mathf.RoundToInt((x - dminX) / DCell), cj = Mathf.RoundToInt((z - dminZ) / DCell), n = Mathf.CeilToInt(reach / DCell);
            for (var j = Mathf.Max(0, cj - n); j <= Mathf.Min(dnz - 1, cj + n); j++)
                for (var i = Mathf.Max(0, ci - n); i <= Mathf.Min(dnx - 1, ci + n); i++)
                {
                    float ddx = dminX + i * DCell - x, ddz = dminZ + j * DCell - z;
                    var d = Mathf.Max(0f, Mathf.Sqrt(ddx * ddx + ddz * ddz) - r0) * scale + offset;
                    if (d < dfield[j * dnx + i]) dfield[j * dnx + i] = d;
                }
        }

        /// A walking line from one spot to another on the gentlest ground, winding where it is steep, never into water.
        List<Vector3> Wind(LandContext ctx, Vector3 from, Vector3 to, int maxSteps = 220)
        {
            var pts = new List<Vector3>(); var q = new Vector3(from.x, 0, from.z); pts.Add(ctx.OnGround(q.x, q.z));
            var heading = new Vector3(to.x - q.x, 0, to.z - q.z).normalized;
            for (var step = 0; step < maxSteps; step++)
            {
                var toS = new Vector3(to.x - q.x, 0, to.z - q.z); if (toS.magnitude < 4f) break; toS.Normalize();
                var h0 = ctx.Ground(q.x, q.z); var bestQ = Vector3.zero; var bestCost = float.MaxValue;
                for (var ang = -60f; ang <= 60f; ang += 15f)
                {
                    var d2 = Quaternion.Euler(0, ang, 0) * toS; var c2 = q + d2 * 3f; var h2 = ctx.Ground(c2.x, c2.z);
                    if (h2 < .4f || !ctx.IsLand(c2.x, c2.z, 6f) || InMarsh(c2.x, c2.z, -2f)) continue;
                    var grade = Mathf.Abs(h2 - h0) / 3f;
                    var cost = Mathf.Max(0f, grade - .2f) * 30f + Mathf.Abs(ang) * .01f + (1f - Vector3.Dot(d2, heading)) * .6f;
                    if (cost < bestCost) { bestCost = cost; bestQ = c2; }
                }
                if (bestCost == float.MaxValue) break;
                heading = (bestQ - q).normalized; q = bestQ; pts.Add(ctx.OnGround(q.x, q.z));
            }
            return pts;
        }

        Vector3 Round(float angle, float beyond)
        {
            float x = heart.x + Mathf.Cos(angle) * 100f, z = heart.y + Mathf.Sin(angle) * 100f; var r = Edge(x, z) + beyond;
            return new Vector3(heart.x + Mathf.Cos(angle) * r, 0, heart.y + Mathf.Sin(angle) * r);
        }

        float WalkDist(float x, float z)
        {
            var bd = float.MaxValue; foreach (var (p, _) in walkPoints) { var d = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z); if (d < bd) bd = d; }
            return Mathf.Sqrt(bd);
        }

        // ---------------------------------------------------------------- the ways through, the groves, the field
        void ThicketWays(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            groves.Clear(); deerPaths.Clear(); dfield = null;
            var ride = WorldMaterials.Surface(new Color(.46f, .42f, .46f), World.Surface.Stone);
            var lampN = 0; float laid = 0f; int rides = 0;
            void Lay(List<Vector3> pts, int id, float w, float lift)
            {
                if (pts.Count < 3) return;
                Strip(mk, solid, pts, ride, w, lift);
                foreach (var p in pts) Remember(p, id);
                laid += pts.Count * 3f;
                for (var i = 5; i < pts.Count - 1; i += 11)
                {
                    var d = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(Vector3.up, d) * ((i / 11) % 2 == 0 ? 1.9f : -1.9f);
                    var lp = ctx.OnGround(pts[i].x + sd.x, pts[i].z + sd.z);
                    Lamp(ctx, mk, ctx.Root, lp, Glows[lampN++ % Glows.Length], 2.3f);
                }
            }
            // rides: out from the bank through the wood to the open heath, wherever no trail already goes that way
            for (var k = 0; k < 12; k++)
            {
                var a = (k + .5f) * Mathf.PI * 2f / 12f; var mid = Round(a, 78f);
                if (!ctx.IsLand(mid.x, mid.z, 20f) || WalkDist(mid.x, mid.z) < 26f) continue;
                var far = 430f; while (far > 100f && !ctx.IsLand(Round(a, far).x, Round(a, far).z, 24f)) far -= 12f;
                var pts = Wind(ctx, Round(a, 4f), Round(a, far), 320);
                if (pts.Count < 12) continue;
                Lay(pts, 3000 + k, 1.9f, .08f); rides++;
            }
            // the walk all the way round, inside the wood
            // (and a second, wider one out in the lighter wood, wherever the land reaches that far)
            var ringLen = 0;
            foreach (var (beyond, n, id0) in new[] { (76f, 28, 3100), (215f, 44, 3200) })
            {
                Vector3? prev = null;
                for (var k = 0; k <= n; k++)
                {
                    var a = k * Mathf.PI * 2f / n; var t = Round(a, beyond + Mathf.Sin(k * 1.7f) * 9f);
                    if (!ctx.IsLand(t.x, t.z, 26f)) { prev = null; continue; }
                    if (prev.HasValue) { var pts = Wind(ctx, prev.Value, t, 60); if (pts.Count >= 3) { Lay(pts, id0 + k, 2.1f, id0 == 3100 ? .1f : .12f); ringLen += pts.Count; prev = pts[pts.Count - 1]; continue; } }
                    prev = t;
                }
            }
            // three groves hidden in the wood, one in each third of the circle, on the gentlest ground well off any path
            for (var third = 0; third < 3; third++)
            {
                Vector3 best = default; var bestT = float.MaxValue;
                for (var a = third * 120f + 8f; a < third * 120f + 112f; a += 6f)
                    for (var beyond = 44f; beyond <= 112f; beyond += 11f)
                    {
                        var c = Round(a * Mathf.Deg2Rad, beyond); if (!ctx.IsLand(c.x, c.z, 40f)) continue;
                        var wd = WalkDist(c.x, c.z); if (wd < 24f || wd > 46f) continue;
                        var tilt = Tilt(ctx, c.x, c.z, 7f) + Mathf.Abs(beyond - 78f) * .01f; if (tilt < bestT) { bestT = tilt; best = c; }
                    }
                if (bestT > 3.2f) continue;
                groves.Add(ctx.OnGround(best.x, best.z));
            }
            // the field of clear ground: every path and place, then the groves and the narrow ways in to them
            dminX = ctx.MinX; dminZ = ctx.MinZ; dnx = Mathf.CeilToInt((ctx.MaxX - ctx.MinX) / DCell) + 1; dnz = Mathf.CeilToInt((ctx.MaxZ - ctx.MinZ) / DCell) + 1;
            dfield = new float[dnx * dnz]; for (var i = 0; i < dfield.Length; i++) dfield[i] = DReach;
            bnx = Mathf.CeilToInt((ctx.MaxX - ctx.MinX) / BCell) + 1; bnz = Mathf.CeilToInt((ctx.MaxZ - ctx.MinZ) / BCell) + 1; bfield = new float[bnx * bnz];
            for (var j = 0; j < bnz; j++) for (var i = 0; i < bnx; i++)
            {
                float bx = dminX + i * BCell, bz = dminZ + j * BCell;
                bfield[j * bnx + i] = !ctx.IsLand(bx, bz, 10f) ? 0f : !ctx.IsLand(bx, bz, 34f) ? .42f : !ctx.IsLand(bx, bz, 70f) ? .7f : 1f;
            }
            foreach (var (at, r) in PlaceRings) Stamp(at.x, at.y, r + 12f, 1f, 0f);            // the places on the hills keep their open ground and their views
            life.enclosed = Enclosed;
            foreach (var (p, _) in walkPoints) Stamp(p.x, p.z, 1.1f, 1f, 0f);
            foreach (var c in noGrass) Stamp(c.x, c.z, c.y + 1f, 1f, 0f);
            for (var gi = 0; gi < groves.Count; gi++)
            {
                var g = groves[gi]; Stamp(g.x, g.z, 6f, 1f, 0f);
                Vector3 join = g; var bd = float.MaxValue; foreach (var (p, _) in walkPoints) { var d = (p.x - g.x) * (p.x - g.x) + (p.z - g.z) * (p.z - g.z); if (d < bd) { bd = d; join = p; } }
                var dir = new Vector3(g.x - join.x, 0, g.z - join.z); var len = dir.magnitude; dir /= len; var sd = Vector3.Cross(Vector3.up, dir);
                var way = new List<Vector3>();
                for (var d = 0f; d <= len - 6f; d += 1.5f) { var q = join + dir * d + sd * Mathf.Sin(d / len * Mathf.PI * 2f) * Mathf.Min(4f, len * .12f); way.Add(ctx.OnGround(q.x, q.z)); Stamp(q.x, q.z, 0f, 3f, 1f); }
                deerPaths.Add(way);
            }
            Debug.Log($"The Shoegaze Fens: the Thicket has {rides} rides out from the bank, {ringLen * 3} m of walk round the wood ({laid:0} m of new path), {groves.Count} hidden groves");
        }

        // ---------------------------------------------------------------- the growth
        void ThicketGrowth(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            if (dfield == null) return;
            tk = new MeshKit(); tsoft = new MeshKit();
            foreach (var c in noGrass) Stamp(c.x, c.z, c.y + .6f, 1f, 0f);                 // whatever the hills were given since
            birchBark = WorldMaterials.Surface(new Color(.9f, .87f, .9f), World.Surface.Bark); birchBand = WorldMaterials.Surface(new Color(.24f, .2f, .26f), World.Surface.Bark);
            alderBark = WorldMaterials.Surface(new Color(.3f, .25f, .3f), World.Surface.Bark); spruceBark = WorldMaterials.Surface(new Color(.22f, .18f, .22f), World.Surface.Bark);
            Material F(float r, float g, float b) => WorldMaterials.Surface(new Color(r, g, b), World.Surface.Foliage);
            birchLeaf = new[] { F(.66f, .76f, .58f), F(.9f, .72f, .8f), F(.76f, .72f, .9f), F(.8f, .82f, .62f) };
            alderLeaf = new[] { F(.34f, .46f, .42f), F(.42f, .5f, .44f), F(.44f, .42f, .52f), F(.38f, .5f, .5f) };
            spruceLeaf = new[] { F(.2f, .3f, .32f), F(.24f, .27f, .38f), F(.18f, .26f, .28f) };
            var rng = new System.Random(4477); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int birches = 0, alders = 0, spruces = 0, shrubs = 0, caps = 0;
            // trees
            const float cell = 4f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += cell)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += cell)
            {
                float px = x + R(0f, cell), pz = z + R(0f, cell); var roll = R(0f, 1f); var kindRoll = R(0f, 1f); var size = R(0f, 1f);
                var th = Thick(px, pz); if (th < .14f || roll > th * .95f) continue;
                if (!ctx.IsLand(px, pz, 12f) || Tilt(ctx, px, pz, 1.5f) > 2.4f) continue;
                var p = ctx.OnGround(px, pz); if (p.y < waterY + .2f && InMarsh(px, pz, -30f)) continue;
                var stand = WindMesh.Patch(px, pz, .017f, 31f); var tone = WindMesh.Pick(WindMesh.Patch(px, pz, .03f, 32f), 4);
                var kind = stand < .36f ? 0 : stand > .64f && th > .5f ? 2 : stand > .64f ? (kindRoll < .5f ? 0 : 1) : 1;
                if (kind == 0) { Birch(tk, solid, p, 6.5f + size * 4.5f + th * 1.5f, tone, rng); birches++; }
                else if (kind == 1) { Alder(tk, solid, p, .8f + size * .5f + th * .25f, tone, rng); alders++; }
                else { Spruce(tk, solid, p, 10f + size * 6f, rng); spruces++; }
                if (kindRoll > .9f && th < .7f)
                {
                    // a few small glowing caps at its foot
                    var col = Glows[caps % Glows.Length]; var q = ctx.OnGround(px + .7f, pz + .4f);
                    for (var k = 0; k < 3; k++) { var c = ctx.OnGround(q.x + k * .22f, q.z - k * .15f); mk.Prism(birchBark, c - Vector3.up * .05f, Vector3.up, .025f, .18f + k * .05f, 5); mk.Blob(GlowM(col, 1.1f), c + Vector3.up * (.15f + k * .05f), new Vector3(.09f, .05f, .09f), rng, 0f); }
                    if (caps % 2 == 0) halos.Add(q + Vector3.up * .75f, .7f, col, .7f);
                    caps++;
                }
            }
            // the mantle: flowering shrubs, most along the edges of the wood where the light gets in
            var shrubM = new[] { F(.42f, .56f, .48f), F(.5f, .6f, .5f), F(.5f, .5f, .62f) }; var bloom = new[] { F(.95f, .72f, .82f), F(.84f, .74f, .96f), F(.98f, .92f, .94f) };
            const float sc = 3.1f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += sc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += sc)
            {
                float px = x + R(0f, sc), pz = z + R(0f, sc); var roll = R(0f, 1f); var s = R(.8f, 1.7f);
                var th = Thick(px, pz); if (th < .05f) continue;
                var want = th < .5f ? .5f : .3f; if (roll > want) continue;
                if (!ctx.IsLand(px, pz, 8f) || InNoGrass(px, pz, .5f)) continue;
                var p = ctx.OnGround(px, pz); var m = shrubM[WindMesh.Pick(WindMesh.Patch(px, pz, .04f, 33f), 3)];
                tsoft.Blob(m, p + Vector3.up * s * .55f, new Vector3(s, s * .95f, s), rng, .32f);
                tsoft.Blob(m, p + new Vector3(R(-.7f, .7f), .9f, R(-.7f, .7f)) * s, new Vector3(s * .7f, s * .7f, s * .7f), rng, .32f);
                if (th < .5f && roll < .25f) { var b = bloom[WindMesh.Pick(WindMesh.Patch(px, pz, .02f, 34f), 3)]; for (var j = 0; j < 4; j++) tsoft.Blob(b, p + Vector3.up * s * .7f + new Vector3(R(-1f, 1f), R(0f, .9f), R(-1f, 1f)).normalized * s * .95f, Vector3.one * .16f, rng, .2f); }
                shrubs++;
            }
            // the narrow ways in to the groves: a small light every few steps
            for (var gi = 0; gi < deerPaths.Count; gi++)
            {
                var way = deerPaths[gi]; var col = Glows[(gi * 2 + 1) % Glows.Length];
                for (var i = 2; i < way.Count; i += 4)
                {
                    var q = way[i] + new Vector3(i % 8 == 2 ? .8f : -.8f, 0, .3f); q = ctx.OnGround(q.x, q.z);
                    for (var k = 0; k < 3; k++) { var c = q + new Vector3(k * .18f - .18f, 0, (k % 2) * .16f); mk.Prism(birchBark, c - Vector3.up * .05f, Vector3.up, .02f, .2f + k * .06f, 5); mk.Blob(GlowM(col, 1.2f), c + Vector3.up * (.2f + k * .06f), new Vector3(.08f, .05f, .08f), rng, 0f); }
                    halos.Add(q + Vector3.up * .85f, .8f, col, .8f);
                }
                if (way.Count > 6) Shot(ctx, "a gap in the thicket " + (gi + 1), way[1] + Vector3.up * 1.6f - (way[5] - way[1]).normalized * 3f, way[5] + Vector3.up * 1f);
                Grove(ctx, mk, solid, groves[gi], gi, way.Count > 1 ? way[way.Count - 1] : groves[gi] + Vector3.forward, rng);
            }
            // photos: in the wood on the walk round, and the wood seen from the bank
            var n = 0;
            foreach (var (p, w) in walkPoints) { if (w < 3100 || w >= 3200) continue; if (n++ % 90 == 30) Shot(ctx, "in the thicket " + n / 90, p + Vector3.up * 1.6f, p + new Vector3(heart.x - p.x, 0, heart.y - p.z).normalized * 3f + Vector3.Cross(Vector3.up, new Vector3(heart.x - p.x, 0, heart.y - p.z).normalized) * 8f + Vector3.up * 1.8f); }
            foreach (var k in new[] { 5, 27, 47 }) { var a = k * Mathf.PI * 2f / 64f; var c = Round(a, -8f); var o = Round(a, 60f); Shot(ctx, "the thicket from the water " + k, new Vector3(c.x, waterY + 1.7f, c.z), ctx.OnGround(o.x, o.z) + Vector3.up * 5f); }
            // the wood is its own set of meshes, drawn only out to TreesFar: beyond that it is behind nearer trees and the fog
            foreach (var go in new[] { tk.Build("Thicket trunks", ctx.Root, false), tsoft.Build("Thicket leaves", ctx.Root, false) }) if (go != null) go.AddComponent<CullFar>().far = TreesFar;
            Debug.Log($"The Shoegaze Fens: the Thicket's meshes: {tk.VertexCount / 3 + tsoft.VertexCount / 3} triangles in all, drawn out to {TreesFar:0} m");
            Debug.Log($"The Shoegaze Fens: the Thicket grew {birches} birches, {alders} alders, {spruces} spruces, {shrubs} shrubs, {caps} clusters of glowing caps");
        }

        void Birch(MeshKit mk, MeshKit solid, Vector3 p, float h, int tone, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var lean = (Vector3.up + new Vector3(R(-.07f, .07f), 0, R(-.07f, .07f))).normalized; var r = .1f + h * .012f;
            mk.Prism(birchBark, p - Vector3.up * .4f, lean, r, h + .4f, 6, .45f);
            for (var k = 0; k < 4; k++) { var y = h * (.12f + k * .17f) + R(-.3f, .3f); mk.Prism(birchBand, p + lean * y, lean, r * (1.04f - y / h * .5f), .12f + (k % 2) * .1f, 6, 1f, 0f, false); }
            solid.Box(birchBark, p + lean * 1.2f, new Vector3(r * 2f + .14f, 2.7f, r * 2f + .14f));
            var top = p + lean * h; var m = birchLeaf[tone]; var m2 = birchLeaf[(tone + 3) % birchLeaf.Length]; var w = h * .17f;
            tsoft.Blob(m, top - Vector3.up * h * .12f, new Vector3(w * 1.25f, h * .2f, w * 1.25f), rng, .3f);
            tsoft.Blob(m2, top - Vector3.up * h * .27f + new Vector3(R(-w, w), 0, R(-w, w)), new Vector3(w * 1.05f, h * .13f, w * 1.05f), rng, .3f);
            tsoft.Blob(m, top - Vector3.up * h * .34f + new Vector3(R(-w, w), 0, R(-w, w)) * 1.2f, new Vector3(w * .85f, h * .11f, w * .85f), rng, .3f);
        }

        void Alder(MeshKit mk, MeshKit solid, Vector3 p, float s, int tone, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var lean = (Vector3.up + new Vector3(R(-.14f, .14f), 0, R(-.14f, .14f))).normalized; var h = 4.4f * s;
            mk.Prism(alderBark, p - Vector3.up * .5f, lean, .3f * s, h + .5f, 7, .6f);
            solid.Box(alderBark, p + lean * 1.2f, new Vector3(.6f * s + .2f, 2.7f, .6f * s + .2f));
            var fork = p + lean * h; var yaw = R(0f, 360f);
            for (var k = 0; k < 3; k++)
            {
                var d = (Quaternion.Euler(0, yaw + k * 120f, 0) * Vector3.forward * .8f + Vector3.up).normalized; var l = R(1.8f, 2.8f) * s;
                mk.Prism(alderBark, fork - d * .2f, d, .15f * s, l, 5, .5f);
                tsoft.Blob(alderLeaf[(tone + k) % alderLeaf.Length], fork + d * l + Vector3.up * .5f * s, new Vector3(R(1.9f, 2.6f), R(1.1f, 1.5f), R(1.9f, 2.6f)) * s, rng, .3f);
            }
            tsoft.Blob(alderLeaf[tone], fork + Vector3.up * 2.9f * s, new Vector3(2.4f, 1.3f, 2.4f) * s, rng, .3f);
        }

        void Spruce(MeshKit mk, MeshKit solid, Vector3 p, float h, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            mk.Prism(spruceBark, p - Vector3.up * .5f, Vector3.up, .22f + h * .008f, h * .5f, 6, .5f);
            solid.Box(spruceBark, p + Vector3.up * 1.2f, new Vector3(.7f, 2.7f, .7f));
            var m = spruceLeaf[rng.Next(spruceLeaf.Length)]; var w = h * .2f; var y = 2.4f + R(0f, .6f); var tiers = 5;
            for (var k = 0; k < tiers; k++)
            {
                var f = k / (float)tiers; var th = (h - y) / (tiers - k) * 1.5f;
                tsoft.Cone(m, p + Vector3.up * y, w * (1f - f * .72f), th, 7, R(0f, 50f));
                y += th * .52f;
            }
        }

        // ---------------------------------------------------------------- the hidden groves
        void Grove(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, int which, Vector3 wayIn, System.Random rng)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face);
            Vector3 G(Vector3 v) => ctx.OnGround(v.x, v.z);
            noGrass.Add(new Vector3(c.x, 1.6f, c.z));
            switch (which % 3)
            {
                case 0:
                {
                    // the ring: glowing caps in a circle, an old stump to sit on in the middle
                    for (var k = 0; k < 13; k++)
                    {
                        var d = Quaternion.Euler(0, k * 360f / 13f, 0) * Vector3.forward; var q = G(c + d * 3.6f); var s = .55f + (k * 7 % 5) * .13f; var col = Glows[k % Glows.Length];
                        mk.Prism(birchBark, q - up * .1f, up, .09f * s, .75f * s + .1f, 7, .8f);
                        mk.Blob(GlowM(col, 1.1f), q + up * .78f * s, new Vector3(.42f, .2f, .42f) * s, rng, 0f);
                        if (k % 2 == 0) halos.Add(q + up * (.9f * s + .6f), 1.1f, col, .8f);
                    }
                    mk.Prism(alderBark, c - up * .3f, up, .6f, .85f, 9, .9f); mk.Prism(WorldMaterials.Surface(new Color(.62f, .52f, .5f), World.Surface.Wood), c + up * .55f, up, .52f, .03f, 9);
                    solid.Box(alderBark, c + up * .25f, new Vector3(1f, .6f, 1f));
                    Interact.Seat(life.transform, c + up * .6f, face, "Sit in the ring");
                    ArtistBits.PointLight(ctx.Root, c + up * 2.2f, Lilac, 15f, 1.5f);
                    break;
                }
                case 1:
                {
                    // the stack: speaker cabinets left out here and grown over, still faintly on
                    var cab = WorldMaterials.Surface(new Color(.2f, .18f, .22f), World.Surface.Painted); var grille = WorldMaterials.Surface(new Color(.5f, .5f, .56f), World.Surface.Metal); var cone = WorldMaterials.Solid(new Color(.1f, .1f, .11f));
                    var rot = Quaternion.LookRotation(face); var b = G(c - face * 1.6f);
                    for (var k = 0; k < 2; k++)
                    {
                        var at = b + up * (1.05f + k * 2.05f) + sd * (k * .12f); var r2 = rot * Quaternion.Euler(0, k * 5f, k * 2f);
                        mk.Box(cab, at, new Vector3(2f, 2f, 1.1f), r2); mk.Box(grille, at + r2 * new Vector3(0, 0, .56f), new Vector3(1.8f, 1.8f, .04f), r2);
                        foreach (var (ox, oy) in new[] { (-.45f, -.45f), (.45f, -.45f), (-.45f, .45f), (.45f, .45f) }) mk.Prism(cone, at + r2 * new Vector3(ox, oy, .58f), r2 * Vector3.forward, .36f, .03f, 12);
                        mk.Blob(GlowM(HotPink, 2.6f), at + r2 * new Vector3(.82f, .85f, .6f), Vector3.one * .05f, rng, 0f);
                    }
                    solid.Box(cab, b + up * 2.05f, new Vector3(2.1f, 4.1f, 1.2f), rot);
                    var fallen = G(c + sd * 3.4f - face * .4f); var fr = rot * Quaternion.Euler(0, 62f, 0);
                    mk.Box(cab, fallen + up * .5f, new Vector3(2f, 1f, 1.9f), fr); mk.Box(grille, fallen + up * 1.02f, new Vector3(1.8f, .04f, 1.7f), fr); solid.Box(cab, fallen + up * .5f, new Vector3(2f, 1f, 1.9f), fr);
                    Interact.Seat(life.transform, fallen + up * 1.06f, FaceTo(fallen, c), "Sit on the speaker");
                    for (var k = 0; k < 16; k++) soft.Blob(leafM, b + sd * R1(rng, -1.2f, 1.2f) + up * R1(rng, .2f, 4.2f) + face * (k % 2 == 0 ? .6f : -.6f), new Vector3(.45f, .35f, .3f), rng, .3f);
                    for (var k = 0; k < 14; k++) { var q = G(c + Quaternion.Euler(0, k * 26f, 0) * face * R1(rng, 1.5f, 5f)); mk.Prism(birchBand, q, up, .015f, .3f, 4); mk.Blob(GlowM(k % 2 == 0 ? HotPink : Lilac, 1.8f), q + up * .34f, Vector3.one * .07f, rng, .1f); }
                    halos.Add(b + up * 2f + face * 1.4f, 2.4f, HotPink, .5f);
                    ArtistBits.PointLight(ctx.Root, b + up * 2.4f + face * 2.5f, HotPink, 15f, 1.5f);
                    break;
                }
                default:
                {
                    // the lantern glade: six birches in a ring hung with lanterns, a mossy stone to sit on
                    for (var k = 0; k < 6; k++)
                    {
                        var d = Quaternion.Euler(0, k * 60f + 30f, 0) * face; var q = G(c + d * 5.2f); var h = 8.5f + (k % 3) * 1.2f;
                        Birch(tk, solid, q, h, k % 4, rng);
                        for (var j = 0; j < 2; j++)
                        {
                            var lp = q - d * (1.1f + j * .9f) + Quaternion.Euler(0, j * 90f - 45f, 0) * d * .5f + up * (2.5f + j * 1.1f + (k % 2) * .4f); var col = Glows[(k + j * 2) % Glows.Length];
                            mk.Box(birchBand, lp + up * 1f, new Vector3(.015f, 2f, .015f)); mk.Box(GlowM(col, 2.6f), lp, new Vector3(.24f, .32f, .24f), Quaternion.Euler(0, k * 30f, 0));
                            halos.Add(lp, 1.1f, col, .9f);
                        }
                    }
                    mk.Blob(stoneM, c + up * .25f, new Vector3(1.1f, .42f, .7f), rng, .15f); mk.Blob(mossM, c + up * .52f, new Vector3(.9f, .16f, .55f), rng, .2f);
                    solid.Box(stoneM, c + up * .3f, new Vector3(1.8f, .6f, 1.1f));
                    Interact.Seat(life.transform, c + up * .68f, face, "Sit under the lanterns");
                    ArtistBits.PointLight(ctx.Root, c + up * 3f, Gold, 16f, 1.5f);
                    break;
                }
            }
            Shot(ctx, "a hidden grove " + (which + 1), c + face * 8.5f + sd * 2f + up * 1.7f, c + up * 1.6f);
        }

        static float R1(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
