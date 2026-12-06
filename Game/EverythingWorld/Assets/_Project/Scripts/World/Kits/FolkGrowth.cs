using System.Collections.Generic;
using UnityEngine;
using static EverythingWorld.World.PlaceTools;

namespace EverythingWorld.World
{
    /// The Folk Woods' forest, grown by rule round everything that was laid out by hand. Beside a trail the wood is
    /// light: white-trunked birches in clumps, their leaves gone gold, hawthorn in blossom and foxgloves at their
    /// feet. A few steps in it is either oak wood (broad crowns on forked limbs, deep green to bronze) or pine wood
    /// (tall bare trunks, grey below and orange above, flat blue-green crowns at the top). Round each Old Giant
    /// stands a grove of young redwoods. The lawns of the old undergrowth stay open as flowery glades, and so does
    /// every sun shaft. Only trunks are solid.
    /// New ways through it: the Owl Path, narrow leaf-litter paths joining the outer clearings to one another, a
    /// carved owl with lit eyes on a post every few steps; and three hidden places, each down a faint way: the
    /// Fairy Ring, the Wishing Oak and the Bluebell Dell.
    public partial class FolkKit
    {
        const float GrownFar = 240f;
        static readonly Color OwlEye = new Color(1f, .74f, .26f), Bell = new Color(.4f, .5f, 1f), CapGlow = new Color(1f, .68f, .38f);
        GrowthField grow; MeshKit tk, tl, scrap; bool growing; System.Random grng;
        readonly List<Vector3> keepClear = new List<Vector3>(), hidden = new List<Vector3>(), giantAt = new List<Vector3>();
        readonly List<List<Vector3>> faintWays = new List<List<Vector3>>(), owlPaths = new List<List<Vector3>>();
        readonly Dictionary<(int, int), List<Vector3>> bigOnes = new Dictionary<(int, int), List<Vector3>>();
        readonly List<Vector3> spine = new List<Vector3>(); readonly List<float> rad = new List<float>();
        Material birchBark, birchMark, oakBark, pineBark, pineRed, redBark, mossM, capCream, stemGreen, foxgloveM, owlM, pathM, faintM, capM, bellM;
        Material[] birchM, oakM, pineTones, redM, thornM, bilM;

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
        float GiantNear(float x, float z) { var best = float.MaxValue; foreach (var g in giantAt) { float dx = x - g.x, dz = z - g.z; var d = dx * dx + dz * dz; if (d < best) best = d; } return Mathf.Sqrt(best); }

        /// Where the wood stands, 0 to 1: the lawns of the undergrowth (the same patches GroundCover uses) stay open.
        static float Wooded(float x, float z) => Mathf.SmoothStep(0f, 1f, (Mathf.PerlinNoise(x * .011f + 3f, z * .011f + 5f) - .3f) / .08f);

        /// How thick the growth is at a spot, 0 (open) to 1 (deep wood).
        float Thick(float x, float z)
        {
            if (grow == null) return 0f;
            var edge = grow.Border(x, z); if (edge <= 0f) return 0f;
            var c = grow.Clear(x, z); if (c < 1.6f) return 0f;
            return Mathf.SmoothStep(0f, 1f, (c - 1.6f) / 6f) * Mathf.Max(Wooded(x, z), Mathf.SmoothStep(0f, 1f, (c - 3.5f) / 7f)) * edge;   // well away from anything laid out by hand, the wood closes in
        }

        void GrowthMaterials()
        {
            Material B(float r, float g, float b) => S(new Color(r, g, b), Surface.Bark);
            Material F(float r, float g, float b) => S(new Color(r, g, b), Surface.Foliage);
            birchBark = B(.9f, .89f, .84f); birchMark = WorldMaterials.Solid(new Color(.14f, .13f, .12f)); oakBark = B(.3f, .25f, .2f); pineBark = B(.36f, .32f, .3f); pineRed = B(.72f, .42f, .24f); redBark = B(.58f, .3f, .2f);
            mossM = F(.4f, .54f, .22f); capCream = S(new Color(.93f, .88f, .74f), Surface.Painted); stemGreen = F(.34f, .5f, .26f); foxgloveM = S(new Color(.96f, .7f, .86f), Surface.Painted); owlM = S(new Color(.5f, .38f, .26f), Surface.Wood);
            pathM = S(new Color(.56f, .42f, .24f), Surface.Stone); faintM = S(new Color(.46f, .38f, .24f), Surface.Stone);
            birchM = new[] { F(.86f, .72f, .2f), F(.94f, .8f, .26f), F(.74f, .7f, .24f), F(.9f, .64f, .18f) };
            oakM = new[] { F(.2f, .36f, .2f), F(.26f, .42f, .2f), F(.36f, .42f, .18f), F(.5f, .4f, .18f), F(.22f, .38f, .24f) };
            pineTones = new[] { F(.15f, .33f, .32f), F(.18f, .37f, .33f), F(.13f, .29f, .31f) };
            redM = new[] { F(.17f, .34f, .24f), F(.21f, .38f, .25f), F(.15f, .3f, .25f) };
            thornM = new[] { S(new Color(.95f, .94f, .86f), Surface.Foliage), F(.3f, .46f, .24f), S(new Color(.98f, .9f, .9f), Surface.Foliage) };
            bilM = new[] { F(.18f, .34f, .24f), F(.24f, .38f, .22f), F(.2f, .32f, .28f) };
            capM = new Material(GlowM(CapGlow, 1.7f)) { name = "Glow fairy caps" }; bellM = new Material(GlowM(Bell, 1.5f)) { name = "Glow bluebells" };
        }

        // ---------------------------------------------------------------- the ways through, the hidden places, the field
        void GrowWays(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            GrowthMaterials(); grng = new System.Random(1971);
            hidden.Clear(); faintWays.Clear(); owlPaths.Clear(); bigOnes.Clear();
            grow = null; var field = new GrowthField(ctx, 30f);
            var c2 = new Vector2(center.x, center.z);
            var memo = new Dictionary<(int, int), float>();
            float Raw(float x, float z)
            {
                if (!ctx.IsLand(x, z, 10f) || InLake(x, z, 6f) || InNoGrass(x, z, 2f) || InFootprint(ctx, x, z, 5f) || InKeep(x, z, 1.5f)) return -1f;
                if (Vector2.Distance(new Vector2(x, z), c2) < 30f) return -1f;
                return 0f;
            }
            float Cost(float x, float z)
            {
                var key = (Mathf.RoundToInt(x * 2f), Mathf.RoundToInt(z * 2f));
                if (!memo.TryGetValue(key, out var known)) memo[key] = known = Raw(x, z);
                return known < 0f ? -1f : NearPath(x, z, 7f) ? 1.2f : 0f;
            }
            // the Owl Path: the outer clearings and places joined to one another, each to the next round the land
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
                var pts = GrownTrail(ctx, mk, way, 1000 + i, pathM, 1.5f); if (pts == null) continue;
                owlPaths.Add(pts); laid += pts.Count * 2f;
            }
            var tTrails = sw.ElapsedMilliseconds;
            // three hidden places in the wood: gentle ground, well away from every trail and from each other
            var cands = new List<(float lean, Vector3 p)>();
            for (var x = ctx.MinX; x < ctx.MaxX; x += 14f)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += 14f)
            {
                if (!ctx.IsLand(x, z, 45f) || Cost(x, z) < 0f || NearPath(x, z, 30f) || InFootprint(ctx, x, z, 28f) || InNoGrass(x, z, 22f) || OnRail(x, z, 12f) || Wooded(x, z) < .6f) continue;
                var lean = GrowthField.Lean(ctx, x, z, 9f); if (lean > 2.4f) continue;
                cands.Add((lean, ctx.OnGround(x, z)));
            }
            cands.Sort((a, b) => a.lean.CompareTo(b.lean));
            foreach (var (_, p) in cands)
            {
                if (hidden.Count >= 3) break;
                var ok = true; foreach (var h in hidden) if ((h - p).sqrMagnitude < 170f * 170f) ok = false;
                if (!ok) continue;
                Vector3 join = p; var bd = float.MaxValue; foreach (var (q, _) in walkPoints) { var dd = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z); if (dd < bd) { bd = dd; join = q; } }
                if (bd > 110f * 110f) continue;
                var way = GrowthField.FindWay(ctx, new Vector2(join.x, join.z), new Vector2(p.x, p.z), Cost, 3f, 2.6f, 6f);
                if (way == null) continue;
                var pts = GrownTrail(ctx, mk, way, 2000 + hidden.Count, faintM, .8f); if (pts == null) continue;
                hidden.Add(p); faintWays.Add(pts);
            }
            // the field of clear ground: trails, places, clearings, the lake and its railway, the sun shafts
            foreach (var (p, w) in walkPoints)
            {
                if (w >= 2000) field.Stamp(p.x, p.z, .7f, 2.2f, .6f);
                else if (w >= 1000) field.Stamp(p.x, p.z, .9f, 1.25f);
                else field.Stamp(p.x, p.z, 1.8f);
            }
            foreach (var c in noGrass) field.Stamp(c.x, c.z, c.y + 2.5f);
            foreach (var c in keepClear) field.Stamp(c.x, c.z, c.y + .8f);
            foreach (var a in ctx.Artists) field.Stamp(a.x, a.z, Foot(a) + 6f);
            field.Stamp(center.x, center.z, 26f);
            if (life.village != default) field.Stamp(life.village.x, life.village.z, 27f);
            foreach (var s in life.shafts) field.Stamp(s.x, s.z, 6f);
            for (var i = 0; i < life.track.Length; i += 2) field.Stamp(life.track[i].x, life.track[i].z, 3.6f);
            if (hasLake) for (var t = 0f; t <= 1f; t += .06f) { var q = Vector2.Lerp(c2, lakeC, t); field.Stamp(q.x, q.y, 9f); }   // the lake stays in view from where you arrive
            for (var i = 0; i < hidden.Count; i++) field.Stamp(hidden[i].x, hidden[i].z, i % 3 == 2 ? 9.5f : 6f);
            grow = field; life.enclosed = p => GrowthField.Enclosed(Thick, p);
            Debug.Log($"The Folk Woods timing: owl path {tTrails} ms, hidden places and field {sw.ElapsedMilliseconds - tTrails} ms");
            Debug.Log($"The Folk Woods: the Owl Path has {owlPaths.Count} stretches ({laid:0} m), {hidden.Count} hidden places in the wood (from {cands.Count} spots)");
        }

        List<Vector3> GrownTrail(LandContext ctx, MeshKit mk, List<Vector2> way, int id, Material m, float w)
        {
            var thin = new List<Vector2>(); for (var i = 0; i < way.Count; i++) if (i == 0 || i == way.Count - 1 || i % 2 == 0) thin.Add(way[i]);
            var pts = Smooth(ctx, thin, false, 2f, 3f); pts.RemoveAll(p => InLake(p.x, p.z, 1.5f)); if (pts.Count < 5) return null;
            Strip(mk, pts, m, w, .05f, ctx); foreach (var p in pts) Remember(p, id);
            return pts;
        }

        // ---------------------------------------------------------------- the growth
        void GrowWood(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            if (grow == null) return;
            tk = new MeshKit(); tl = new MeshKit(); var up = Vector3.up; var sw = System.Diagnostics.Stopwatch.StartNew();
            int birches = 0, oaks = 0, pines = 0, reds = 0, logs = 0, thorns = 0, bils = 0, gloves = 0, owls = 0;
            for (var i = 0; i < hidden.Count; i++)
            {
                var way = faintWays[i]; var wayIn = way[Mathf.Max(0, way.Count - 6)];
                if (i % 3 == 0) FairyRing(ctx, mk, solid, hidden[i], wayIn); else if (i % 3 == 1) WishingOak(ctx, mk, solid, hidden[i], wayIn); else BluebellDell(ctx, mk, solid, hidden[i], wayIn);
            }
            // the trees
            const float cell = 4.3f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += cell)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += cell)
            {
                float px = x + GR(0f, cell), pz = z + GR(0f, cell); var roll = GR(0f, 1f); var kind = GR(0f, 1f); var size = GR(0f, 1f);
                var th = Thick(px, pz); if (th < .12f || roll > th * .9f) continue;
                if (!ctx.IsLand(px, pz, 8f) || InLake(px, pz, 5f) || GrowthField.Lean(ctx, px, pz, 1.5f) > 2.6f || NearBig(px, pz, 2.2f)) continue;
                var p = ctx.OnGround(px, pz); var c = grow.Clear(px, pz); var tone = WindMesh.Pick(WindMesh.Patch(px, pz, .03f, 66f), 3);
                if (GiantNear(px, pz) < 42f && kind < .72f) { Redwood(p, .7f + size * .6f, tone, solid); reds++; continue; }
                if (c < 7.5f)
                {
                    // the fringe, where the light gets in
                    if (kind < .64f) { Birch(p, .8f + size * .4f, tone, solid); birches++; }
                    else if (kind < .86f) { GrownOak(p, .7f + size * .25f, tone, solid); BigOne(px, pz, 2f); oaks++; }
                    else { TallPine(p, .7f + size * .3f, tone, solid); pines++; }
                    continue;
                }
                if (kind > .97f) { if (GrowthField.Lean(ctx, px, pz, 5f) < 2f) { Log(ctx, solid, p); logs++; } continue; }
                if (WindMesh.Patch(px, pz, .013f, 61f) < .5f)
                {
                    if (kind < .7f) { GrownOak(p, .9f + size * .5f, tone, solid); BigOne(px, pz, 2.6f); oaks++; }
                    else { Birch(p, 1.05f + size * .35f, tone, solid); birches++; }
                }
                else if (kind < .82f) { TallPine(p, .85f + size * .45f, tone, solid); pines++; }
                else { GrownOak(p, .8f + size * .2f, tone, solid); BigOne(px, pz, 2.2f); oaks++; }
            }
            // the understorey: hawthorn in blossom and foxgloves where the light gets in, bilberry under the trees
            var real = (tk, tl); var tu = new MeshKit(); tk = tu; tl = tu;   // the small plants are their own mesh, drawn only near you
            const float sc = 2.6f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += sc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += sc)
            {
                float px = x + GR(0f, sc), pz = z + GR(0f, sc); var roll = GR(0f, 1f); var s = GR(.8f, 1.4f);
                var th = Thick(px, pz); if (th < .05f) continue;
                var c = grow.Clear(px, pz); var want = c < 9f ? .75f : .7f; if (roll > want) continue;
                if (!ctx.IsLand(px, pz, 6f) || InNoGrass(px, pz, .5f) || InLake(px, pz, 4f) || NearBig(px, pz, .6f)) continue;
                var p = ctx.OnGround(px, pz); var tone = WindMesh.Pick(WindMesh.Patch(px, pz, .04f, 67f), 3);
                if (c < 6f && roll < .07f) { Foxgloves(p); gloves++; }
                else if (c < 10f && WindMesh.Patch(px, pz, .05f, 65f) > .52f) { Hawthorn(p, s, tone); thorns++; }
                else
                {
                    tl.Blob(bilM[tone], p + up * s * .28f, new Vector3(s * .9f, s * .42f, s * .9f), grng, .34f);
                    tl.Blob(bilM[(tone + 1) % 3], p + new Vector3(GR(-.7f, .7f), .4f, GR(-.7f, .7f)) * s, new Vector3(s * .55f, s * .32f, s * .55f), grng, .34f);
                    bils++;
                }
            }
            (tk, tl) = real;
            // the Owl Path's owls, and a toadstool with a lit cap every few steps of the faint ways
            foreach (var pts in owlPaths)
                for (var i = 7; i < pts.Count - 2; i += 11)
                {
                    var d = pts[i + 1] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * ((i / 11) % 2 == 0 ? 1.6f : -1.6f);
                    if (NearBig(pts[i].x + sd.x, pts[i].z + sd.z, .8f)) continue;
                    OwlPost(ctx, mk, pts[i] + sd, -sd.normalized); owls++;
                }
            foreach (var pts in faintWays)
                for (var i = 2; i < pts.Count - 2; i += 3)
                {
                    var d = pts[i + 1] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * (i % 2 == 0 ? .95f : -.95f);
                    Toadstool(ctx, mk, ctx.OnGround(pts[i].x + sd.x, pts[i].z + sd.z), GR(.7f, 1.1f), i % 2 == 0);
                }
            // photos: along the Owl Path, and a trail through the wood
            for (var i = 0; i < owlPaths.Count && i < 4; i++) { var pts = owlPaths[i]; var k = pts.Count / 3; Shot(ctx, "on the owl path " + (i + 1), pts[k] + up * 1.6f, pts[Mathf.Min(pts.Count - 1, k + 7)] + up * 2.2f); }
            var roadShots = 0;
            for (var i = 40; i + 8 < walkPoints.Count && roadShots < 4; i += 120) { var (p, w) = walkPoints[i]; var (q, w2) = walkPoints[i + 8]; if (w != w2 || w < 2 || w >= 400) continue; roadShots++; Shot(ctx, "a trail through the wood " + roadShots, p + up * 1.65f, q + up * 3f); }
            // the wood is its own set of meshes, drawn only out to GrownFar: beyond that it is behind nearer trees and the mist
            foreach (var go in new[] { tk.Build("Folk wood trunks", ctx.Root, false), tl.Build("Soft folk wood crowns", ctx.Root, false) }) if (go != null) go.AddComponent<CullFar>().far = GrownFar;
            var under = tu.Build("Soft folk wood undergrowth", ctx.Root, false); if (under != null) under.AddComponent<CullFar>().far = 110f;
            Debug.Log($"Soft folk wood undergrowth: {tu.VertexCount / 3} triangles, drawn out to 110 m");
            Debug.Log($"The Folk Woods timing: growing and building the wood {sw.ElapsedMilliseconds} ms");
            Debug.Log($"The Folk Woods: the wood's meshes: {tk.VertexCount / 3 + tl.VertexCount / 3} triangles in all, drawn out to {GrownFar:0} m");
            Debug.Log($"The Folk Woods grew {birches} birch clumps, {oaks} oaks, {pines} pines, {reds} young redwoods, {logs} fallen logs, {thorns} hawthorns, {bils} bilberry, {gloves} foxglove clumps, {owls} owls on the path");
        }

        // ---------------------------------------------------------------- the trees
        /// A birch clump: one to three slim white stems leaning apart from one foot, dark bands on the bark, small
        /// light crowns of gold leaves. The brightest tree in the wood.
        void Birch(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var n = 1 + grng.Next(3); var yaw = GR(0f, 360f);
            for (var k = 0; k < n; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * 360f / n + GR(-30f, 30f), 0) * Vector3.forward; var ss = s * (k == 0 ? 1f : GR(.7f, .95f)); var h = 10.5f * ss; var r0 = .12f * ss + .04f;
                var foot = p + o * (n > 1 ? .35f : 0f); var lean = o * (n > 1 ? GR(.9f, 1.8f) : GR(0f, .9f)) * ss;
                spine.Clear(); rad.Clear();
                spine.Add(foot - up * .5f); rad.Add(r0 * 1.5f);
                spine.Add(foot + up * h * .35f + lean * .45f); rad.Add(r0 * .9f);
                spine.Add(foot + up * h * .7f + lean * .85f); rad.Add(r0 * .55f);
                spine.Add(foot + up * h + lean); rad.Add(r0 * .15f);
                Grown.Tube(tk, birchBark, spine, rad, 5, false);
                for (var j = 0; j < 2; j++) { var t = GR(.06f, .3f); tk.Box(birchMark, foot + up * h * t + lean * (t * 1.28f), new Vector3(r0 * 2.3f, .07f, r0 * 2.3f)); }
                if (solid != null) solid.Box(birchBark, foot + up * 1.3f + lean * .16f, new Vector3(r0 * 2.2f + .14f, 3f, r0 * 2.2f + .14f));
                for (var j = 0; j < 3; j++)
                {
                    var t = .62f + j * .17f; var c = foot + up * h * t + lean * t + new Vector3(GR(-.5f, .5f), 0, GR(-.5f, .5f)) * ss;
                    tl.Blob(birchM[(tone + j + k) % birchM.Length], c, new Vector3(GR(1.2f, 1.6f), GR(.9f, 1.2f), GR(1.2f, 1.6f)) * ss * (1f - j * .12f), grng, .33f);
                }
            }
        }

        /// An oak: a stout trunk forking low into four or five limbs that bend upward, a broad crown of leaf masses
        /// from deep green to bronze.
        void GrownOak(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var lean = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * .4f * s; var fork = p + up * 3.4f * s + lean;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .6f); rad.Add(.95f * s);
            spine.Add(p + up * .9f + lean * .2f); rad.Add(.52f * s);
            spine.Add(fork); rad.Add(.42f * s);
            Grown.Tube(tk, oakBark, spine, rad, 7);
            if (solid != null) solid.Box(oakBark, p + up * 1.3f + lean * .25f, new Vector3(1.05f * s + .15f, 3f, 1.05f * s + .15f));
            var n = 4 + grng.Next(2); var yaw = GR(0f, 360f);
            for (var k = 0; k < n; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * 360f / n + GR(-20f, 20f), 0) * Vector3.forward;
                var b = fork + (o + up * GR(.35f, .8f)).normalized * GR(2.4f, 3.4f) * s; var c = b + (o * .5f + up).normalized * GR(1.8f, 2.6f) * s;
                spine.Clear(); rad.Clear();
                spine.Add(fork - up * .15f * s); rad.Add(.24f * s); spine.Add(b); rad.Add(.16f * s); spine.Add(c); rad.Add(.07f * s);
                Grown.Tube(tk, oakBark, spine, rad, 5, false);
                tl.Blob(oakM[(tone + k) % oakM.Length], c + up * .4f * s, new Vector3(GR(2.6f, 3.4f), GR(1.5f, 1.9f), GR(2.6f, 3.4f)) * s, grng, .3f);
                if (k % 2 == 0) tl.Blob(oakM[(tone + k + 1) % oakM.Length], b + up * 1.1f * s + o * .6f * s, new Vector3(2f, 1.2f, 2f) * s, grng, .3f);
            }
            tl.Blob(oakM[tone % oakM.Length], fork + up * 5.4f * s, new Vector3(3f, 1.8f, 3f) * s, grng, .3f);
        }

        /// A pine of the open wood: a tall bare trunk, grey below and orange above, a dead stub or two, and a flat
        /// blue-green crown of layered pads right at the top.
        void TallPine(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 17f * s; var r0 = .22f * s + .06f; var lean = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * GR(0f, 1.6f) * s;
            var mid = p + up * h * .5f + lean * .35f; var top = p + up * h + lean;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .5f); rad.Add(r0 * 1.6f); spine.Add(p + up * 1.2f); rad.Add(r0); spine.Add(mid); rad.Add(r0 * .75f);
            Grown.Tube(tk, pineBark, spine, rad, 6, false);
            spine.Clear(); rad.Clear();
            spine.Add(mid); rad.Add(r0 * .75f); spine.Add(p + up * h * .8f + lean * .75f); rad.Add(r0 * .5f); spine.Add(top); rad.Add(r0 * .2f);
            Grown.Tube(tk, pineRed, spine, rad, 5, false);
            if (solid != null) solid.Box(pineBark, p + up * 1.3f, new Vector3(r0 * 2.1f + .12f, 3f, r0 * 2.1f + .12f));
            var yaw = GR(0f, 360f);
            for (var k = 0; k < 4; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * 90f + GR(-25f, 25f), 0) * Vector3.forward; var y = h * (.78f + .07f * k);
                var from = p + up * (y - .9f * s) + lean * (y / h); var c = p + up * y + lean * (y / h) + o * GR(1.2f, 2.4f) * s;
                tk.Prism(pineRed, from, (c - from).normalized, .09f * s, Vector3.Distance(from, c), 4, .5f, 0f, false);
                tl.Blob(pineTones[(tone + k) % pineTones.Length], c + up * .3f * s, new Vector3(GR(2.2f, 3f), GR(.7f, 1f), GR(2.2f, 3f)) * s, grng, .3f);
            }
            tl.Blob(pineTones[tone % pineTones.Length], top + up * .3f * s, new Vector3(2.4f, .9f, 2.4f) * s, grng, .3f);
            for (var k = 0; k < 2; k++) { var d = (Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward + up * .15f).normalized; tk.Prism(pineBark, p + up * h * GR(.28f, .6f), d, .06f * s, GR(.8f, 1.8f) * s, 4, .3f, 0f, false); }
        }

        /// A young redwood in an Old Giant's grove: a straight red trunk flared at the root, a narrow spire of boughs.
        void Redwood(Vector3 p, float s, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 24f * s; var r0 = .5f * s + .1f;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .6f); rad.Add(r0 * 1.9f); spine.Add(p + up * 1.6f); rad.Add(r0 * 1.1f); spine.Add(p + up * h * .5f); rad.Add(r0 * .7f); spine.Add(p + up * h * .93f); rad.Add(r0 * .15f);
            Grown.Tube(tk, redBark, spine, rad, 7, false);
            if (solid != null) solid.Box(redBark, p + up * 1.4f, new Vector3(r0 * 2.3f, 3.2f, r0 * 2.3f));
            for (var k = 0; k < 5; k++) { var t = k / 4f; tl.Cone(redM[(tone + k) % redM.Length], p + up * h * (.3f + .13f * k), Mathf.Lerp(3.4f, 1.2f, t) * s * GR(.9f, 1.1f), h * .2f, 7, GR(0f, 50f)); }
        }

        /// Hawthorn: dark stems carrying rounded clumps, most of them white with blossom.
        void Hawthorn(Vector3 p, float s, int tone)
        {
            var up = Vector3.up; var yaw = GR(0f, 360f);
            tl.Blob(thornM[1], p + up * .4f * s, new Vector3(.8f, .5f, .8f) * s, grng, .34f);
            for (var k = 0; k < 3; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * 120f + GR(-25f, 25f), 0) * Vector3.forward; var d = (up + o * GR(.3f, .6f)).normalized; var len = GR(1.3f, 2.2f) * s;
                tk.Prism(oakBark, p - up * .1f, d, .07f, len, 4, .5f, 0f, false);
                tl.Blob(thornM[(tone + k) % thornM.Length], p + d * (len + .2f * s), new Vector3(GR(.7f, .95f), GR(.45f, .6f), GR(.7f, .95f)) * s, grng, .34f);
            }
        }

        /// A clump of foxgloves: tall thin stems hung with pale pink bells down one side.
        void Foxgloves(Vector3 p)
        {
            var up = Vector3.up;
            for (var k = 0; k < 3; k++)
            {
                var q = p + new Vector3(GR(-.5f, .5f), -.05f, GR(-.5f, .5f)); var h = GR(1f, 1.6f); var side = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward; var d = (up + side * .08f).normalized;
                tl.Prism(stemGreen, q, d, .03f, h, 3, .4f, 0f, false);
                for (var j = 0; j < 5; j++) Grown.Pad(tl, foxgloveM, q + d * h * (.42f + .13f * j) + side * .08f, new Vector3(.08f, .1f, .08f) * (1f - j * .1f), YawOf(side));
            }
        }

        /// A fallen log on the wood's floor: moss cushions along its back, cream toadstools at its side.
        void Log(LandContext ctx, MeshKit solid, Vector3 at)
        {
            var up = Vector3.up; var d = Quaternion.Euler(0, GR(0f, 180f), 0) * Vector3.forward; var len = GR(6f, 10f); var r = GR(.34f, .55f);
            var a = ctx.OnGround(at.x - d.x * len / 2f, at.z - d.z * len / 2f) + up * r * .7f; var b = ctx.OnGround(at.x + d.x * len / 2f, at.z + d.z * len / 2f) + up * r * .55f;
            var along = (b - a).normalized; var l = Vector3.Distance(a, b); var sd = Vector3.Cross(up, along);
            tk.Prism(oakBark, a, along, r, l, 7, .75f);
            for (var k = 0; k < 4; k++) { var t = .15f + k * .22f; tl.Blob(mossM, Vector3.Lerp(a, b, t) + up * r * .8f, new Vector3(r * .8f, r * .3f, l * .08f), grng, .3f); }
            for (var k = 0; k < 3; k++) { var q = Vector3.Lerp(a, b, GR(.2f, .8f)) + sd * (r + .15f) * (k % 2 == 0 ? 1f : -1f); q.y = ctx.Ground(q.x, q.z); tk.Prism(capCream, q - up * .05f, up, .04f, .22f, 4); tk.Cone(capCream, q + up * .15f, GR(.12f, .2f), .1f, 6); }
            solid.Box(oakBark, (a + b) / 2f, new Vector3(r * 1.7f, r * 1.7f, l), Quaternion.LookRotation(along));
            for (var t = 0f; t <= 1f; t += .25f) { var q = Vector3.Lerp(a, b, t); BigOne(q.x, q.z, r + .7f); }
        }

        /// A toadstool with a softly lit cap.
        void Toadstool(LandContext ctx, MeshKit mk, Vector3 g, float s, bool halo)
        {
            var up = Vector3.up; var h = .42f * s;
            mk.Prism(capCream, g - up * .08f, up, .075f * s, h + .08f, 5, .8f);
            mk.Cone(capM, g + up * (h - .02f), .3f * s, .2f * s, 7);
            if (halo) halos.Add(g + up * (h + .15f), .5f, CapGlow, .5f);
        }

        /// A carved owl on a post beside the Owl Path, looking at the path, its eyes two small lamps.
        void OwlPost(LandContext ctx, MeshKit mk, Vector3 at, Vector3 face)
        {
            var up = Vector3.up; var g = ctx.OnGround(at.x, at.z); var sd = Vector3.Cross(up, face);
            mk.Prism(logM, g - up * .3f, up, .13f, 1.5f, 6);
            mk.Blob(owlM, g + up * 1.42f, new Vector3(.2f, .27f, .19f), grng, .12f);
            mk.Blob(owlM, g + up * 1.78f, new Vector3(.18f, .15f, .17f), grng, .1f);
            foreach (var e in new[] { -1f, 1f })
            {
                mk.Cone(owlM, g + up * 1.88f + sd * e * .11f, .05f, .12f, 4);
                mk.Box(GlowM(OwlEye, 2.4f), g + up * 1.8f + sd * e * .075f + face * .165f, new Vector3(.065f, .065f, .03f), Quaternion.LookRotation(face));
            }
            mk.Cone(birchMark, g + up * 1.7f + face * .17f, .03f, .06f, 4);
            halos.Add(g + up * 1.8f + face * .3f, .4f, OwlEye, .55f);
            ArtistBits.PostCollider(ctx.Root, g, 1.9f, .2f);
        }

        // ---------------------------------------------------------------- the hidden places
        /// The Fairy Ring: a ring of toadstools with lit caps in a circle of birches, one big red one in the middle
        /// to sit on.
        void FairyRing(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face);
            Ring(c, 5f);
            for (var k = 0; k < 14; k++) { var a = k * Mathf.PI * 2f / 14f + .2f; Toadstool(ctx, mk, ctx.OnGround(c.x + Mathf.Cos(a) * 4f, c.z + Mathf.Sin(a) * 4f), GR(.9f, 1.5f), k % 2 == 0); }
            for (var k = 0; k < 7; k++)
            {
                var o = Quaternion.Euler(0, YawOf(face) + (k + .5f) * 360f / 7f, 0) * Vector3.forward; var q = ctx.OnGround(c.x + o.x * 8.5f, c.z + o.z * 8.5f);
                Birch(q, 1.2f + (k % 2) * .15f, k, solid); BigOne(q.x, q.z, 1.8f);
            }
            var seat = ctx.OnGround(c.x, c.z);
            mk.Prism(capCream, seat - up * .2f, up, .3f, .62f, 8, .85f); mk.Prism(S(new Color(.82f, .22f, .16f), Surface.Painted), seat + up * .42f, up, .78f, .16f, 10, .55f);
            for (var k = 0; k < 5; k++) { var a = k * 1.26f; mk.Blob(capCream, seat + up * .56f + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .5f, new Vector3(.07f, .03f, .07f), grng, 0f); }
            solid.Box(capCream, seat + up * .28f, new Vector3(1.1f, .56f, 1.1f));
            Interact.Seat(plife.transform, seat + up * .6f, face, "Sit in the fairy ring");
            for (var k = 0; k < 6; k++) halos.Add(c + new Vector3(GR(-3f, 3f), GR(1f, 2.6f), GR(-3f, 3f)), .25f, CapGlow, .8f);
            ArtistBits.PointLight(ctx.Root, c + up * 2.4f, CapGlow, 14f, 1.5f);
            Shot(ctx, "the fairy ring", c + face * 9f + sd * 2f + up * 1.65f, c + up * .8f);
        }

        /// The Wishing Oak: an old oak with cords strung from its trunk out to a ring of posts, hung with ribbons
        /// and little jar lights; a stump to sit on under them.
        void WishingOak(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face);
            Ring(c, 3f); GrownOak(c, 1.9f, 3, solid); BigOne(c.x, c.z, 3.4f);
            Color[] ribbon = { new Color(.97f, .96f, .9f), new Color(1f, .82f, .2f), new Color(.4f, .66f, 1f), new Color(.9f, .26f, .2f), new Color(.98f, .7f, .8f) };
            for (var k = 0; k < 6; k++)
            {
                var o = Quaternion.Euler(0, YawOf(face) + k * 60f + 30f, 0) * Vector3.forward; var post = ctx.OnGround(c.x + o.x * 6.4f, c.z + o.z * 6.4f);
                mk.Prism(logM, post - up * .3f, up, .08f, 2.7f, 6); ArtistBits.PostCollider(ctx.Root, post, 2.4f, .1f);
                var a = c + up * 3.6f + o * 1.6f; var b = post + up * 2.35f; var len = Vector3.Distance(a, b);
                mk.Box(dark, (a + b) / 2f, new Vector3(.025f, .025f, len), Quaternion.LookRotation(b - a));
                for (var j = 0; j < 5; j++)
                {
                    var q = Vector3.Lerp(a, b, .18f + j * .17f);
                    if (j == 2) { mk.Box(dark, q - up * .12f, new Vector3(.015f, .24f, .015f)); mk.Box(GlowM(Warm, 2.3f), q - up * .34f, new Vector3(.15f, .2f, .15f)); halos.Add(q - up * .34f, .6f, Warm, .7f); }
                    else soft.Box(S(ribbon[(k + j) % ribbon.Length], Surface.Cloth), q - up * GR(.3f, .45f), new Vector3(.1f, GR(.6f, .9f), .02f), Quaternion.Euler(GR(-6f, 6f), GR(0f, 180f), GR(-6f, 6f)));
                }
            }
            StumpSeat(ctx, mk, c + face * 3.6f, face);
            ArtistBits.PointLight(ctx.Root, c + face * 3f + up * 2.6f, Warm, 16f, 1.6f);
            Shot(ctx, "the wishing oak", c + face * 12f + sd * 3f + up * 1.65f, c + up * 3f);
        }

        /// The Bluebell Dell: a hollow carpeted with softly lit bluebells, a swing hanging from an oak's bough.
        void BluebellDell(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face);
            Ring(c, 8.5f);
            var oak = ctx.OnGround(c.x - face.x * 6f, c.z - face.z * 6f); GrownOak(oak, 1.35f, 1, solid); BigOne(oak.x, oak.z, 2.6f);
            var seat = ctx.OnGround(c.x - face.x * 1.8f, c.z - face.z * 1.8f) + up * .55f; var bough = oak + up * 4.4f;
            tk.Prism(oakBark, bough - face * .3f, (seat + up * 3.75f - bough).normalized, .2f, Vector3.Distance(bough, seat + up * 3.75f) + 1.1f, 5, .5f);
            foreach (var e in new[] { -.38f, .38f }) mk.Box(S(new Color(.72f, .64f, .46f), Surface.Cloth), seat + sd * e + up * 1.85f, new Vector3(.03f, 3.7f, .03f));
            mk.Box(wood, seat, new Vector3(.9f, .06f, .32f), Quaternion.LookRotation(face));
            Interact.Seat(plife.transform, seat + up * .05f, face, "Sit on the swing");
            for (var k = 0; k < 340; k++)
            {
                var a = GR(0f, 6.283f); var r = Mathf.Sqrt(GR(0f, 1f)) * 8.3f; var q = ctx.OnGround(c.x + Mathf.Cos(a) * r, c.z + Mathf.Sin(a) * r);
                if ((q - oak).sqrMagnitude < 1.6f * 1.6f) continue;
                var nod = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward; var h = GR(.26f, .42f); var d = (up + nod * .3f).normalized;
                tl.Prism(stemGreen, q - up * .04f, d, .016f, h, 3, .5f, 0f, false);
                Grown.Pad(mk, bellM, q + d * h + nod * .03f - up * .02f, new Vector3(.065f, .075f, .065f), GR(0f, 90f));
            }
            for (var k = 0; k < 10; k++) { var a = k * .63f; var r = 2.5f + (k % 3) * 2.2f; halos.Add(ctx.OnGround(c.x + Mathf.Cos(a) * r, c.z + Mathf.Sin(a) * r) + up * .5f, 1.5f, Bell, .35f); }
            ArtistBits.PointLight(ctx.Root, c + up * 2.2f, Bell, 17f, 1.4f);
            Shot(ctx, "the bluebell dell", c + face * 11f + sd * 2.5f + up * 1.65f, c + up * .6f);
            Shot(ctx, "on the swing", seat + up * 1f, c + face * 8f + up * .4f);
        }
    }
}
