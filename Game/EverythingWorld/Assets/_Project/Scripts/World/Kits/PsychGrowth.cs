using System.Collections.Generic;
using UnityEngine;
using static EverythingWorld.World.PlaceTools;

namespace EverythingWorld.World
{
    /// The Wilds' mushroom forest, grown by rule round everything that was laid out by hand. The desert stays open;
    /// where it melts into forest the mushrooms close over you. Each grove is one kind and one colour: domed
    /// toadstools on bent stalks, tall pointed spires, shelf mushrooms in tiers, wide thin parasols trailing lit
    /// threads. At a grove's edge they are small; inside they stand at every height up to a canopy; deepest in
    /// stand the Elders, twenty metres tall under dark caps with striped glowing gills. Under them: clumps of little
    /// ones, puffballs, coral fungus. Every underside glows with the music. Only stalks are solid.
    /// The open desert between grows its own in patches: silver sage, ocotillo wands with lit tips, barrel cactus.
    /// New ways through the forest: the Spore Trail, a pale narrow path joining the outer clearings to one another,
    /// a little lantern puffball every few steps, their colour turning through the rainbow as you go; and three
    /// hidden places, each down a faint way: the Kaleido Pool, the Cathedral Cap and the Geode.
    public partial class PsychKit
    {
        const float GrownFar = 240f;
        GrowthField grow; MeshKit tk, tc, tg, scrap; Transform scrapRoot; bool growing; System.Random grng;
        readonly List<Vector3> keepClear = new List<Vector3>(), hidden = new List<Vector3>();
        readonly List<List<Vector3>> faintWays = new List<List<Vector3>>(), sporeTrails = new List<List<Vector3>>();
        readonly Dictionary<(int, int), List<Vector3>> bigOnes = new Dictionary<(int, int), List<Vector3>>();
        readonly List<Vector3> spine = new List<Vector3>(); readonly List<float> rad = new List<float>();
        readonly Vector3[,] ringBuf = new Vector3[4, 32]; int ringSides;
        Material spotM, puffM, geodeRock, trailM, faintM, sageM, sageFlower, ocoM, barrelM, barrelFlower;
        Material[][] capM; Material[] elderM, coralM;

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

        /// Where the desert turns to mushroom forest (the same patches the old scattered groves stood in).
        static float Forest(float x, float z) => Mathf.PerlinNoise(x * .006f + 3f, z * .006f + 1f);
        const float ForestFrom = .45f;

        /// How thick the growth is at a spot, 0 (open) to 1 (deep forest).
        float Thick(float x, float z)
        {
            if (grow == null) return 0f;
            var edge = grow.Border(x, z); if (edge <= 0f) return 0f;
            var c = grow.Clear(x, z); if (c < 1.6f) return 0f;
            return Mathf.SmoothStep(0f, 1f, (c - 1.6f) / 6f) * Mathf.Max(Mathf.SmoothStep(0f, 1f, (Forest(x, z) - ForestFrom) / .08f), Mathf.SmoothStep(0f, 1f, (c - 6f) / 9f)) * edge;   // well away from anything laid out by hand the forest takes the desert too
        }

        void GrowthMaterials()
        {
            Material P(Color c) => WorldMaterials.Surface(c, World.Surface.Painted);
            capM = new Material[Rainbow.Length][]; elderM = new Material[Rainbow.Length]; coralM = new Material[Rainbow.Length];
            for (var i = 0; i < Rainbow.Length; i++)
            {
                var c = Rainbow[i];
                capM[i] = new[] { P(c), P(Color.Lerp(c, Color.white, .28f)), P(Color.Lerp(c, new Color(.2f, .1f, .35f), .32f)) };
                elderM[i] = P(Color.Lerp(new Color(.2f, .13f, .4f), c, .22f)); coralM[i] = P(Color.Lerp(c, Color.white, .15f));
            }
            spotM = P(new Color(1f, .97f, .9f)); puffM = P(new Color(.96f, .92f, .84f)); geodeRock = WorldMaterials.Surface(new Color(.24f, .2f, .3f), World.Surface.Stone);
            trailM = WorldMaterials.Surface(new Color(.86f, .78f, .95f), World.Surface.Stone); faintM = WorldMaterials.Surface(new Color(.62f, .5f, .8f), World.Surface.Stone);
            sageM = WorldMaterials.Surface(new Color(.62f, .72f, .62f), World.Surface.Foliage); sageFlower = P(new Color(1f, .86f, .25f)); ocoM = WorldMaterials.Surface(new Color(.42f, .5f, .32f), World.Surface.Foliage);
            barrelM = WorldMaterials.Surface(new Color(.32f, .56f, .42f), World.Surface.Foliage); barrelFlower = P(new Color(1f, .5f, .75f));
        }

        // ---------------------------------------------------------------- the ways through, the hidden places, the field
        void GrowWays(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            GrowthMaterials(); grng = new System.Random(1967);
            hidden.Clear(); faintWays.Clear(); sporeTrails.Clear(); bigOnes.Clear();
            grow = null; var field = new GrowthField(ctx, 30f);
            var c2 = new Vector2(center.x, center.z);
            var memo = new Dictionary<(int, int), float>();
            float Raw(float x, float z)
            {
                if (!ctx.IsLand(x, z, 10f) || InNoGrass(x, z, 2f) || InFootprint(ctx, x, z, 5f) || InKeep(x, z, 1.5f)) return -1f;
                if (Vector2.Distance(new Vector2(x, z), c2) < 32f) return -1f;
                return Forest(x, z) > ForestFrom ? 0f : .5f;   // the trail likes the forest
            }
            float Cost(float x, float z)
            {
                var key = (Mathf.RoundToInt(x * 2f), Mathf.RoundToInt(z * 2f));
                if (!memo.TryGetValue(key, out var known)) memo[key] = known = Raw(x, z);
                return known < 0f ? -1f : NearPath(x, z, 8f) ? 1.4f : known;
            }
            // the Spore Trail: the outer clearings and places joined to one another, each to the next round the land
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
                var mid = (from + to) / 2f; if (Forest(mid.x, mid.y) < ForestFrom - .06f && Forest(from.x, from.y) < ForestFrom && Forest(to.x, to.y) < ForestFrom) continue;   // a forest trail: not across bare desert
                var way = GrowthField.FindWay(ctx, from, to, Cost);
                if (way == null) continue;
                var pts = GrownTrail(ctx, mk, way, 1000 + i, trailM, 1.5f); if (pts == null) continue;
                sporeTrails.Add(pts); laid += pts.Count * 2f;
            }
            var tTrails = sw.ElapsedMilliseconds;
            // three hidden places in the forest: gentle ground, well away from every road and from each other
            var cands = new List<(float lean, Vector3 p)>(); int spots = 0, wooded = 0;
            for (var x = ctx.MinX; x < ctx.MaxX; x += 10f)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += 10f)
            {
                if (!ctx.IsLand(x, z, 10f)) continue;
                spots++; if (Forest(x, z) > ForestFrom + .04f) wooded++;
                if (!ctx.IsLand(x, z, 45f) || Cost(x, z) < 0f || NearPath(x, z, 26f) || InFootprint(ctx, x, z, 28f) || InKeep(x, z, 9f) || Forest(x, z) < ForestFrom + .05f) continue;
                var crowded = false; foreach (var c in noGrass) if (c.y > 5.01f && (c.x - x) * (c.x - x) + (c.z - z) * (c.z - z) < (c.y + 18f) * (c.y + 18f)) crowded = true;
                if (crowded) continue;
                var lean = GrowthField.Lean(ctx, x, z, 9f); if (lean > 2.4f) continue;
                cands.Add((lean, ctx.OnGround(x, z)));
            }
            cands.Sort((a, b) => a.lean.CompareTo(b.lean));
            foreach (var (_, p) in cands)
            {
                if (hidden.Count >= 3) break;
                var ok = true; foreach (var h in hidden) if ((h - p).sqrMagnitude < 150f * 150f) ok = false;
                if (!ok) continue;
                Vector3 join = p; var bd = float.MaxValue; foreach (var (q, _) in walkPoints) { var dd = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z); if (dd < bd) { bd = dd; join = q; } }
                if (bd > 110f * 110f) continue;
                var way = GrowthField.FindWay(ctx, new Vector2(join.x, join.z), new Vector2(p.x, p.z), Cost, 3f, 2.6f, 6f);
                if (way == null) continue;
                var pts = GrownTrail(ctx, mk, way, 2000 + hidden.Count, faintM, .8f); if (pts == null) continue;
                hidden.Add(p); faintWays.Add(pts);
            }
            // the field of clear ground: roads, lanes, trails, places, clearings, whatever the old wilds left standing
            foreach (var (p, w) in walkPoints)
            {
                if (w >= 2000) field.Stamp(p.x, p.z, .7f, 2.2f, .6f);
                else if (w >= 1000) field.Stamp(p.x, p.z, .9f, 1.25f);
                else field.Stamp(p.x, p.z, 3.1f);
            }
            foreach (var c in noGrass) if (!InKeep(c.x, c.z, -2.5f)) field.Stamp(c.x, c.z, c.y + 1f);   // the old wilds' crystals and spirals have their own smaller ring below
            foreach (var c in keepClear) field.Stamp(c.x, c.z, c.y, 2f);
            foreach (var a in ctx.Artists) field.Stamp(a.x, a.z, Foot(a) + 6f);
            field.Stamp(center.x, center.z, 32f);
            for (var i = 0; i < hidden.Count; i++) field.Stamp(hidden[i].x, hidden[i].z, i % 3 == 0 ? 9f : i % 3 == 1 ? 13f : 6.5f);
            grow = field; life.enclosed = p => GrowthField.Enclosed(Thick, p);
            Debug.Log($"The Psychedelic Wilds timing: spore trail {tTrails} ms, hidden places and field {sw.ElapsedMilliseconds - tTrails} ms");
            Debug.Log($"The Psychedelic Wilds: {wooded * 100 / Mathf.Max(1, spots)}% of the land is mushroom forest; the Spore Trail has {sporeTrails.Count} stretches ({laid:0} m), {hidden.Count} hidden places (from {cands.Count} spots)");
        }

        List<Vector3> GrownTrail(LandContext ctx, MeshKit mk, List<Vector2> way, int id, Material m, float w)
        {
            var thin = new List<Vector2>(); for (var i = 0; i < way.Count; i++) if (i == 0 || i == way.Count - 1 || i % 2 == 0) thin.Add(way[i]);
            var pts = Smooth(ctx, thin, false, 2f, 3f); if (pts.Count < 5) return null;
            var up = Vector3.up; Vector3 pl = default, pr = default;
            for (var i = 0; i < pts.Count; i++)
            {
                var d = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * (w / 2f);
                var l = pts[i] - sd; l.y = ctx.Ground(l.x, l.z) + .1f; var r = pts[i] + sd; r.y = ctx.Ground(r.x, r.z) + .1f;
                if (i > 0) mk.Quad(m, pl, pr, r, l, (pl + r) / 2f - up);
                pl = l; pr = r; Remember(pts[i], id);
            }
            return pts;
        }

        // ---------------------------------------------------------------- the growth
        void GrowWood(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            if (grow == null) return;
            tk = new MeshKit(); tc = new MeshKit(); tg = new MeshKit(); var up = Vector3.up; var sw = System.Diagnostics.Stopwatch.StartNew();
            int elders = 0, toads = 0, spires = 0, shelves = 0, parasols = 0, little = 0, puffs = 0, corals = 0, sage = 0, ocotillos = 0, barrels = 0, lanterns = 0;
            for (var i = 0; i < hidden.Count; i++)
            {
                var way = faintWays[i]; var wayIn = way[Mathf.Max(0, way.Count - 6)];
                if (i % 3 == 0) KaleidoPool(ctx, mk, solid, hidden[i], wayIn); else if (i % 3 == 1) CathedralCap(ctx, mk, solid, hidden[i], wayIn); else Geode(ctx, mk, solid, hidden[i], wayIn);
            }
            // the Elders, deep in each grove
            const float gc = 14f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += gc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += gc)
            {
                float px = x + GR(0f, gc), pz = z + GR(0f, gc); var roll = GR(0f, 1f);
                if (roll > .5f || Thick(px, pz) < .6f || grow.Clear(px, pz) < 11f || WindMesh.Patch(px, pz, .01f, 84f) < .42f) continue;
                if (!ctx.IsLand(px, pz, 25f) || GrowthField.Lean(ctx, px, pz, 4f) > 2.4f || NearBig(px, pz, 9f)) continue;
                Elder(ctx.OnGround(px, pz), GR(.85f, 1.2f), WindMesh.Pick(WindMesh.Patch(px, pz, .006f, 81f), Rainbow.Length), solid); BigOne(px, pz, 3.2f); elders++;
            }
            // the mushrooms
            const float cell = 4f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += cell)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += cell)
            {
                float px = x + GR(0f, cell), pz = z + GR(0f, cell); var roll = GR(0f, 1f); var stray = GR(0f, 1f); var size = GR(0f, 1f);
                var th = Thick(px, pz); if (th < .12f || roll > th * .9f) continue;
                if (!ctx.IsLand(px, pz, 8f) || GrowthField.Lean(ctx, px, pz, 1.5f) > 2.8f || NearBig(px, pz, 2.2f)) continue;
                var p = ctx.OnGround(px, pz); var c = grow.Clear(px, pz);
                var pal = WindMesh.Pick(WindMesh.Patch(px, pz, .006f, 81f), Rainbow.Length); var kind = WindMesh.Pick(WindMesh.Patch(px, pz, .008f, 82f), 4); var tone = WindMesh.Pick(WindMesh.Patch(px, pz, .03f, 83f), 3);
                if (stray > .86f) { kind = (kind + 1) % 4; pal = (pal + 1) % Rainbow.Length; }
                var s = c < 6f ? .5f + size * .6f : .9f + size * 1.7f;
                if (kind == 0) { Toadstool(p, s, pal, tone, solid); toads++; }
                else if (kind == 1) { Spire(p, s, pal, tone, solid); spires++; }
                else if (kind == 2) { Shelf(p, s, pal, tone, solid); shelves++; }
                else { Parasol(p, s, pal, tone, solid); parasols++; }
            }
            // under them: clumps of little ones, puffballs, coral fungus
            var real = (tk, tc, tg); var tu = new MeshKit(); tk = tu; tc = tu; tg = tu;   // the small plants are their own mesh, drawn only near you
            const float sc = 2.6f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += sc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += sc)
            {
                float px = x + GR(0f, sc), pz = z + GR(0f, sc); var roll = GR(0f, 1f); var s = GR(.8f, 1.4f);
                var th = Thick(px, pz); if (th < .05f) continue;
                var c = grow.Clear(px, pz); var want = c < 9f ? .55f : .45f; if (roll > want) continue;
                if (!ctx.IsLand(px, pz, 6f) || InNoGrass(px, pz, .5f) || NearBig(px, pz, .6f)) continue;
                var p = ctx.OnGround(px, pz); var pal = WindMesh.Pick(WindMesh.Patch(px, pz, .006f, 81f), Rainbow.Length); var sort = WindMesh.Pick(WindMesh.Patch(px, pz, .05f, 85f), 3);
                if (sort == 0)
                {
                    for (var k = 0; k < 4; k++) { var q = ctx.OnGround(p.x + GR(-.8f, .8f) * s, p.z + GR(-.8f, .8f) * s); var h = GR(.3f, .75f) * s; tk.Prism(stalk, q - up * .05f, up, .05f * s, h, 4); tc.Cone(capM[(pal + k % 2) % Rainbow.Length][k % 3], q + up * (h - .04f), .24f * s, .2f * s, 6, GR(0f, 60f)); }
                    little++;
                }
                else if (sort == 1)
                {
                    for (var k = 0; k < 3; k++) { var r = GR(.22f, .5f) * s; var q = ctx.OnGround(p.x + GR(-.7f, .7f) * s, p.z + GR(-.7f, .7f) * s) + up * r * .6f; if (k == 0 && puffs % 3 == 0) tg.Blob(capGlow[pal], q, new Vector3(r, r * .85f, r), grng, .12f); else tc.Blob(puffM, q, new Vector3(r, r * .85f, r), grng, .12f); }
                    puffs++;
                }
                else
                {
                    var m = coralM[(pal + 2) % Rainbow.Length];
                    for (var k = 0; k < 6; k++) { var d = (up + Quaternion.Euler(0, k * 60f + GR(-20f, 20f), 0) * Vector3.forward * GR(.2f, .6f)).normalized; var len = GR(.5f, 1.2f) * s; tc.Prism(m, p - up * .05f, d, .06f * s, len, 4, .5f, 0f, false); if (k % 2 == 0) tc.Prism(m, p + d * len * .55f, (d + Vector3.Cross(up, d) * .7f).normalized, .04f * s, len * .45f, 4, .5f, 0f, false); }
                    corals++;
                }
            }
            (tk, tc, tg) = real;
            // the open desert's own: silver sage, ocotillo, barrel cactus, in patches
            const float dc = 4.2f; var c2 = new Vector2(center.x, center.z);
            for (var x = ctx.MinX; x < ctx.MaxX; x += dc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += dc)
            {
                float px = x + GR(0f, dc), pz = z + GR(0f, dc); var roll = GR(0f, 1f); var sort = GR(0f, 1f); var s = GR(.8f, 1.3f);
                if (roll > Mathf.Lerp(.35f, .9f, Mathf.Clamp01((grow.Clear(px, pz) - 3f) / 9f)) || Forest(px, pz) > ForestFrom - .01f || Thick(px, pz) > .35f || WindMesh.Patch(px, pz, .02f, 86f) < .22f || grow.Clear(px, pz) < 2.5f || grow.Border(px, pz) <= 0f) continue;
                if (!ctx.IsLand(px, pz, 6f) || InNoGrass(px, pz, 1f) || InFootprint(ctx, px, pz, 2f) || Vector2.Distance(new Vector2(px, pz), c2) < 30f || GrowthField.Lean(ctx, px, pz, 1.5f) > 2.4f) continue;
                var p = ctx.OnGround(px, pz);
                if (sort < .5f)
                {
                    for (var k = 0; k < 3; k++) { var q = p + new Vector3(GR(-.6f, .6f), .3f, GR(-.6f, .6f)) * s; tc.Blob(sageM, q, new Vector3(GR(.5f, .8f), GR(.35f, .5f), GR(.5f, .8f)) * s, grng, .3f); if (k < 2) tc.Blob(sageFlower, q + up * .42f * s, Vector3.one * .12f * s, grng, 0f); }
                    sage++;
                }
                else if (sort < .8f)
                {
                    var tip = GlowM(new Color(1f, .35f, .15f), 2.2f);
                    for (var k = 0; k < 6; k++) { var d = (up + Quaternion.Euler(0, k * 60f + GR(-20f, 20f), 0) * Vector3.forward * GR(.2f, .45f)).normalized; var len = GR(2.4f, 4f) * s; tk.Prism(ocoM, p - up * .1f, d, .055f, len, 4, .5f, 0f, false); tg.Blob(tip, p + d * (len + .05f), new Vector3(.09f, .16f, .09f), grng, 0f); }
                    solid.Box(ocoM, p + up * 1f, new Vector3(.5f, 2f, .5f)); ocotillos++;
                }
                else
                {
                    tc.Blob(barrelM, p + up * .42f * s, new Vector3(.45f, .5f, .45f) * s, grng, .1f); tc.Blob(barrelFlower, p + up * .9f * s, new Vector3(.16f, .08f, .16f) * s, grng, 0f);
                    solid.Box(barrelM, p + up * .45f * s, new Vector3(.8f, .9f, .8f) * s); barrels++;
                }
            }
            // the Spore Trail's lantern puffballs, their colour turning through the rainbow along the trail; small lit caps on the faint ways
            foreach (var pts in sporeTrails)
                for (var i = 6; i < pts.Count - 2; i += 9)
                {
                    var d = pts[i + 1] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * ((i / 9) % 2 == 0 ? 1.5f : -1.5f);
                    if (NearBig(pts[i].x + sd.x, pts[i].z + sd.z, .8f)) continue;
                    var g = ctx.OnGround(pts[i].x + sd.x, pts[i].z + sd.z); var col = Rainbow[(i / 9) % Rainbow.Length];
                    mk.Prism(stalk, g - up * .1f, up + sd * .04f, .05f, 1.05f, 5, .6f); mk.Blob(GlowM(Color.Lerp(col, Color.white, .2f), 2.4f), g + up * 1.05f + sd * .04f, new Vector3(.17f, .2f, .17f), grng, .1f);
                    halos.Add(g + up * 1.05f, .55f, col, .6f); ArtistBits.PostCollider(ctx.Root, g, 1.2f, .15f); lanterns++;
                }
            foreach (var pts in faintWays)
                for (var i = 2; i < pts.Count - 2; i += 3)
                {
                    var d = pts[i + 1] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * (i % 2 == 0 ? .95f : -.95f); var g = ctx.OnGround(pts[i].x + sd.x, pts[i].z + sd.z);
                    mk.Prism(stalk, g - up * .05f, up, .04f, .3f, 4); mk.Cone(GlowM(Rainbow[(i / 3) % Rainbow.Length], 2f), g + up * .26f, .17f, .14f, 6);
                    if (i % 2 == 0) halos.Add(g + up * .35f, .4f, Rainbow[(i / 3) % Rainbow.Length], .5f);
                }
            // photos: along the Spore Trail, and inside the forest
            for (var i = 0; i < sporeTrails.Count && i < 4; i++) { var pts = sporeTrails[i]; var k = pts.Count / 2; Shot(ctx, "on the spore trail " + (i + 1), pts[k] + up * 1.6f, pts[Mathf.Min(pts.Count - 1, k + 7)] + up * 2.6f); }
            var roadShots = 0;
            for (var i = 20; i + 8 < walkPoints.Count && roadShots < 4; i += 25) { var (p, w) = walkPoints[i]; var (q, w2) = walkPoints[i + 8]; if (w != w2 || w >= 900 || Thick(p.x + 9f, p.z) + Thick(p.x - 9f, p.z) + Thick(p.x, p.z + 9f) + Thick(p.x, p.z - 9f) < 2.2f) continue; roadShots++; i += 200; Shot(ctx, "a road through the mushroom forest " + roadShots, p + up * 1.65f, q + up * 3.4f); }
            // the forest is its own set of meshes, drawn only out to GrownFar
            foreach (var go in new[] { tk.Build("Wilds forest stalks", ctx.Root, false), tc.Build("Soft wilds forest caps", ctx.Root, false), tg.Build("Soft wilds forest glow", ctx.Root, false) }) if (go != null) go.AddComponent<CullFar>().far = GrownFar;
            var under = tu.Build("Soft wilds forest undergrowth", ctx.Root, false); if (under != null) under.AddComponent<CullFar>().far = 110f;
            Debug.Log($"Soft wilds forest undergrowth: {tu.VertexCount / 3} triangles, drawn out to 110 m");
            Debug.Log($"The Psychedelic Wilds timing: growing and building the forest {sw.ElapsedMilliseconds} ms");
            Debug.Log($"The Psychedelic Wilds: the forest's meshes: {tk.VertexCount / 3 + tc.VertexCount / 3 + tg.VertexCount / 3} triangles in all, drawn out to {GrownFar:0} m");
            Debug.Log($"The Psychedelic Wilds grew {elders} elders, {toads} toadstools, {spires} spires, {shelves} shelf mushrooms, {parasols} parasols, {little} clumps of little ones, {puffs} puffballs, {corals} corals; in the desert {sage} sage, {ocotillos} ocotillos, {barrels} barrel cacti; {lanterns} lantern puffballs on the trail");
        }

        // ---------------------------------------------------------------- the shapes
        /// A domed cap: its rim at 'c', 'r' wide and 'h' high, the lip hanging 'lip' below the rim, a little uneven.
        void Dome(MeshKit mk, Material m, Vector3 c, float r, float h, int sides, float wob, float lip)
        {
            var up = Vector3.up; var yaw = GR(0f, 6.283f); ringSides = sides;
            for (var k = 0; k < sides; k++)
            {
                var a = yaw + k * Mathf.PI * 2f / sides; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r * (1f + GR(-wob, wob)));
                ringBuf[0, k] = c + o * .93f - up * lip; ringBuf[1, k] = c + o; ringBuf[2, k] = c + o * .78f + up * h * .55f; ringBuf[3, k] = c + o * .42f + up * h * .9f;
            }
            var apex = c + up * h; var inside = c + up * h * .3f;
            for (var k = 0; k < sides; k++)
            {
                var j = (k + 1) % sides;
                for (var i = 0; i < 3; i++) mk.Quad(m, ringBuf[i, k], ringBuf[i, j], ringBuf[i + 1, j], ringBuf[i + 1, k], inside);
                mk.Tri(m, ringBuf[3, k], ringBuf[3, j], apex, inside);
            }
        }

        /// The glowing gills under the dome just made, in two colours turn about.
        void Gills(Material a, Material b, Vector3 c, float h)
        {
            var hub = c + Vector3.up * h * .2f; var above = c + Vector3.up * h;
            for (var k = 0; k < ringSides; k++) tg.Tri(k % 2 == 0 ? a : b, ringBuf[0, k], ringBuf[0, (k + 1) % ringSides], hub, above);
        }

        void Stalk(Vector3 p, Vector3 top, float r0, float bow, MeshKit solid, int sides = 6)
        {
            var up = Vector3.up; var side = Vector3.Cross(up, (top - p).normalized + Vector3.right * .01f).normalized * bow;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .4f); rad.Add(r0 * 1.5f); spine.Add(Vector3.Lerp(p, top, .5f) + side); rad.Add(r0); spine.Add(top); rad.Add(r0 * .8f);
            Grown.Tube(tk, stalk, spine, rad, sides, false);
            if (solid != null) solid.Box(stalk, p + up * 1.3f + (top - p) * (1.3f / Mathf.Max(2f, top.y - p.y)) * .5f, new Vector3(r0 * 2.3f + .1f, 3f, r0 * 2.3f + .1f));
        }

        /// A toadstool: a bent pale stalk with a ring on it, a domed cap with pale spots, glowing gills.
        void Toadstool(Vector3 p, float s, int pal, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 2.7f + 2.2f * s; var r0 = .16f * s + .12f; var capR = 1.5f + 1.5f * s;
            var top = p + up * h + Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * GR(0f, .9f) * s;
            Stalk(p, top, r0, GR(-.4f, .4f) * s, solid);
            tk.Prism(stalk, Vector3.Lerp(p, top, .78f), up, r0 * 2.1f, .1f, 6, .6f);
            var c = top - up * .05f; Dome(tc, capM[pal][tone], c, capR, capR * .5f, s > 1.4f ? 10 : 8, .06f, capR * .12f); Gills(capGlow[pal], capGlow[(pal + 1) % capGlow.Length], c, capR * .5f);
            if (s > 1.1f) for (var k = 0; k < 3; k++) { var o = Quaternion.Euler(0, k * 120f + GR(-30f, 30f), 0) * Vector3.forward; tc.Blob(spotM, c + o * capR * .58f + up * capR * .36f, new Vector3(.2f, .07f, .2f) * capR, grng, .1f); }
        }

        /// A spire: a tall thin stalk under a pointed cap.
        void Spire(Vector3 p, float s, int pal, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 4f + 4.5f * s; var r0 = .1f * s + .1f; var capR = .9f + .5f * s; var capH = 2f + 1.6f * s;
            var top = p + up * h + Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * GR(0f, 1.3f) * s;
            Stalk(p, top, r0, GR(-.6f, .6f) * s, solid, 5);
            tc.Cone(capM[pal][tone], top - up * .25f, capR, capH, 8, GR(0f, 45f));
            tc.Prism(capM[pal][(tone + 1) % 3], top - up * .45f, up, capR * 1.12f, .22f, 8, .9f, GR(0f, 45f));
            tg.Prism(capGlow[pal], top - up * .53f, up, capR * 1.04f, .05f, 8);
        }

        /// A shelf mushroom: a thick stalk under a wide flat cap, smaller shelves stepping down one side.
        void Shelf(Vector3 p, float s, int pal, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 2.9f + 1.7f * s; var r0 = .22f * s + .16f; var capR = 1.6f + 1.7f * s; var thick = .26f + .12f * s;
            var top = p + up * h;
            Stalk(p, top, r0, GR(-.2f, .2f) * s, solid, 7);
            var o = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward;
            for (var k = 0; k < 3; k++)
            {
                var y = h - k * (1.1f + .3f * s); if (k > 0 && y < 2.5f) break;
                var r = k == 0 ? capR : capR * (.5f - k * .1f); var c = p + up * y + (k == 0 ? Vector3.zero : Quaternion.Euler(0, k * 140f, 0) * o * (r * .8f + r0));
                var yaw = GR(0f, 36f);
                tc.Prism(capM[pal][(tone + k) % 3], c, up, r, thick, 10, .72f, yaw);
                tg.Prism(capGlow[(pal + k) % capGlow.Length], c - up * .08f, up, r * .95f, .05f, 10, 1f, yaw);
            }
        }

        /// A parasol: a slender leaning stalk, a wide thin cap with a hanging lip, lit threads trailing under it.
        void Parasol(Vector3 p, float s, int pal, int tone, MeshKit solid)
        {
            var up = Vector3.up; var h = 3.6f + 3f * s; var r0 = .08f * s + .09f; var capR = 1.8f + 1.6f * s;
            var top = p + up * h + Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * GR(.3f, 1.6f) * s;
            Stalk(p, top, r0, GR(-.7f, .7f) * s, solid, 5);
            var c = top - up * .05f; var lip = capR * .26f; Dome(tc, capM[pal][tone], c, capR, capR * .24f, 9, .09f, lip); Gills(capGlow[pal], capGlow[(pal + 2) % capGlow.Length], c, capR * .24f);
            for (var k = 0; k < 4; k++) { var a = GR(0f, 6.283f); Grown.Strand(tg, capGlow[(pal + k % 2) % capGlow.Length], c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * capR * .8f - up * lip * .8f, GR(.4f, .9f), .07f, a); }
        }

        /// An Elder: a huge old toadstool, its dark cap twenty metres up over striped glowing gills, shelves up its
        /// stalk, long lit threads hanging from the lip.
        void Elder(Vector3 p, float s, int pal, MeshKit solid)
        {
            var up = Vector3.up; var h = 17f * s; var r0 = 1.05f * s; var capR = 10f * s;
            var top = p + up * h + Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * GR(0f, 2f);
            spine.Clear(); rad.Clear();
            spine.Add(p - up * .8f); rad.Add(r0 * 1.8f); spine.Add(p + up * 2f); rad.Add(r0 * 1.1f); spine.Add(Vector3.Lerp(p, top, .55f)); rad.Add(r0 * .85f); spine.Add(top); rad.Add(r0 * .7f);
            Grown.Tube(tk, stalk, spine, rad, 9, false);
            solid.Box(stalk, p + up * 1.5f, new Vector3(r0 * 2.4f, 3.4f, r0 * 2.4f));
            var c = top - up * .1f; Dome(tc, elderM[pal], c, capR, capR * .45f, 14, .05f, capR * .1f); Gills(capGlow[pal], capGlow[(pal + 3) % capGlow.Length], c, capR * .45f);
            for (var k = 0; k < 6; k++) { var o = Quaternion.Euler(0, k * 60f + GR(-20f, 20f), 0) * Vector3.forward; tc.Blob(spotM, c + o * capR * GR(.4f, .7f) + up * capR * .3f, new Vector3(.12f, .04f, .12f) * capR, grng, .1f); }
            for (var k = 0; k < 3; k++)
            {
                var o = Quaternion.Euler(0, k * 130f + GR(0f, 60f), 0) * Vector3.forward; var r = GR(1.5f, 2.4f) * s; var at = Vector3.Lerp(p, top, .32f + k * .16f) + o * (r * .8f + r0 * .8f); var yaw = GR(0f, 36f);
                tc.Prism(capM[pal][k % 3], at, up, r, .34f, 9, .7f, yaw); tg.Prism(capGlow[(pal + 1) % capGlow.Length], at - up * .08f, up, r * .94f, .05f, 9, 1f, yaw);
            }
            for (var k = 0; k < 10; k++) { var a = GR(0f, 6.283f); Grown.Strand(tg, capGlow[(pal + k % 3) % capGlow.Length], c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * capR * GR(.7f, .9f) - up * capR * .08f, GR(1.5f, 4f), .12f, a); }
        }

        // ---------------------------------------------------------------- the hidden places
        /// The Kaleido Pool: a round pool in three rings of deep colour, rocks round its rim,
        /// stepping mushrooms out to a wide one in the middle to sit on.
        void KaleidoPool(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face); const float R = 6f;
            Ring(c, R + 1.6f);
            var level = 0f; for (var k = 0; k < 8; k++) level += ctx.Ground(c.x + Mathf.Cos(k * .785f) * R, c.z + Mathf.Sin(k * .785f) * R); level = level / 8f + .1f;
            var w = new Vector3(c.x, level, c.z);
            mk.Prism(WorldMaterials.Glow(new Color(.1f, .3f, .75f), .5f), w - up * .5f, up, R, .5f, 28); mk.Prism(WorldMaterials.Glow(new Color(.45f, .2f, .8f), .5f), w - up * .47f, up, R * .64f, .5f, 22, 1f, 9f); mk.Prism(WorldMaterials.Glow(new Color(.9f, .25f, .5f), .5f), w - up * .44f, up, R * .32f, .5f, 16, 1f, 4f);
            for (var k = 0; k < 20; k++)
            {
                var a = k * Mathf.PI / 10f + GR(-.08f, .08f); var q = new Vector3(c.x + Mathf.Cos(a) * (R + .4f), 0, c.z + Mathf.Sin(a) * (R + .4f)); q.y = Mathf.Max(ctx.Ground(q.x, q.z), level - .2f);
                if (Mathf.Abs(Vector3.SignedAngle(face, new Vector3(q.x - c.x, 0, q.z - c.z), up)) < 14f) continue;   // the way in stays open
                var rr = new Vector3(GR(.8f, 1.3f), GR(.5f, 1f), GR(.7f, 1.1f)); mk.Blob(geodeRock, q + up * .2f, rr, grng, .3f); solid.Box(geodeRock, q + up * .2f, rr * 1.5f);
            }
            for (var k = 0; k < 4; k++)
            {
                var q = w + face * (R - 1.1f - k * 1.25f) + sd * (k % 2 == 0 ? .3f : -.3f);
                mk.Prism(stalk, q - up * .5f, up, .18f, .72f, 6); mk.Prism(capM[k % Rainbow.Length][0], q + up * .2f, up, .62f, .14f, 9, .75f, k * 13f);
                solid.Box(stalk, q + up * .05f, new Vector3(1.1f, .58f, 1.1f));
            }
            mk.Prism(stalk, w - up * .5f, up, .4f, .75f, 8); mk.Prism(capM[1][1], w + up * .22f, up, 1.5f, .2f, 12, .78f);
            solid.Box(stalk, w + up * .06f, new Vector3(2.6f, .7f, 2.6f));
            Interact.Seat(plife.transform, w + up * .48f, face, "Sit in the middle of the pool");
            for (var k = 0; k < 6; k++) { var a = k * 1.05f + .4f; halos.Add(w + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * .7f + up * .5f, 1.6f, Rainbow[k], .4f); }
            ArtistBits.PointLight(ctx.Root, w + up * 2.5f, new Color(.5f, .7f, 1f), 18f, 1.6f);
            Shot(ctx, "the kaleido pool", c + face * 12f + sd * 3f + up * 2.2f, w + up * .3f);
        }

        /// The Cathedral Cap: one colossal mushroom whose cap roofs a whole clearing, its gills striped with light
        /// overhead and threads of light hanging down; little stools under it to sit and look up.
        void CathedralCap(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face); const float H = 17f, R = 15f;
            var foot = ctx.OnGround(c.x - face.x * 4f, c.z - face.z * 4f); Ring(foot, 3.4f); BigOne(foot.x, foot.z, 3.4f);
            var top = foot + up * H + face * 3f;
            spine.Clear(); rad.Clear();
            spine.Add(foot - up * .8f); rad.Add(3.4f); spine.Add(foot + up * 2.4f); rad.Add(2f); spine.Add(Vector3.Lerp(foot, top, .55f) - face * .8f); rad.Add(1.5f); spine.Add(top); rad.Add(1.2f);
            Grown.Tube(tk, stalk, spine, rad, 11, false);
            solid.Box(stalk, foot + up * 2f, new Vector3(4.4f, 4.4f, 4.4f));
            tk.Prism(stalk, Vector3.Lerp(foot, top, .8f), up, 2.6f, .25f, 11, .6f);
            Dome(tc, elderM[5], top, R, R * .42f, 24, .04f, R * .09f); Gills(capGlow[0], capGlow[2], top, R * .42f);
            for (var k = 0; k < 9; k++) { var o = Quaternion.Euler(0, k * 40f + GR(-12f, 12f), 0) * Vector3.forward; tc.Blob(spotM, top + o * R * GR(.35f, .72f) + up * R * .28f, new Vector3(1.3f, .4f, 1.3f) * GR(.8f, 1.4f), grng, .1f); }
            for (var k = 0; k < 34; k++) { var a = GR(0f, 6.283f); var r = GR(4f, R * .9f); Grown.Strand(tg, capGlow[k % capGlow.Length], top + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r + up * R * .42f * .2f * (1f - r / R), GR(1.5f, 5f), .13f, a); }
            for (var k = 0; k < 5; k++)
            {
                var o = Quaternion.Euler(0, YawOf(face) - 60f + k * 30f, 0) * Vector3.forward; var q = ctx.OnGround(c.x + o.x * 4.6f, c.z + o.z * 4.6f);
                mk.Prism(stalk, q - up * .2f, up, .2f, .58f, 7); mk.Prism(capM[k % Rainbow.Length][1], q + up * .36f, up, .5f, .14f, 9, .7f, k * 11f);
                solid.Box(stalk, q + up * .22f, new Vector3(.8f, .5f, .8f)); Ring(q, .8f);
                Interact.Seat(plife.transform, q + up * .54f, FaceTo(q, foot), "Sit under the great cap");
            }
            ArtistBits.PointLight(ctx.Root, c + up * 7f, new Color(1f, .55f, .8f), 30f, 1.9f); ArtistBits.PointLight(ctx.Root, foot + face * 5f + up * 2.5f, new Color(1f, .8f, .5f), 12f, 1.2f);
            Shot(ctx, "the cathedral cap", c + face * 22f + sd * 5f + up * 1.7f, foot + up * 9f);
            Shot(ctx, "under the cathedral cap", c + face * 4.6f + up * 1.3f, top - up * 1f);
        }

        /// The Geode: a ring of dark rock leaning in like a split stone, its inside lined with crystals of light, a
        /// crystal to sit on in the middle.
        void Geode(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = FaceTo(c, wayIn); var sd = Vector3.Cross(up, face); const float R0 = 4.2f; var yaw0 = YawOf(face);
            Ring(c, 5.6f);
            Color[] lights = { new Color(.7f, .45f, 1f), new Color(.35f, .85f, 1f), new Color(1f, .5f, .85f) };
            for (var k = 0; k < 10; k++)
            {
                if (k == 0) continue;   // the way in
                var o = Quaternion.Euler(0, yaw0 + k * 36f, 0) * Vector3.forward; var q = ctx.OnGround(c.x + o.x * R0, c.z + o.z * R0); var lean = (up - o * GR(.24f, .34f)).normalized; var len = GR(5.6f, 7.4f);
                tk.Prism(geodeRock, q - up * .7f, lean, GR(1.5f, 1.85f), len, 5, .42f, GR(0f, 70f));
                solid.Box(geodeRock, q + up * 2.1f - o * .5f, new Vector3(2.7f, 4.6f, 2.2f), Quaternion.LookRotation(o));
                for (var j = 0; j < 3; j++)
                {
                    var col = lights[(k + j) % lights.Length]; var from = q - o * 1.25f + up * (.5f + j * 1.25f) - o * j * .3f; var d = (-o + up * GR(.2f, .7f) + Vector3.Cross(up, o) * GR(-.5f, .5f)).normalized; var l = GR(.8f, 1.6f); var r = GR(.16f, .26f);
                    mk.Prism(WorldMaterials.Glow(Color.Lerp(col, Color.white, .3f), .9f), from, d, r, l, 6, .6f); mk.Cone(WorldMaterials.Glow(Color.Lerp(col, Color.white, .5f), 1.3f), from + d * l, r * .6f, r * 1.6f, 6);
                }
                if (k % 3 == 0) halos.Add(q - o * 1.6f + up * 1.6f, 1.1f, lights[k % lights.Length], .5f);
            }
            var seat = ctx.OnGround(c.x, c.z);
            mk.Prism(WorldMaterials.Glow(new Color(.85f, .75f, 1f), .7f), seat - up * .2f, up, .55f, .68f, 6, .85f, 15f); solid.Box(geodeRock, seat + up * .24f, new Vector3(1f, .5f, 1f));
            Interact.Seat(plife.transform, seat + up * .52f, face, "Sit inside the geode");
            ArtistBits.PointLight(ctx.Root, c + up * 2.4f, new Color(.72f, .52f, 1f), 12f, 2f);
            Shot(ctx, "the geode", c + face * 11f + sd * 2.5f + up * 1.65f, c + up * 2.4f);
            Shot(ctx, "inside the geode", c + face * 1.6f + up * 1.5f, c - face * 4f + up * 2.6f);
        }
    }
}
