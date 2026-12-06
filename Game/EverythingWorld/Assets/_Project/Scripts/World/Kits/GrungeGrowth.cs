using System.Collections.Generic;
using UnityEngine;
using static EverythingWorld.World.PlaceTools;

namespace EverythingWorld.World
{
    /// The Rainwood's forest, grown by rule round everything that was laid out by hand. Beside a road the wood is
    /// young and light: pale alders, mossy bigleaf maples hung with moss, vine maple and salal. A few steps in, the
    /// stands close: tall firs with tiers of drooping boughs, and slender hemlocks with bent tops under them. Furthest
    /// from any road it is old growth: giant red cedars on buttressed roots, great firs, fallen giants turned to
    /// nurse logs. Fern glades open here and there, and the wood thins toward the coast. Only trunks are solid.
    /// New ways through it: the Back Trail, narrow needle paths joining the outer clearings to one another, marked by
    /// foxfire stumps, in places passing under a fallen giant; and three hidden places deep in the old growth, each
    /// down a faint way: the Hollow Cedar, the Nurse Log and the Old Ones.
    public partial class GrungeKit
    {
        const float GrownFar = 240f;
        public static readonly Color Fox = new Color(.3f, 1f, .8f);
        GrowthField grow; MeshKit tk, tl; bool growing; System.Random grng; Material foxM;
        readonly List<Vector3> keepClear = new List<Vector3>();
        readonly List<Vector3> hidden = new List<Vector3>(); readonly List<List<Vector3>> faintWays = new List<List<Vector3>>(); readonly List<List<Vector3>> backTrails = new List<List<Vector3>>();
        readonly Dictionary<(int, int), List<Vector3>> bigOnes = new Dictionary<(int, int), List<Vector3>>();
        readonly List<Vector3> spine = new List<Vector3>(); readonly List<float> rad = new List<float>();
        Material firBark, cedarBark, hemBark, alderBark, mapleBark, snagM, shelfM, trailM, faintM, mossBright;
        Material[] firM, hemM, cedarM, alderM, mapleM, hangM, vineM, salalM;

        float GR(float a, float b) => a + (float)grng.NextDouble() * (b - a);
        static float YawOf(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        void Keep(Vector3 p, float r) => keepClear.Add(new Vector3(p.x, r, p.z));
        bool InKeep(float x, float z, float pad) { foreach (var c in keepClear) { float dx = x - c.x, dz = z - c.z, r = c.y + pad; if (dx * dx + dz * dz < r * r) return true; } return false; }
        void BigOne(float x, float z, float r) { var key = (Mathf.FloorToInt(x / 16f), Mathf.FloorToInt(z / 16f)); if (!bigOnes.TryGetValue(key, out var l)) bigOnes[key] = l = new List<Vector3>(); l.Add(new Vector3(x, r, z)); }
        bool NearBig(float x, float z, float pad)
        {
            int cx = Mathf.FloorToInt(x / 16f), cz = Mathf.FloorToInt(z / 16f);
            for (var i = -1; i <= 1; i++) for (var j = -1; j <= 1; j++)
                if (bigOnes.TryGetValue((cx + i, cz + j), out var l))
                    foreach (var c in l) { float dx = x - c.x, dz = z - c.z, r = c.y + pad; if (dx * dx + dz * dz < r * r) return true; }
            return false;
        }

        /// How thick the growth is at a spot, 0 (open) to 1 (deep wood).
        float Thick(float x, float z)
        {
            if (grow == null) return 0f;
            var edge = grow.Border(x, z); if (edge <= 0f) return 0f;
            var c = grow.Clear(x, z); if (c < 1.6f) return 0f;
            var glade = Mathf.SmoothStep(0f, 1f, (WindMesh.Patch(x, z, .011f, 41f) - .22f) / .14f);
            return Mathf.SmoothStep(0f, 1f, (c - 1.6f) / 7f) * Mathf.Max(glade, Mathf.SmoothStep(0f, 1f, (c - 3.5f) / 7f)) * edge;   // well away from anything laid out by hand, the wood closes in
        }

        /// How old the wood is at a spot, 0 to 1: old growth only well away from every road, in its own patches.
        float Old(float x, float z)
        {
            if (grow == null || grow.Border(x, z) < 1f) return 0f;
            return Mathf.SmoothStep(0f, 1f, (grow.Clear(x, z) - 11f) / 10f) * Mathf.SmoothStep(0f, 1f, (WindMesh.Patch(x, z, .008f, 43f) - .33f) / .12f);
        }

        void GrowthMaterials()
        {
            Material B(float r, float g, float b) => WorldMaterials.Surface(new Color(r, g, b), Surface.Bark);
            Material F(float r, float g, float b) => WorldMaterials.Surface(new Color(r, g, b), Surface.Foliage);
            firBark = B(.25f, .19f, .16f); cedarBark = B(.44f, .26f, .18f); hemBark = B(.2f, .18f, .17f); alderBark = B(.74f, .74f, .7f); mapleBark = B(.3f, .27f, .2f); snagM = B(.52f, .5f, .46f);
            shelfM = WorldMaterials.Surface(new Color(.82f, .74f, .58f), Surface.Wood); mossBright = F(.34f, .48f, .2f);
            trailM = WorldMaterials.Surface(new Color(.4f, .29f, .18f), Surface.Stone); faintM = WorldMaterials.Surface(new Color(.3f, .24f, .17f), Surface.Stone);
            firM = new[] { F(.13f, .24f, .2f), F(.1f, .2f, .19f), F(.16f, .27f, .19f), F(.12f, .22f, .22f) };
            hemM = new[] { F(.14f, .28f, .26f), F(.18f, .31f, .27f), F(.12f, .25f, .25f) };
            cedarM = new[] { F(.27f, .37f, .16f), F(.31f, .41f, .18f), F(.24f, .34f, .17f) };
            alderM = new[] { F(.3f, .42f, .22f), F(.36f, .46f, .24f), F(.27f, .4f, .25f) };
            mapleM = new[] { F(.52f, .54f, .2f), F(.7f, .6f, .2f), F(.42f, .5f, .2f), F(.62f, .58f, .24f) };
            hangM = new[] { F(.44f, .52f, .24f), F(.52f, .58f, .3f) };
            vineM = new[] { F(.42f, .5f, .2f), F(.58f, .54f, .2f), F(.34f, .46f, .22f) };
            salalM = new[] { F(.16f, .3f, .2f), F(.2f, .34f, .2f), F(.24f, .33f, .17f) };
            foxM = new Material(GlowM(Fox, 1.6f)) { name = "Glow foxfire" };
        }

        // ---------------------------------------------------------------- the ways through, the hidden places, the field
        void GrowWays(LandContext ctx, MeshKit mk, MeshKit solid)
        {
var sw = System.Diagnostics.Stopwatch.StartNew(); long tTrails, tHidden, tAmber;
            GrowthMaterials(); grng = new System.Random(1994);
            hidden.Clear(); faintWays.Clear(); backTrails.Clear(); bigOnes.Clear();
            grow = null; var field = new GrowthField(ctx, 40f);
            var c2 = new Vector2(center.x, center.z);
            var memo = new Dictionary<(int, int), float>();
            float Cost(float x, float z)
            {
                var key = (Mathf.RoundToInt(x * 2f), Mathf.RoundToInt(z * 2f)); if (memo.TryGetValue(key, out var known)) return known == 0f && NearPath(x, z, 7f) ? 1.2f : known < 0f ? -1f : 0f;
                var v = Raw(x, z); memo[key] = v < 0f ? -1f : 0f; return v;
            }
            float Raw(float x, float z)
            {
                if (!ctx.IsLand(x, z, 10f) || InRiver(x, z, 8f) || InNoGrass(x, z, 2f) || InFootprint(ctx, x, z, 5f) || InKeep(x, z, 1.5f)) return -1f;
                if (Vector2.Distance(new Vector2(x, z), c2) < 30f) return -1f;
                return NearPath(x, z, 7f) ? 1.2f : 0f;
            }
            // the Back Trail: the outer clearings and places joined to one another, each to the next round the land
            var nodes = new List<(Vector2 at, float r)>();
            foreach (var a in ctx.Artists) { var p = new Vector2(a.x, a.z); if (Vector2.Distance(p, c2) > 110f) nodes.Add((p, Foot(a))); }
            foreach (var (at, r) in PlaceRings) nodes.Add((at, r));
            nodes.Sort((a, b) => Mathf.Atan2(a.at.y - c2.y, a.at.x - c2.x).CompareTo(Mathf.Atan2(b.at.y - c2.y, b.at.x - c2.x)));
            var laid = 0f;
            for (var i = 0; i < nodes.Count && nodes.Count > 2; i++)
            {
                var a = nodes[i]; var b = nodes[(i + 1) % nodes.Count]; var d = Vector2.Distance(a.at, b.at);
                if (d - a.r - b.r < 40f || d > 330f) continue;
                var dir = (b.at - a.at) / d; var from = a.at + dir * (a.r + 1.5f); var to = b.at - dir * (b.r + 1.5f);
                var way = GrowthField.FindWay(ctx, from, to, Cost);
                if (way == null) continue;
                var pts = Trail(ctx, mk, way, 1000 + i, trailM, 1.5f); if (pts == null) continue;
                backTrails.Add(pts); laid += pts.Count * 2f;
            }
            tTrails = sw.ElapsedMilliseconds;
            // three hidden places in the old growth: gentle ground, well away from every road and from each other
            var cands = new List<(float lean, Vector3 p)>();
            for (var x = ctx.MinX; x < ctx.MaxX; x += 14f)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += 14f)
            {
                if (!ctx.IsLand(x, z, 55f) || Cost(x, z) < 0f || NearPath(x, z, 34f) || InFootprint(ctx, x, z, 30f) || InNoGrass(x, z, 25f) || InRiver(x, z, 14f) || OnBluff(x, z, 12f)) continue;
                var lean = GrowthField.Lean(ctx, x, z, 9f); if (lean > 2.4f) continue;
                cands.Add((lean, ctx.OnGround(x, z)));
            }
            cands.Sort((a, b) => a.lean.CompareTo(b.lean));
            foreach (var (_, p) in cands)
            {
                if (hidden.Count >= 3) break;
                var ok = true; foreach (var h in hidden) if ((h - p).sqrMagnitude < 210f * 210f) ok = false;
                if (!ok) continue;
                Vector3 join = p; var bd = float.MaxValue; foreach (var (q, _) in walkPoints) { var dd = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z); if (dd < bd) { bd = dd; join = q; } }
                if (bd > 95f * 95f) continue;
                var way = GrowthField.FindWay(ctx, new Vector2(join.x, join.z), new Vector2(p.x, p.z), Cost, 3f, 2.6f, 6f);
                if (way == null) continue;
                var pts = Trail(ctx, mk, way, 2000 + hidden.Count, faintM, .8f); if (pts == null) continue;
                hidden.Add(p); faintWays.Add(pts);
            }
            tHidden = sw.ElapsedMilliseconds;
            AmberWays(ctx, Cost, cands);
            tAmber = sw.ElapsedMilliseconds;
            // the field of clear ground: roads, trails, places, clearings, the river, whatever the old forest left lying
            foreach (var (p, w) in walkPoints)
            {
                if (w >= 2000) field.Stamp(p.x, p.z, .7f, 2.2f, .6f);
                else if (w >= 1000) field.Stamp(p.x, p.z, .9f, 1.25f);
                else field.Stamp(p.x, p.z, 1.8f);
            }
            foreach (var c in noGrass) field.Stamp(c.x, c.z, c.y + 1.5f);
            foreach (var c in keepClear) field.Stamp(c.x, c.z, c.y + .8f);
            foreach (var a in ctx.Artists) field.Stamp(a.x, a.z, Foot(a) + 3f);
            field.Stamp(center.x, center.z, 25f);
            for (var i = 0; i < river2.Count; i++) field.Stamp(river2[i].x, river2[i].y, RiverW / 2f + 2.2f);
            if (hasBluff)
            {
                field.Stamp(pool2.x, pool2.y, 16f);
                for (var t = 0f; t <= 1f; t += .06f) { var q = Vector2.Lerp(c2, lip2, t); field.Stamp(q.x, q.y, 9f); }   // the falls stay in view from where you arrive
            }
            foreach (var h in hidden) field.Stamp(h.x, h.z, 6f);
            if (hasAmber) { field.Stamp(amberSource.x, amberSource.z, 8f); field.Stamp(amberPool.x, amberPool.z, 12.5f); }
            grow = field; life.enclosed = p => GrowthField.Enclosed(Thick, p);
            Debug.Log($"The Grunge Rainwood timing: trails {tTrails} ms, hidden places {tHidden - tTrails} ms, amber ways {tAmber - tHidden} ms, field {sw.ElapsedMilliseconds - tAmber} ms");
            Debug.Log($"The Grunge Rainwood: the Back Trail has {backTrails.Count} stretches ({laid:0} m), {hidden.Count} hidden places in the old growth");
        }

        List<Vector3> Trail(LandContext ctx, MeshKit mk, List<Vector2> way, int id, Material m, float w)
        {
            var thin = new List<Vector2>(); for (var i = 0; i < way.Count; i++) if (i == 0 || i == way.Count - 1 || i % 2 == 0) thin.Add(way[i]);
            var pts = Smooth(ctx, thin, false, 2f, 3f); pts.RemoveAll(p => InRiver(p.x, p.z, 1.5f)); if (pts.Count < 5) return null;
            Strip(mk, pts, m, w, .05f, ctx); foreach (var p in pts) Remember(p, id);
            return pts;
        }

        // ---------------------------------------------------------------- the growth
        void GrowWood(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            if (grow == null) return;
            tk = new MeshKit(); tl = new MeshKit(); var up = Vector3.up; var sw = System.Diagnostics.Stopwatch.StartNew();
            int firs = 0, hemlocks = 0, cedars = 0, greatFirs = 0, alders = 0, maples = 0, snags = 0, nurse = 0, vines = 0, salal = 0, arches = 0, stumps = 0;
            AmberPlaces(ctx, mk, solid);
            // where a trail runs through deep wood, a fallen giant leans across it
            var archAt = new List<Vector3>();
            foreach (var pts in backTrails)
            {
                if (archAt.Count >= 5 || pts.Count < 30) continue;
                var i = pts.Count / 2; var p = pts[i]; var dir = pts[i + 2] - pts[i - 2]; dir.y = 0; dir.Normalize(); var sd = Vector3.Cross(up, dir);
                if (Thick(p.x + sd.x * 9f, p.z + sd.z * 9f) < .5f || Thick(p.x - sd.x * 9f, p.z - sd.z * 9f) < .5f || GrowthField.Lean(ctx, p.x, p.z, 8f) > 2.6f) continue;
                var near = false; foreach (var o in archAt) if ((o - p).sqrMagnitude < 140f * 140f) near = true;
                if (near) continue;
                archAt.Add(p); Arch(ctx, mk, solid, p, dir, arches++);
            }
            // the hidden places (their own giants stand first, so the wood grows round them)
            for (var i = 0; i < hidden.Count; i++)
            {
                var way = faintWays[i]; var wayIn = way[Mathf.Max(0, way.Count - 6)];
                if (i % 3 == 0) HollowCedar(ctx, mk, solid, hidden[i], wayIn); else if (i % 3 == 1) NurseLog(ctx, mk, solid, hidden[i], wayIn); else OldOnes(ctx, mk, solid, hidden[i], wayIn);
            }
            // old growth: giants, widely spaced, and now and then one that has fallen
            const float gc = 13f; var shown = 0;
            for (var x = ctx.MinX; x < ctx.MaxX; x += gc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += gc)
            {
                float px = x + GR(0f, gc), pz = z + GR(0f, gc); var roll = GR(0f, 1f); var kind = GR(0f, 1f); var size = GR(0f, 1f);
                var old = Old(px, pz); if (old < .45f || roll > old * .8f || Thick(px, pz) < .5f) continue;
                if (!ctx.IsLand(px, pz, 25f) || GrowthField.Lean(ctx, px, pz, 3f) > 2.4f || NearBig(px, pz, 6f)) continue;
                var p = ctx.OnGround(px, pz);
                if (kind < .56f) { Cedar(p, .9f + size * .22f, cedars, solid); BigOne(px, pz, 2.4f); cedars++; if (cedars % 5 != 0) Seam(ctx, p, 1.35f * (.9f + size * .22f), GR(5f, 10f), Vein(px, pz)); if (shown < 2 && cedars % 9 == 4) { shown++; Shot(ctx, "under the old cedars " + shown, ctx.OnGround(px + 9f, pz + 4f) + up * 1.6f, p + up * 10f); } }
                else if (kind < .76f) { Fir(p, 1.55f + size * .3f, greatFirs, solid); BigOne(px, pz, 1.6f); greatFirs++; if (greatFirs % 2 == 0) Seam(ctx, p, .3f * (1.55f + size * .3f) + .08f, GR(4f, 8f), Vein(px, pz)); }
                else if (GrowthField.Lean(ctx, px, pz, 10f) < 3.4f) { Fallen(ctx, solid, p, GR(0f, 180f), GR(18f, 26f), GR(.95f, 1.3f)); nurse++; }
            }
            // the trees
            const float cell = 5f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += cell)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += cell)
            {
                float px = x + GR(0f, cell), pz = z + GR(0f, cell); var roll = GR(0f, 1f); var kind = GR(0f, 1f); var size = GR(0f, 1f);
                var th = Thick(px, pz); if (th < .12f || roll > th * .92f) continue;
                if (!ctx.IsLand(px, pz, 8f) || GrowthField.Lean(ctx, px, pz, 1.5f) > 2.6f || NearBig(px, pz, 2.2f)) continue;
                var p = ctx.OnGround(px, pz); var c = grow.Clear(px, pz); var tone = WindMesh.Pick(WindMesh.Patch(px, pz, .03f, 46f), 3);
                if (c < 8.5f)
                {
                    // the fringe, where the light gets in
                    if (kind < .5f || c < 4f) { Alder(p, .8f + size * .5f, tone, solid); alders++; }
                    else if (kind < .74f) { Maple(p, .85f + size * .4f, tone, solid); maples++; }
                    else { Hemlock(p, .7f + size * .35f, tone, solid); hemlocks++; }
                    continue;
                }
                if (kind > .965f) { Snag(mk, p, solid, snags++); continue; }
                var stand = WindMesh.Patch(px, pz, .015f, 44f); var old = Old(px, pz);
                if (stand < .56f) { Fir(p, .8f + size * .42f + old * .25f, tone, solid); firs++; if (old > .25f && kind < .16f) Seam(ctx, p, .3f * (.8f + size * .42f + old * .25f) + .08f, GR(2.5f, 5f), Vein(px, pz)); }
                else { Hemlock(p, .85f + size * .5f + old * .2f, tone, solid); hemlocks++; }
            }
            // the understorey: vine maple and salal, most where the light gets in
            var real = (tk, tl); var tu = new MeshKit(); tk = tu; tl = tu;   // the small plants are their own mesh, drawn only near you
            const float sc = 3f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += sc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += sc)
            {
                float px = x + GR(0f, sc), pz = z + GR(0f, sc); var roll = GR(0f, 1f); var s = GR(.8f, 1.5f);
                var th = Thick(px, pz); if (th < .05f) continue;
                var c = grow.Clear(px, pz); var want = c < 10f ? .62f : .52f; if (roll > want) continue;
                if (!ctx.IsLand(px, pz, 6f) || InNoGrass(px, pz, .5f) || NearBig(px, pz, .8f)) continue;
                var p = ctx.OnGround(px, pz); var tone = WindMesh.Pick(WindMesh.Patch(px, pz, .04f, 47f), 3);
                if (WindMesh.Patch(px, pz, .05f, 45f) > .62f) { VineMaple(p, s, tone); vines++; }
                else
                {
                    tl.Blob(salalM[tone], p + up * s * .3f, new Vector3(s * .95f, s * .5f, s * .95f), grng, .34f);
                    tl.Blob(salalM[(tone + 1) % 3], p + new Vector3(GR(-.7f, .7f), .5f, GR(-.7f, .7f)) * s, new Vector3(s * .6f, s * .38f, s * .6f), grng, .34f);
                    salal++;
                }
            }
            (tk, tl) = real;
            // foxfire: stumps beside the Back Trail, and a glowing branch every few steps of the faint ways
            foreach (var pts in backTrails)
                for (var i = 7; i < pts.Count - 2; i += 11)
                {
                    var d = pts[i + 1] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * ((i / 11) % 2 == 0 ? 1.7f : -1.7f);
                    if (NearBig(pts[i].x + sd.x, pts[i].z + sd.z, 1f)) continue;
                    FoxStump(ctx, mk, solid, pts[i] + sd); stumps++;
                }
            foreach (var pts in faintWays)
                for (var i = 2; i < pts.Count - 2; i += 3)
                {
                    var d = pts[i + 1] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * (i % 2 == 0 ? .95f : -.95f); var q = ctx.OnGround(pts[i].x + sd.x, pts[i].z + sd.z);
                    mk.Prism(hemBark, q + up * .1f - d * .6f, d + up * .08f, .09f, 1.2f, 5);
                    for (var k = 0; k < 3; k++) Grown.Pad(mk, foxM, q + up * .2f + d * (k * .38f - .4f), new Vector3(.13f, .03f, .1f), k * 50f);
                    if (i % 2 == 0) halos.Add(q + up * .6f, .45f, Fox, .6f);
                }
            // photos: along the Back Trail, and a road through the wood
            for (var i = 0; i < backTrails.Count && i < 4; i++) { var pts = backTrails[i]; var k = pts.Count / 3; Shot(ctx, "on the back trail " + (i + 1), pts[k] + up * 1.6f, pts[Mathf.Min(pts.Count - 1, k + 7)] + up * 2.4f); }
            var roadShots = 0;
            for (var i = 40; i + 8 < walkPoints.Count && roadShots < 3; i += 170) { var (p, w) = walkPoints[i]; var (q, w2) = walkPoints[i + 8]; if (w != w2 || w < 2 || w >= 400) continue; roadShots++; Shot(ctx, "the road through the wood " + roadShots, p + up * 1.65f, q + up * 3f); }
            // the wood is its own set of meshes, drawn only out to GrownFar: beyond that it is behind nearer trees and the mist
            foreach (var go in new[] { tk.Build("Rainwood trunks", ctx.Root, false), tl.Build("Rainwood boughs", ctx.Root, false) }) if (go != null) go.AddComponent<CullFar>().far = GrownFar;
            var under = tu.Build("Soft rainwood undergrowth", ctx.Root, false); if (under != null) under.AddComponent<CullFar>().far = 110f;
            Debug.Log($"Soft rainwood undergrowth: {tu.VertexCount / 3} triangles, drawn out to 110 m");
            var tGrown = sw.ElapsedMilliseconds;
            am.Build("Rainwood amber", ctx.Root, false);
            Debug.Log($"The Grunge Rainwood: the amber {(hasAmber ? "runs " + amberRun.Count * 2 + " m from the Heartwood to the Amber Pool" : "found no way to run")}, {seams} old trees weep it");
            Debug.Log($"The Grunge Rainwood timing: growing {tGrown} ms, building meshes {sw.ElapsedMilliseconds - tGrown} ms");
            Debug.Log($"The Grunge Rainwood: the wood's meshes: {tk.VertexCount / 3 + tl.VertexCount / 3} triangles in all, drawn out to {GrownFar:0} m");
            Debug.Log($"The Grunge Rainwood grew {firs} firs, {hemlocks} hemlocks, {cedars} giant cedars, {greatFirs} great firs, {alders} alders, {maples} maples, {snags} snags, {nurse} nurse logs, {vines} vine maples, {salal} salal, {arches} fallen giants over the trail, {stumps} foxfire stumps");
        }

        // ---------------------------------------------------------------- the trees
        /// A Douglas fir: a straight dark trunk flared at the root, bare low down with a dead stub or two, then tiers
        /// of drooping boughs to a pointed top.
        void Fir(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 24f * s; var r0 = .3f * s + .08f;
            var drift = new Vector3(GR(-1f, 1f), 0, GR(-1f, 1f)) * (.012f * h); var top = p + up * h + drift * 2.2f;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .6f); rad.Add(r0 * 1.8f);
            spine.Add(p + up * 1.2f); rad.Add(r0 * 1.05f);
            spine.Add(p + up * h * .45f + drift); rad.Add(r0 * .72f);
            spine.Add(top - up * h * .04f); rad.Add(r0 * .14f);
            Grown.Tube(tk, firBark, spine, rad, 6, false);
            if (solid != null) solid.Box(firBark, p + up * 1.3f, new Vector3(r0 * 2.1f + .12f, 3f, r0 * 2.1f + .12f));
            const int tiers = 6;
            for (var k = 0; k < tiers; k++)
            {
                var t = k / (tiers - 1f); var y = h * (.36f + .52f * t) + GR(-.4f, .4f); var c = Vector3.Lerp(p, top, y / h);
                Grown.Skirt(tl, firM[(tone + k % 2) % firM.Length], c, Mathf.Lerp(4.4f, 1.35f, t) * s * GR(.9f, 1.1f), h * .12f, Mathf.Lerp(1.7f, .5f, t) * s, k < 3 ? 5 : 4, GR(0f, 6.28f), grng);
            }
            tl.Cone(firM[tone % firM.Length], top - up * h * .11f, .85f * s, h * .13f, 5, GR(0f, 60f));
            for (var k = 0; k < 2; k++) { var d = (Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward - up * .25f).normalized; tk.Prism(firBark, p + up * h * GR(.14f, .3f), d, .07f * s, GR(1f, 2.2f) * s, 4, .3f, 0f, false); }
        }

        /// A western hemlock: slender, boughs low and hanging, its top bent over.
        void Hemlock(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 14f * s; var r0 = .16f * s + .05f;
            var bend = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward; var top = p + up * h * .96f + bend * .9f * s;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .5f); rad.Add(r0 * 1.6f);
            spine.Add(p + up * h * .4f); rad.Add(r0 * .8f);
            spine.Add(p + up * h * .9f + bend * .15f * s); rad.Add(r0 * .22f);
            spine.Add(top); rad.Add(r0 * .08f);
            Grown.Tube(tk, hemBark, spine, rad, 5, false);
            if (solid != null) solid.Box(hemBark, p + up * 1.3f, new Vector3(r0 * 2.1f + .12f, 3f, r0 * 2.1f + .12f));
            const int tiers = 5;
            for (var k = 0; k < tiers; k++)
            {
                var t = k / (tiers - 1f); var y = h * (.24f + .6f * t) + GR(-.3f, .3f);
                Grown.Skirt(tl, hemM[(tone + k) % hemM.Length], p + up * y, Mathf.Lerp(3f, .8f, t) * s * GR(.9f, 1.1f), h * .13f, Mathf.Lerp(1.5f, .6f, t) * s, 3 + k % 2, GR(0f, 6.28f), grng);
            }
            Grown.Pad(tl, hemM[tone % hemM.Length], top - up * .2f * s, new Vector3(.5f, .3f, .5f) * s, GR(0f, 90f), 20f);
        }

        /// A giant red cedar: a huge fluted trunk on buttress roots, the crown starting high, boughs hanging heavy,
        /// moss on the roots and trailing from the boughs, and a dead silver spike for a top.
        void Cedar(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 40f * s; var r0 = 1.35f * s; var drift = new Vector3(GR(-1f, 1f), 0, GR(-1f, 1f)) * .5f;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .7f); rad.Add(r0 * 1.7f);
            spine.Add(p + up * 1.7f); rad.Add(r0 * 1.12f);
            spine.Add(p + up * h * .3f + drift); rad.Add(r0 * .86f);
            spine.Add(p + up * h * .62f + drift * 1.6f); rad.Add(r0 * .56f);
            spine.Add(p + up * h * .84f + drift * 2f); rad.Add(r0 * .2f);
            Grown.Tube(tk, cedarBark, spine, rad, 9);
            var yaw = GR(0f, 60f);
            for (var k = 0; k < 6; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * 60f + GR(-12f, 12f), 0) * Vector3.forward; var sd = Vector3.Cross(up, o); var reach = r0 * GR(2.1f, 2.9f);
                Vector3 g = p + o * reach - up * .6f, l = p + o * r0 * .9f + sd * r0 * .5f - up * .6f, r = p + o * r0 * .9f - sd * r0 * .5f - up * .6f, t = p + o * r0 * .95f + up * r0 * GR(2.4f, 3.4f);
                tk.Tri(cedarBark, g, l, t, p + up); tk.Tri(cedarBark, g, r, t, p + up);
                if (k % 2 == 0) tl.Blob(mossBright, Vector3.Lerp(g, t, .3f) + up * .05f, new Vector3(r0 * .4f, r0 * .22f, r0 * .5f), grng, .3f);
            }
            if (solid != null) solid.Box(cedarBark, p + up * 1.5f, new Vector3(r0 * 2.2f, 3.4f, r0 * 2.2f), Quaternion.Euler(0, yaw, 0));
            const int tiers = 6; var top = p + up * h * .84f + drift * 2f;
            for (var k = 0; k < tiers; k++)
            {
                var t = k / (tiers - 1f); var y = h * (.44f + .38f * t); var c = Vector3.Lerp(p, top, y / (h * .84f)); var r = Mathf.Lerp(6.6f, 2.2f, t) * s * GR(.9f, 1.1f); var droop = Mathf.Lerp(3.2f, 1f, t) * s;
                Grown.Skirt(tl, cedarM[(tone + k) % cedarM.Length], c, r, h * .1f, droop, 5, GR(0f, 6.28f), grng);
                if (k < 2) for (var j = 0; j < 3; j++) { var a = GR(0f, 6.28f); Grown.Strand(tl, hangM[j % 2], c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r * .6f - up * droop * .5f, GR(1.4f, 3f), .16f, a); }
            }
            tk.Prism(snagM, top - up * .3f, up + drift * .05f, .17f * s, h * .14f, 5, .12f);
        }

        /// A red alder: a slim pale trunk with a bow in it and a light open crown. Pale enough to catch the road lamps.
        void Alder(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 11f * s; var r0 = .2f * s; var bow = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * s;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .5f); rad.Add(r0 * 1.5f);
            spine.Add(p + up * h * .3f + bow * .5f); rad.Add(r0 * .85f);
            spine.Add(p + up * h * .62f + bow * .9f); rad.Add(r0 * .6f);
            spine.Add(p + up * h * .9f + bow * .6f); rad.Add(r0 * .25f);
            Grown.Tube(tk, alderBark, spine, rad, 5, false);
            if (solid != null) solid.Box(alderBark, p + up * 1.3f + bow * .12f, new Vector3(r0 * 2.2f + .14f, 3f, r0 * 2.2f + .14f));
            var fork = p + up * h * .6f + bow * .88f;
            for (var k = 0; k < 4; k++)
            {
                var o = Quaternion.Euler(0, k * 90f + GR(-30f, 30f), 0) * Vector3.forward * GR(.9f, 1.7f) * s; var c = fork + o + up * h * (.06f + .09f * k);
                if (k < 2) tk.Prism(alderBark, fork, c - fork, r0 * .4f, (c - fork).magnitude, 4, .5f, 0f, false);
                tl.Blob(alderM[(tone + k) % alderM.Length], c, new Vector3(GR(1.5f, 2.1f), GR(1f, 1.4f), GR(1.5f, 2.1f)) * s, grng, .32f);
            }
        }

        /// A bigleaf maple: a short stout mossy trunk, great limbs arching out with moss cushions on top and moss
        /// hanging under them, and broad yellow-green crowns: the brightest thing in the wood.
        void Maple(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var lean = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * .5f * s; var fork = p + up * 3.2f * s + lean;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .5f); rad.Add(.8f * s);
            spine.Add(p + up * 1f + lean * .25f); rad.Add(.46f * s);
            spine.Add(fork); rad.Add(.4f * s);
            Grown.Tube(tk, mapleBark, spine, rad, 6);
            if (solid != null) solid.Box(mapleBark, p + up * 1.3f + lean * .3f, new Vector3(.95f * s + .15f, 3f, .95f * s + .15f));
            var n = 3 + grng.Next(2); var yaw = GR(0f, 360f);
            for (var k = 0; k < n; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * 360f / n + GR(-20f, 20f), 0) * Vector3.forward;
                var d1 = (o + up * .7f).normalized; var l1 = GR(2.6f, 3.6f) * s; var mid = fork + d1 * l1; var d2 = (o * .45f + up).normalized; var l2 = GR(2.4f, 3.2f) * s; var end = mid + d2 * l2;
                tk.Prism(mapleBark, fork - d1 * .2f, d1, .2f * s, l1 + .25f, 5, .7f, 0f, false); tk.Prism(mapleBark, mid - d2 * .1f, d2, .14f * s, l2, 4, .4f, 0f, false);
                Grown.Pad(tl, mossBright, fork + d1 * l1 * .55f + up * .2f * s, new Vector3(.3f * s, .1f, l1 * .42f), YawOf(o), -Mathf.Asin(d1.y) * Mathf.Rad2Deg);
                for (var j = 0; j < 2; j++) Grown.Strand(tl, hangM[(k + j) % 2], fork + d1 * l1 * GR(.35f, .95f) - up * .12f * s, GR(.7f, 1.7f) * s, .1f, GR(0f, 6f));
                tl.Blob(mapleM[(tone + k) % mapleM.Length], end + up * .6f * s, new Vector3(GR(2.3f, 3f), GR(1.4f, 1.8f), GR(2.3f, 3f)) * s, grng, .3f);
            }
            tl.Blob(mapleM[tone % mapleM.Length], fork + up * 4.6f * s, new Vector3(2.6f, 1.6f, 2.6f) * s, grng, .3f);
        }

        /// A snag: a dead silver trunk broken off, a stub or two, bracket fungus up its side (now and then foxfire).
        void Snag(MeshKit mk, Vector3 p, MeshKit solid, int n)
        {
            var up = Vector3.up; var h = GR(7f, 16f); var r0 = GR(.3f, .5f); var lean = new Vector3(GR(-.06f, .06f), 0, GR(-.06f, .06f)) * h;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .5f); rad.Add(r0 * 1.6f);
            spine.Add(p + up * 1.2f); rad.Add(r0);
            spine.Add(p + up * h + lean); rad.Add(r0 * .62f);
            Grown.Tube(tk, snagM, spine, rad, 6, false);
            tk.Cone(snagM, p + up * (h - .05f) + lean + new Vector3(r0 * .25f, 0, 0), r0 * .5f, GR(.8f, 1.8f), 4, GR(0f, 80f));
            if (solid != null) solid.Box(snagM, p + up * 1.3f, new Vector3(r0 * 2.1f + .12f, 3f, r0 * 2.1f + .12f));
            for (var k = 0; k < 2; k++) { var d = (Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward + up * .2f).normalized; tk.Prism(snagM, p + up * h * GR(.45f, .85f), d, .08f, GR(.8f, 1.8f), 4, .3f, 0f, false); }
            var glow = n % 4 == 1; var a0 = GR(0f, 360f);
            for (var k = 0; k < 3; k++)
            {
                var o = Quaternion.Euler(0, a0 + k * 35f, 0) * Vector3.forward; var q = p + up * (1.1f + k * .55f) + o * r0 * 1.02f;
                Grown.Pad(glow ? mk : tk, glow ? foxM : shelfM, q + o * .16f, new Vector3(.3f, .05f, .22f), YawOf(o));
            }
            if (glow) { var o = Quaternion.Euler(0, a0 + 35f, 0) * Vector3.forward; halos.Add(p + up * 1.7f + o * (r0 + .8f), 1.1f, Fox, .6f); }
        }

        /// Vine maple: a few pale arching stems you can see, each carrying a rounded clump of bright leaves, with
        /// a low clump at the foot so it stands on the ground.
        void VineMaple(Vector3 p, float s, int tone)
        {
            var up = Vector3.up; var yaw = GR(0f, 360f);
            tl.Blob(vineM[tone % vineM.Length], p + up * .35f * s, new Vector3(.75f, .45f, .75f) * s, grng, .34f);
            for (var k = 0; k < 3; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * 120f + GR(-25f, 25f), 0) * Vector3.forward; var d = (up + o * GR(.35f, .7f)).normalized; var len = GR(1.3f, 2.3f) * s;
                tk.Prism(alderBark, p - up * .1f, d, .075f, len, 4, .5f, 0f, false);
                tl.Blob(vineM[(tone + k) % vineM.Length], p + d * (len + .2f * s), new Vector3(GR(.6f, .85f), GR(.38f, .5f), GR(.6f, .85f)) * s, grng, .34f);
            }
        }

        /// A fallen giant gone to a nurse log: moss along its back, a young hemlock or two growing out of it.
        void Fallen(LandContext ctx, MeshKit solid, Vector3 at, float yaw, float len, float r)
        {
            var up = Vector3.up; var d = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var a = ctx.OnGround(at.x - d.x * len / 2f, at.z - d.z * len / 2f) + up * r * .72f; var b = ctx.OnGround(at.x + d.x * len / 2f, at.z + d.z * len / 2f) + up * r * .5f;
            var along = (b - a).normalized; var l = Vector3.Distance(a, b);
            tk.Prism(cedarBark, a, along, r, l, 8, .68f);
            tk.Prism(hemBark, a - along * .45f, along, r * 1.9f, .5f, 7, .85f);
            for (var k = 0; k < 5; k++) { var t = .12f + k * .19f; Grown.Pad(tl, mossBright, Vector3.Lerp(a, b, t) + up * r * (1f - t * .32f) * .93f, new Vector3(r * .6f, .12f, l * .09f), YawOf(along), -Mathf.Asin(along.y) * Mathf.Rad2Deg); }
            for (var k = 0; k < 2; k++) { var t = GR(.25f, .8f); Hemlock(Vector3.Lerp(a, b, t) + up * r * (1f - t * .32f) * .8f, GR(.3f, .5f), k, null); }
            solid.Box(cedarBark, (a + b) / 2f, new Vector3(r * 1.7f, r * 1.7f, l), Quaternion.LookRotation(along));
            for (var t = 0f; t <= 1f; t += .12f) { var q = Vector3.Lerp(a, b, t); BigOne(q.x, q.z, r + .9f); }
        }

        /// A fallen giant leaning across the trail, caught in the fork of a great fir: you walk under it.
        void Arch(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 p, Vector3 dir, int n)
        {
            var up = Vector3.up; var sd = Vector3.Cross(up, dir) * (n % 2 == 0 ? 1f : -1f);
            var a = ctx.OnGround(p.x + sd.x * 8.5f, p.z + sd.z * 8.5f) + up * .35f; var foot = ctx.OnGround(p.x - sd.x * 6f, p.z - sd.z * 6f);
            Fir(foot, 1.4f, n, solid); BigOne(foot.x, foot.z, 1.4f);
            var b = foot + up * 6.4f + sd * .5f; b.y = Mathf.Max(b.y, p.y + 6f); var along = (b - a).normalized; var len = Vector3.Distance(a, b);
            tk.Prism(firBark, a - along * 1.3f, along, .66f, len + 1.7f, 7, .62f);
            tk.Prism(hemBark, a - along * 1.7f, along, 1.7f, .45f, 7, .85f);
            for (var k = 0; k < 4; k++) Grown.Pad(tl, mossBright, Vector3.Lerp(a, b, .2f + k * .2f) + up * .6f, new Vector3(.5f, .1f, 1.3f), YawOf(along), -Mathf.Asin(along.y) * Mathf.Rad2Deg);
            for (var k = 0; k < 7; k++) Grown.Strand(tl, hangM[k % 2], Vector3.Lerp(a, b, .4f + k * .06f) - up * .5f, GR(.35f, .8f), .09f, k);
            var under = Vector3.Lerp(a, b, .56f) - up * .62f;
            for (var k = 0; k < 3; k++) Grown.Pad(mk, foxM, under + along * (k * .5f - .5f) + dir * (k % 2 == 0 ? .3f : -.3f), new Vector3(.22f, .04f, .16f), k * 40f);
            halos.Add(under - up * .7f, 1.3f, Fox, .6f);
            solid.Box(firBark, a + along * len * .16f, new Vector3(1.3f, 1.3f, len * .34f), Quaternion.LookRotation(along));
            for (var t = 0f; t <= .5f; t += .1f) { var q = Vector3.Lerp(a, b, t); BigOne(q.x, q.z, 1.5f); }
            Shot(ctx, "under a fallen giant " + (n + 1), p - dir * 9f + up * 1.6f, p + up * 3.2f);
        }

        /// An old mossy stump by the trail with foxfire brackets glowing up its side.
        void FoxStump(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at)
        {
            var up = Vector3.up; var g = ctx.OnGround(at.x, at.z); var r = GR(.28f, .42f); var h = GR(.5f, 1.1f); var a0 = GR(0f, 360f);
            mk.Prism(firBark, g - up * .3f, up, r, h + .3f, 7, .85f); Grown.Pad(mk, mossBright, g + up * (h + .03f), new Vector3(r * .8f, .07f, r * .8f), a0);
            for (var k = 0; k < 3; k++) { var o = Quaternion.Euler(0, a0 + k * 70f, 0) * Vector3.forward; Grown.Pad(mk, foxM, g + up * h * (.3f + .25f * k) + o * (r + .12f), new Vector3(.2f, .035f, .15f), YawOf(o)); }
            halos.Add(g + up * (h + .5f), .6f, Fox, .55f);
            solid.Box(firBark, g + up * h / 2f, new Vector3(r * 1.9f, h, r * 1.9f));
        }

        // ---------------------------------------------------------------- the hidden places
        /// The Hollow Cedar: the biggest tree in the wood, hollow at the foot, a cleft to walk in by, a lantern and a
        /// stool inside.
        void HollowCedar(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face); const float R0 = 3.4f; var yaw0 = YawOf(face);
            noGrass.Add(new Vector3(c.x, 3.3f, c.z)); BigOne(c.x, c.z, 5f);
            for (var k = 0; k < 16; k++)
            {
                var d = Quaternion.Euler(0, yaw0 + (k + .5f) * 22.5f, 0) * Vector3.forward; var door = k == 0 || k == 15;
                var q = ctx.OnGround(c.x + d.x * R0, c.z + d.z * R0); var lean = (up * 9.5f - d * 1.1f).normalized;
                if (door) { tk.Prism(cedarBark, new Vector3(q.x, c.y + 4.3f, q.z) - d * .5f, lean, .85f, 5.6f, 6, .8f); continue; }
                tk.Prism(cedarBark, q - up * .7f, lean, .82f, 10.4f, 6, .74f);
                solid.Box(cedarBark, q + up * 2.1f - d * .2f, new Vector3(1.5f, 4.8f, 1.3f), Quaternion.LookRotation(d));
                if (k == 1 || k == 14) for (var j = 0; j < 3; j++) Grown.Pad(mk, foxM, q + up * (1.1f + j * .5f) + d * .95f, new Vector3(.26f, .04f, .18f), YawOf(d));
                if (k % 3 == 0) Grown.Pad(tl, mossBright, q + d * 1.1f + up * .5f, new Vector3(.9f, .14f, .7f), YawOf(d), 30f);
            }
            tk.Cone(WorldMaterials.Solid(new Color(.07f, .05f, .04f)), c + up * 8.2f, 3f, 1.6f, 10);
            spine.Clear(); rad.Clear();
            spine.Add(c + up * 8.6f); rad.Add(2.8f); spine.Add(c + up * 16f); rad.Add(2f); spine.Add(c + up * 26f); rad.Add(1.25f); spine.Add(c + up * 34f); rad.Add(.45f);
            Grown.Tube(tk, cedarBark, spine, rad, 10);
            for (var k = 0; k < 6; k++) { var t = k / 5f; Grown.Skirt(tl, cedarM[k % cedarM.Length], c + up * (15f + t * 16f), Mathf.Lerp(8.6f, 3f, t), 3.6f, Mathf.Lerp(3.6f, 1.2f, t), 5, GR(0f, 6.28f), grng); }
            tk.Prism(snagM, c + up * 33.6f, up, .22f, 6f, 5, .12f);
            // inside: a stool, a lantern on a wire
            var seat = c - face * 1.1f; seat.y = ctx.Ground(seat.x, seat.z);
            mk.Prism(firBark, seat - up * .2f, up, .38f, .68f, 8); mk.Prism(shelfM, seat + up * .47f, up, .34f, .03f, 8);
            solid.Box(firBark, seat + up * .25f, new Vector3(.7f, .5f, .7f));
            Interact.Seat(life.transform, seat + up * .52f, face, "Sit inside the old cedar");
            var lan = c + up * 2.7f + sd * .9f;
            mk.Box(dark, lan + up * 2.2f, new Vector3(.02f, 4.2f, .02f)); mk.Box(metal, lan + up * .2f, new Vector3(.3f, .05f, .3f)); mk.Box(GlowM(Lamp, 2.6f), lan, new Vector3(.24f, .34f, .24f)); mk.Box(metal, lan - up * .2f, new Vector3(.3f, .05f, .3f));
            halos.Add(lan, 1.2f, Lamp, .8f); ArtistBits.PointLight(ctx.Root, lan - up * .3f, Lamp, 10f, 1.7f);
            halos.Add(c + face * (R0 + 1.6f) + up * 2f, .8f, Fox, .5f);
            Shot(ctx, "the hollow cedar", c + face * 13f + sd * 3f + up * 1.7f, c + up * 4.5f);
            Shot(ctx, "inside the hollow cedar", c - face * 1.6f + up * 1.55f, c + face * 7f + up * 1.7f);
        }

        /// The Nurse Log: a colossal fallen cedar with a row of young trees growing along its back and foxfire all
        /// down its side; a sawn round to sit on in its glow.
        void NurseLog(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var d = Vector3.Cross(up, face); const float R0 = 1.8f, Len = 30f;
            var mid = c - face * 3.2f;
            var a = ctx.OnGround(mid.x - d.x * Len / 2f, mid.z - d.z * Len / 2f) + up * R0 * .75f; var b = ctx.OnGround(mid.x + d.x * Len / 2f, mid.z + d.z * Len / 2f) + up * R0 * .5f;
            var along = (b - a).normalized; var l = Vector3.Distance(a, b);
            tk.Prism(cedarBark, a, along, R0, l, 10, .7f); tk.Prism(hemBark, a - along * .6f, along, R0 * 1.9f, .7f, 9, .85f);
            for (var k = 0; k < 6; k++) { var o = Quaternion.AngleAxis(k * 60f + 20f, along) * up; tk.Prism(hemBark, a - along * .5f + o * R0 * 1.4f, (o - along * .3f).normalized, .22f, GR(1.4f, 2.6f), 4, .2f); }
            solid.Box(cedarBark, (a + b) / 2f, new Vector3(R0 * 1.75f, R0 * 1.75f, l), Quaternion.LookRotation(along));
            for (var t = 0f; t <= 1f; t += .08f) { var q = Vector3.Lerp(a, b, t); BigOne(q.x, q.z, R0 + 1f); }
            for (var k = 0; k < 6; k++)
            {
                var t = .1f + k * .15f; var top = Vector3.Lerp(a, b, t) + up * R0 * (1f - t * .3f) * .9f;
                Hemlock(top - up * .2f, .34f + (k * 7 % 4) * .09f, k, null);
                Grown.Pad(tl, mossBright, top + along * 1.2f, new Vector3(R0 * .55f, .14f, 1.6f), YawOf(along));
            }
            for (var k = 0; k < 15; k++)
            {
                var t = .06f + k * .062f; var rr = R0 * (1f - t * .3f); var q = Vector3.Lerp(a, b, t) + face * rr * .96f + up * GR(-.5f, .5f) * rr;
                Grown.Pad(mk, foxM, q + face * .12f, new Vector3(.3f, .045f, .2f), YawOf(face));
                if (k % 3 == 1) halos.Add(q + face * .8f, .7f, Fox, .6f);
            }
            var seat = ctx.OnGround(c.x + face.x * .4f, c.z + face.z * .4f); noGrass.Add(new Vector3(seat.x, 2.2f, seat.z));
            mk.Prism(firBark, seat - up * .2f, up, .55f, .72f, 9); mk.Prism(shelfM, seat + up * .51f, up, .5f, .03f, 9);
            solid.Box(firBark, seat + up * .26f, new Vector3(1f, .52f, 1f));
            Interact.Seat(life.transform, seat + up * .56f, -face, "Sit by the nurse log");
            ArtistBits.PointLight(ctx.Root, c - face * .6f + up * 2.4f, Fox, 14f, 1.5f);
            Shot(ctx, "the nurse log", c + face * 10f + d * 5f + up * 1.7f, mid + up * 2.2f);
        }

        /// The Old Ones: seven giants in a ring round a small open floor, one shaft of pale gold light coming down
        /// between them onto a log to sit on.
        void OldOnes(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face); var gold = new Color(1f, .86f, .5f);
            noGrass.Add(new Vector3(c.x, 2.6f, c.z));
            for (var k = 0; k < 7; k++)
            {
                var o = Quaternion.Euler(0, YawOf(face) + (k + .5f) * 360f / 7f, 0) * Vector3.forward; var q = ctx.OnGround(c.x + o.x * 10.5f, c.z + o.z * 10.5f);
                if (k % 3 == 1) { Fir(q, 1.7f + (k % 2) * .15f, k, solid); BigOne(q.x, q.z, 1.8f); } else { Cedar(q, 1f + (k % 2) * .12f, k, solid); BigOne(q.x, q.z, 2.6f); }
            }
            LogSeat(mk, c - face * 1.4f, face, 2.6f);
            var st = ctx.OnGround(c.x + sd.x * 2.4f + face.x * .6f, c.z + sd.z * 2.4f + face.z * .6f);
            mk.Blob(rock, st + up * .35f, new Vector3(1f, .55f, .8f), grng, .25f); mk.Blob(mossBright, st + up * .75f, new Vector3(.8f, .16f, .6f), grng, .3f); solid.Box(rock, st + up * .35f, new Vector3(1.7f, .9f, 1.4f));
            for (var k = 0; k < 9; k++) halos.Add(c + up * (2.6f + k * 3.3f) + sd * k * .25f, 2.6f, gold, .3f);
            ArtistBits.PointLight(ctx.Root, c + up * 4f, gold, 20f, 1.7f);
            Shot(ctx, "the old ones", c + face * 8.5f + sd * 1.5f + up * 1.65f, c + up * 7f);
        }
    }
}
