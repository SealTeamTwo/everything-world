using System.Collections.Generic;
using UnityEngine;
using static EverythingWorld.World.PlaceTools;

namespace EverythingWorld.World
{
    /// The Bayou's woods, grown by rule round everything that was laid out by hand, and shaped by the water.
    /// Along every bank and out into the shallows stands the wet wood: bald cypress on flared feet with their knees
    /// round them, and bottle-footed tupelo. Their trunks are tall and bare, so the water always shows between them;
    /// each stretch of bank has turned its own colour, olive, gold or rust. At the water's edge: cane brakes taller
    /// than you, blue flag iris, more knees.
    /// Back from the water, on the higher ground, the hammocks: live oaks with limbs that dip to the ground and rise
    /// again, young oaks and cabbage palms between them, all hung with grey moss, and underneath a thicket of
    /// palmetto, fern and beautyberry that closes the view. Between the hammocks the swamp-grass meadows stay open.
    /// The Wisp Swamp keeps its own trees.
    /// New ways through: the Firefly Trace, a narrow dirt track joining the outer clearings and places to one
    /// another, a jar of fireflies on a cane pole every few steps; and three hidden places, each down a faint way:
    /// the Gator Hole, the Bottle Tree and the Grandfather Oak.
    public partial class BayouKit
    {
        const float GrownFar = 240f;
        GrowthField grow; MeshKit tk, tl, tm, tu, scrap; bool scrapping; System.Random grng;
        readonly List<Vector3> keepClear = new List<Vector3>(), hidden = new List<Vector3>();
        readonly List<List<Vector3>> faintWays = new List<List<Vector3>>(), traces = new List<List<Vector3>>();
        readonly Dictionary<(int, int), List<Vector3>> bigOnes = new Dictionary<(int, int), List<Vector3>>();
        readonly Dictionary<(int, int), float> wetMemo = new Dictionary<(int, int), float>();
        readonly List<Vector3> spine = new List<Vector3>(); readonly List<float> rad = new List<float>();
        Material[][] cypM; Material[] tupM; Material oakLeafA, oakLeafB, youngLeaf, palmM, palmM2, palmTrunk, fanM, fernM, bushM, berryM, caneM, irisLeaf, irisM, traceM, faintM, gatorM, mudM, padM, tyreM;
        static readonly Color Firefly = new Color(.8f, 1f, .32f);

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

        /// Roughly how far the nearest water is: 0 (in it), 5, 12, 24, or 99 (dry ground).
        float Wet(float x, float z)
        {
            var key = (Mathf.FloorToInt(x / 3f), Mathf.FloorToInt(z / 3f));
            if (wetMemo.TryGetValue(key, out var d)) return d;
            float cx = key.Item1 * 3f + 1.5f, cz = key.Item2 * 3f + 1.5f;
            d = WaterAt(cx, cz, 0f, out _) ? 0f : WaterAt(cx, cz, 5f, out _) ? 5f : WaterAt(cx, cz, 12f, out _) ? 12f : WaterAt(cx, cz, 24f, out _) ? 24f : 99f;
            wetMemo[key] = d; return d;
        }
        bool InSwamp(float x, float z, float pad) { foreach (var (c, r) in swampPools) { float dx = x - c.x, dz = z - c.z, rr = r + pad; if (dx * dx + dz * dz < rr * rr) return true; } return false; }

        /// Where the higher ground has grown over into hammock.
        static float Hammock(float x, float z) => Mathf.PerlinNoise(x * .008f + 7f, z * .008f + 2f);
        const float HammockFrom = .44f;

        /// How thick the growth is at a spot, 0 (open) to 1 (deep wood).
        float Thick(float x, float z)
        {
            if (grow == null) return 0f;
            var edge = grow.Border(x, z); if (edge <= 0f) return 0f;
            var c = grow.Clear(x, z); if (c < 1.6f) return 0f;
            if (InSwamp(x, z, 5f)) return 0f;
            var d = Wet(x, z); var ham = Mathf.SmoothStep(0f, 1f, (Hammock(x, z) - HammockFrom) / .08f);
            var deep = Mathf.SmoothStep(0f, 1f, (c - 3.5f) / 7f);   // well away from anything laid out by hand, the wood closes in whatever the ground
            var wood = d <= 0f ? .35f : d <= 12f ? Mathf.Max(.8f, deep) : d <= 24f ? Mathf.Max(.55f, Mathf.Max(ham, deep)) : Mathf.Max(ham, deep);
            return Mathf.SmoothStep(0f, 1f, (c - 1.6f) / 6f) * wood * edge;
        }

        void GrowthMaterials()
        {
            Material F(Color c) => WorldMaterials.Surface(c, Surface.Foliage);
            Material P(Color c) => WorldMaterials.Surface(c, Surface.Painted);
            var olive = new Color(.4f, .52f, .24f); var gold = new Color(.78f, .66f, .2f); var rust = new Color(.74f, .36f, .14f);
            cypM = new[] { new[] { F(olive), F(Color.Lerp(olive, gold, .35f)) }, new[] { F(gold), F(Color.Lerp(gold, Color.white, .2f)) }, new[] { F(rust), F(Color.Lerp(rust, gold, .4f)) } };
            tupM = new[] { F(new Color(.9f, .78f, .26f)), F(new Color(.62f, .7f, .26f)), F(new Color(.86f, .5f, .2f)) };
            oakLeafA = F(new Color(.2f, .32f, .17f)); oakLeafB = F(new Color(.27f, .4f, .19f)); youngLeaf = F(new Color(.36f, .5f, .2f));
            palmM = F(new Color(.34f, .5f, .3f)); palmM2 = F(new Color(.5f, .64f, .34f)); palmTrunk = WorldMaterials.Surface(new Color(.56f, .5f, .42f), Surface.Bark);
            fanM = F(new Color(.42f, .58f, .36f)); fernM = F(new Color(.5f, .68f, .3f)); bushM = F(new Color(.3f, .44f, .24f)); berryM = P(new Color(.85f, .25f, .75f));
            caneM = F(new Color(.74f, .76f, .42f)); irisLeaf = F(new Color(.36f, .56f, .4f)); irisM = P(new Color(.38f, .42f, 1f));
            traceM = WorldMaterials.Surface(new Color(.56f, .44f, .3f), Surface.Ground); faintM = WorldMaterials.Surface(new Color(.44f, .38f, .26f), Surface.Ground);
            gatorM = WorldMaterials.Surface(new Color(.2f, .27f, .16f), Surface.Stone); mudM = WorldMaterials.Surface(Mud, Surface.Ground); padM = F(new Color(.36f, .56f, .26f)); tyreM = WorldMaterials.Solid(new Color(.07f, .07f, .07f));
        }

        // ---------------------------------------------------------------- the ways through, the hidden places, the field
        void GrowWays(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            GrowthMaterials(); grng = new System.Random(1973);
            hidden.Clear(); faintWays.Clear(); traces.Clear(); bigOnes.Clear(); wetMemo.Clear();
            grow = null; var field = new GrowthField(ctx, 30f);
            var c2 = new Vector2(center.x, center.z);
            var memo = new Dictionary<(int, int), float>();
            float Raw(float x, float z)
            {
                if (!ctx.IsLand(x, z, 10f) || InNoGrass(x, z, 2f) || InFootprint(ctx, x, z, 5f) || InKeep(x, z, 1.5f) || WaterAt(x, z, 4f, out _) || InSwamp(x, z, 6f)) return -1f;
                if (Vector2.Distance(new Vector2(x, z), c2) < 30f) return -1f;
                return Hammock(x, z) > HammockFrom ? 0f : .4f;   // the trace likes the hammocks
            }
            float Cost(float x, float z)
            {
                var key = (Mathf.RoundToInt(x * 2f), Mathf.RoundToInt(z * 2f));
                if (!memo.TryGetValue(key, out var known)) memo[key] = known = Raw(x, z);
                return known < 0f ? -1f : NearPath(x, z, 8f) ? 1.4f : known;
            }
            // the Firefly Trace: the outer clearings and places joined to one another, each to the next round the land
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
                var pts = GrownTrail(ctx, mk, way, 1000 + i, traceM, 1.4f); if (pts == null) continue;
                traces.Add(pts); laid += pts.Count * 2f;
            }
            var tTrails = sw.ElapsedMilliseconds;
            // three hidden places in the hammocks: gentle dry ground, well away from every road and from each other
            var cands = new List<(float lean, Vector3 p)>(); int spots = 0, wooded = 0;
            for (var x = ctx.MinX; x < ctx.MaxX; x += 10f)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += 10f)
            {
                if (!ctx.IsLand(x, z, 10f)) continue;
                spots++; if (Wet(x, z) <= 12f || Hammock(x, z) > HammockFrom + .04f) wooded++;
                if (!ctx.IsLand(x, z, 45f) || Cost(x, z) < 0f || NearPath(x, z, 26f) || InFootprint(ctx, x, z, 28f) || InKeep(x, z, 9f) || Hammock(x, z) < HammockFrom + .03f) continue;
                if (WaterAt(x, z, 18f, out _) || InSwamp(x, z, 22f)) continue;
                var crowded = false; foreach (var c in noGrass) if (c.y > 5.01f && (c.x - x) * (c.x - x) + (c.z - z) * (c.z - z) < (c.y + 18f) * (c.y + 18f)) crowded = true;
                if (crowded) continue;
                var lean = GrowthField.Lean(ctx, x, z, 9f); if (lean > 2.4f) continue;
                cands.Add((lean, ctx.OnGround(x, z)));
            }
            cands.Sort((a, b) => a.lean.CompareTo(b.lean));
            foreach (var (_, p) in cands)
            {
                if (hidden.Count >= 3) break;
                var ok = true; foreach (var h in hidden) if ((h - p).sqrMagnitude < 130f * 130f) ok = false;
                if (!ok) continue;
                Vector3 join = p; var bd = float.MaxValue; foreach (var (q, _) in walkPoints) { var dd = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z); if (dd < bd) { bd = dd; join = q; } }
                if (bd > 110f * 110f) continue;
                var way = GrowthField.FindWay(ctx, new Vector2(join.x, join.z), new Vector2(p.x, p.z), Cost, 3f, 2.6f, 6f);
                if (way == null) continue;
                var pts = GrownTrail(ctx, mk, way, 2000 + hidden.Count, faintM, .8f); if (pts == null) continue;
                hidden.Add(p); faintWays.Add(pts);
            }
            // the field of clear ground: roads, lanes, traces, places, clearings, whatever the old wilds left standing
            foreach (var (p, w) in walkPoints)
            {
                if (w >= 2000) field.Stamp(p.x, p.z, .7f, 2.2f, .6f);
                else if (w >= 1000) field.Stamp(p.x, p.z, .9f, 1.25f);
                else field.Stamp(p.x, p.z, 3.1f);
            }
            foreach (var c in noGrass) field.Stamp(c.x, c.z, c.y + 1f);
            foreach (var c in keepClear) field.Stamp(c.x, c.z, c.y);
            foreach (var a in ctx.Artists) field.Stamp(a.x, a.z, Foot(a) + 6f);
            field.Stamp(center.x, center.z, 30f);
            for (var i = 0; i < hidden.Count; i++) field.Stamp(hidden[i].x, hidden[i].z, i % 3 == 0 ? 10f : i % 3 == 1 ? 7.5f : 15f);
            grow = field; life.enclosed = p => GrowthField.Enclosed(Thick, p);
            Debug.Log($"Southern Rock Bayou timing: firefly trace {tTrails} ms, hidden places and field {sw.ElapsedMilliseconds - tTrails} ms");
            Debug.Log($"Southern Rock Bayou: {wooded * 100 / Mathf.Max(1, spots)}% of the land is wood; the Firefly Trace has {traces.Count} stretches ({laid:0} m) from {nodes.Count} places, {hidden.Count} hidden places (from {cands.Count} spots)");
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
            tk = new MeshKit(); tl = new MeshKit(); tm = new MeshKit(); tu = new MeshKit(); var up = Vector3.up; var sw = System.Diagnostics.Stopwatch.StartNew();
            int myrtles = 0, bigOaks = 0, cypress = 0, wading = 0, tupelos = 0, youngOaks = 0, palms = 0, fans = 0, ferns = 0, bushes = 0, canes = 0, irises = 0, knees = 0, logs = 0, jars = 0;
            for (var i = 0; i < hidden.Count; i++)
            {
                var way = faintWays[i]; var wayIn = way[Mathf.Max(0, way.Count - 6)];
                if (i % 3 == 0) GatorHole(ctx, mk, solid, hidden[i], wayIn); else if (i % 3 == 1) BottleTree(ctx, mk, solid, hidden[i], wayIn); else GrandfatherOak(ctx, mk, solid, hidden[i], wayIn);
            }
            var hamShots = new List<Vector3>(); var wetShots = new List<Vector3>();
            // the live oaks, deep in each hammock
            const float gc = 15f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += gc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += gc)
            {
                float px = x + GR(0f, gc), pz = z + GR(0f, gc); var roll = GR(0f, 1f); var s = GR(1.25f, 1.8f);
                if (roll > .85f || Thick(px, pz) < .6f || grow.Clear(px, pz) < 12f || Wet(px, pz) < 99f) continue;
                if (!ctx.IsLand(px, pz, 20f) || GrowthField.Lean(ctx, px, pz, 4f) > 2.4f || NearBig(px, pz, 12f)) continue;
                GrownOak(ctx, ctx.OnGround(px, pz), s, solid, 6, false); BigOne(px, pz, 2.6f); bigOaks++;
                if (hamShots.Count < 2 && grow.Clear(px, pz) > 13f && (hamShots.Count == 0 || (hamShots[0] - new Vector3(px, hamShots[0].y, pz)).sqrMagnitude > 120f * 120f)) hamShots.Add(ctx.OnGround(px, pz));
            }
            // the trees
            const float cell = 4.7f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += cell)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += cell)
            {
                float px = x + GR(0f, cell), pz = z + GR(0f, cell); var roll = GR(0f, 1f); var stray = GR(0f, 1f); var size = GR(0f, 1f);
                var th = Thick(px, pz); if (th < .12f) continue;
                var inWater = WaterAt(px, pz, 0f, out var surface); var d = inWater ? 0f : Wet(px, pz);
                if (!ctx.IsLand(px, pz, 8f) || NearBig(px, pz, 2.2f)) continue;
                var c = grow.Clear(px, pz); if (c < 3.2f) continue; var s = c < 6f ? .55f + size * .35f : .8f + size * .55f;
                var pal = WindMesh.Pick(WindMesh.Patch(px, pz, .007f, 61f), 3);
                if (inWater || d <= 12f)
                {
                    var g = ctx.Ground(px, pz); var depth = inWater ? surface - g : 0f;
                    if (depth > 1.1f || roll > th * (inWater ? 1.3f : .85f)) continue;
                    var p = new Vector3(px, g, pz); var wy = inWater ? surface : -999f;
                    if (WindMesh.Patch(px, pz, .02f, 62f) < .3f != stray > .85f) { Tupelo(ctx, p, s, pal, solid); tupelos++; }
                    else { GrownCypress(ctx, p, s, pal, wy, solid); cypress++; }
                    if (inWater) wading++;
                    if (!inWater && wetShots.Count < 2 && c > 8f && c < 14f && (wetShots.Count == 0 || (wetShots[0] - p).sqrMagnitude > 150f * 150f)) wetShots.Add(p);
                }
                else
                {
                    if (roll > th * 1.15f || GrowthField.Lean(ctx, px, pz, 1.5f) > 2.8f) continue;
                    var p = ctx.OnGround(px, pz); var kind = WindMesh.Pick(WindMesh.Patch(px, pz, .012f, 63f), 3); if (stray > .8f) kind = (kind + 1) % 3;
                    if (kind == 0) { Palm(p, s, solid); palms++; }
                    else if (kind == 1) { YoungOak(p, s, solid); youngOaks++; }
                    else if (stray < .4f) { GrownCypress(ctx, p, s * .9f, pal, -999f, solid); cypress++; }
                    else if (stray < .6f) { Palm(p, s, solid); palms++; }
                    else { YoungOak(p, s, solid); youngOaks++; }
                }
            }
            // under them: palmetto, fern and beautyberry in the hammocks; cane, iris and knees at the water's edge
            const float sc = 2.6f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += sc)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += sc)
            {
                float px = x + GR(0f, sc), pz = z + GR(0f, sc); var roll = GR(0f, 1f); var s = GR(.8f, 1.35f);
                var th = Thick(px, pz); if (th < .05f) continue;
                if (!ctx.IsLand(px, pz, 6f) || InNoGrass(px, pz, .5f) || NearBig(px, pz, .6f) || WaterAt(px, pz, .3f, out _)) continue;
                var p = ctx.OnGround(px, pz); var d = Wet(px, pz);
                if (d <= 5f)
                {
                    var patch = WindMesh.Patch(px, pz, .03f, 64f);
                    if (patch > .45f) { if (roll > .9f) continue; CaneClump(ctx, p, s); canes++; }
                    else if (patch > .25f) { if (roll > .5f) continue; Iris(ctx, p, s); irises++; }
                    else { if (roll > .2f) continue; for (var k = 0; k < 4; k++) { var q = ctx.OnGround(p.x + GR(-1f, 1f), p.z + GR(-1f, 1f)); tk.Cone(bark, q - up * .15f, GR(.14f, .24f), GR(.4f, 1f), 5); } knees++; }
                    continue;
                }
                if (d <= 12f) { if (roll > .42f) continue; if (roll < .2f) { Fan(ctx, p, s * .9f); fans++; } else { Fern(ctx, p, s * 1.2f); ferns++; } continue; }   // sparse under the cypress, so the water shows
                var c = grow.Clear(px, pz); var sort = WindMesh.Pick(WindMesh.Patch(px, pz, .05f, 65f), 4); var tall = GR(0f, 1f);
                if (roll < .012f && c > 9f)
                {
                    var dir = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward; var len = GR(3.5f, 6f); var b = ctx.OnGround(p.x + dir.x * len, p.z + dir.z * len);
                    if (Mathf.Abs(b.y - p.y) < 1f) { var run = (b - p).normalized; tk.Prism(bark, p + up * .28f, run, .34f, len, 6, .8f); tl.Blob(mossM, p + run * len * .4f + up * .55f, new Vector3(.9f, .22f, .5f), grng, .3f); solid.Box(bark, (p + b) / 2f + up * .3f, new Vector3(.7f, .7f, len), Quaternion.LookRotation(run)); logs++; }
                    continue;
                }
                if (roll > (c < 9f ? .85f : .95f) * Mathf.Clamp01(th * 1.3f)) continue;
                if (c > 6f && tall < .3f) { var hh = GR(1.9f, 3.2f) * s; tu.Prism(bark, p - up * .1f, up, .07f, hh * .6f, 4, .6f, 0f, false); tu.Blob(tall < .15f ? bushM : youngLeaf, p + up * hh * .62f, new Vector3(GR(1f, 1.6f), hh * .42f, GR(1f, 1.6f)), grng, .34f); myrtles++; continue; }   // wax myrtle: head-high, closes the view
                if (sort <= 1) { Fan(ctx, p, s); fans++; }
                else if (sort == 2) { Fern(ctx, p, s); ferns++; }
                else { tu.Blob(bushM, p + up * .55f * s, new Vector3(.95f, .7f, .95f) * s, grng, .3f); for (var k = 0; k < 5; k++) tu.Box(berryM, p + up * .6f * s + Quaternion.Euler(GR(-70f, 10f), GR(0f, 360f), 0) * Vector3.forward * .9f * s, Vector3.one * .15f, Quaternion.Euler(30f, GR(0f, 90f), 20f)); bushes++; }
            }
            // jars of fireflies along the trace
            var glow = GlowM(Firefly, 2.4f);
            foreach (var pts in traces)
                for (var i = 6; i + 3 < pts.Count; i += 13)
                {
                    var dirT = pts[i + 1] - pts[i - 1]; dirT.y = 0; dirT.Normalize(); var sd = Vector3.Cross(up, dirT) * (jars % 2 == 0 ? 1f : -1f);
                    var g = ctx.OnGround(pts[i].x + sd.x * 1.5f, pts[i].z + sd.z * 1.5f); var top = g + up * 2.4f - sd * .5f;
                    spine.Clear(); rad.Clear(); spine.Add(g - up * .2f); spine.Add(g + up * 1.5f - sd * .08f); spine.Add(top); rad.Add(.05f); rad.Add(.04f); rad.Add(.025f);
                    Grown.Tube(tk, caneM, spine, rad, 4);
                    var jar = top - up * .42f; mk.Box(rope, top - up * .14f, new Vector3(.02f, .28f, .02f)); mk.Box(glow, jar, new Vector3(.17f, .24f, .17f)); mk.Box(tin, jar + up * .14f, new Vector3(.19f, .04f, .19f));
                    halos.Add(jar, .55f, Firefly, .6f); ArtistBits.PostCollider(ctx.Root, g, 1.4f, .12f); jars++;
                }
            for (var i = 0; i < traces.Count && i < 4; i++) { var pts = traces[i]; var k = pts.Count / 2; Shot(ctx, "on the firefly trace " + (i + 1), pts[k] + up * 1.6f, pts[Mathf.Min(pts.Count - 1, k + 7)] + up * 2.2f); }
            for (var i = 0; i < hamShots.Count; i++) Shot(ctx, "in the hammock " + (i + 1), hamShots[i] + new Vector3(7f, 1.6f, 3f), hamShots[i] + up * 3.5f);
            for (var i = 0; i < wetShots.Count; i++) Shot(ctx, "among the cypress " + (i + 1), wetShots[i] + new Vector3(6f, 1.6f, -4f), wetShots[i] + new Vector3(-10f, 3f, 6f));
            var roadShots = 0;
            for (var i = 20; i + 8 < walkPoints.Count && roadShots < 4; i += 25) { var (p, w) = walkPoints[i]; var (q, w2) = walkPoints[i + 8]; if (w != w2 || w >= 900 || Thick(p.x + 9f, p.z) + Thick(p.x - 9f, p.z) + Thick(p.x, p.z + 9f) + Thick(p.x, p.z - 9f) < 2f) continue; Shot(ctx, "a road through the wood " + ++roadShots, p + up * 1.6f, q + up * 2f); i += 60; }
            foreach (var go in new[] { tk.Build("Bayou wood trunks", ctx.Root, false), tl.Build("Soft bayou wood leaves", ctx.Root, false), tm.Build("Soft bayou wood moss", ctx.Root, false) }) if (go != null) go.AddComponent<CullFar>().far = GrownFar;
            var under = tu.Build("Soft bayou wood undergrowth", ctx.Root, false); if (under != null) under.AddComponent<CullFar>().far = 110f;   // the small plants only near you
            Debug.Log($"Southern Rock Bayou timing: growing and building the wood {sw.ElapsedMilliseconds} ms");
            Debug.Log($"Southern Rock Bayou: the wood's meshes: {tk.VertexCount / 3 + tl.VertexCount / 3 + tm.VertexCount / 3} triangles of trees drawn out to {GrownFar:0} m, {tu.VertexCount / 3} of undergrowth drawn out to 110 m");
            Debug.Log($"Southern Rock Bayou grew {bigOaks} live oaks, {cypress} cypress and {tupelos} tupelo ({wading} standing in the water), {youngOaks} young oaks, {palms} cabbage palms; under them {myrtles} wax myrtles, {fans} palmettos, {ferns} ferns, {bushes} beautyberries, {logs} fallen logs; at the water {canes} cane clumps, {irises} irises, {knees} knee clusters; {jars} firefly jars");
        }

        void MossStrand(Vector3 from, float len) => Grown.Strand(tm, mossM, from, len, GR(.1f, .17f), GR(0f, 6f));

        /// A bald cypress: a flared foot, a tall bare trunk with a slight lean, flat feathery tiers at the top in
        /// this stretch's colour, moss hanging, knees round it.
        void GrownCypress(LandContext ctx, Vector3 p, float s, int pal, float waterY, MeshKit solid)
        {
            var up = Vector3.up; var h = GR(12f, 17f) * s; var lean = new Vector3(GR(-1f, 1f), 0, GR(-1f, 1f)) * s;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * 1f); spine.Add(p + up * .5f); spine.Add(p + up * 2.3f + lean * .1f); spine.Add(p + up * h * .55f + lean * .55f); spine.Add(p + up * h + lean);
            rad.Add(1.3f * s); rad.Add(.95f * s); rad.Add(.5f * s); rad.Add(.38f * s); rad.Add(.13f * s);
            Grown.Tube(tk, bark, spine, rad, 7);
            var tiers = s < .8f ? 3 : 4;
            for (var k = 0; k < tiers; k++)
            {
                var f = .6f + k * (.36f / tiers); var at = p + up * h * f + lean * f; var dd = Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward;
                var c = at + dd * GR(.4f, 1.8f) * s + up * .6f; var w = 1f - k * .14f;
                tl.Blob(cypM[pal][k % 2], c, new Vector3(GR(2.3f, 3.5f), .85f, GR(2.3f, 3.5f)) * s * w, grng, .35f);
                tk.Prism(bark, at - up * .5f, (dd + up * .5f).normalized, .11f * s, 2.1f * s, 4, .5f, 0f, false);
                for (var m = 0; m < 2; m++) MossStrand(c + new Vector3(GR(-1.7f, 1.7f), -.45f, GR(-1.7f, 1.7f)) * s * w, GR(1.4f, 3.4f));
            }
            var kn = s < .8f ? 2 : grng.Next(3, 6);
            for (var k = 0; k < kn; k++)
            {
                var a = GR(0f, Mathf.PI * 2f); var r = GR(1.7f, 3.3f) * s;
                var kp = p + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); kp.y = Mathf.Max(ctx.Ground(kp.x, kp.z), waterY - .4f) - .2f;
                tk.Cone(bark, kp, GR(.15f, .26f), GR(.45f, 1f), 5);
            }
            solid.Box(bark, p + up * 1.5f, new Vector3(1.4f * s, 4f, 1.4f * s));
        }

        /// A water tupelo: a swollen bottle of a foot, a slim trunk, a small round crown.
        void Tupelo(LandContext ctx, Vector3 p, float s, int pal, MeshKit solid)
        {
            var up = Vector3.up; var h = GR(8f, 11.5f) * s; var lean = new Vector3(GR(-1f, 1f), 0, GR(-1f, 1f)) * s * .8f;
            spine.Clear(); rad.Clear();
            spine.Add(p - up * 1f); spine.Add(p + up * .7f); spine.Add(p + up * 2.1f); spine.Add(p + up * h * .6f + lean * .5f); spine.Add(p + up * h + lean);
            rad.Add(1f * s); rad.Add(.95f * s); rad.Add(.4f * s); rad.Add(.28f * s); rad.Add(.1f * s);
            Grown.Tube(tk, bark, spine, rad, 7);
            var top = p + up * h + lean;
            for (var k = 0; k < 3; k++) { var c = top + new Vector3(GR(-1.2f, 1.2f), GR(-1.6f, .3f), GR(-1.2f, 1.2f)) * s; tl.Blob(tupM[(pal + k / 2) % 3], c, new Vector3(GR(1.5f, 2.1f), GR(1.1f, 1.5f), GR(1.5f, 2.1f)) * s, grng, .3f); if (k < 2) MossStrand(c - up * .9f * s + new Vector3(GR(-1f, 1f), 0, GR(-1f, 1f)) * s, GR(1.2f, 2.6f)); }
            solid.Box(bark, p + up * 1.5f, new Vector3(1.5f * s, 4f, 1.5f * s));
        }

        /// A live oak: a short massive trunk, long limbs that reach out, sag (some to the ground) and lift again,
        /// dark leaves along them, moss hanging everywhere.
        void GrownOak(LandContext ctx, Vector3 p, float s, MeshKit solid, int limbs, bool grand)
        {
            var up = Vector3.up; var h = 2.9f * s;
            spine.Clear(); rad.Clear(); spine.Add(p - up * .6f); spine.Add(p + up * .5f); spine.Add(p + up * h * .6f); spine.Add(p + up * h);
            rad.Add(1.25f * s); rad.Add(.85f * s); rad.Add(.7f * s); rad.Add(.75f * s);
            Grown.Tube(tk, bark, spine, rad, 8);
            var crown = p + up * (h - .2f); var yaw0 = GR(0f, 360f);
            for (var k = 0; k < limbs; k++)
            {
                var d = Quaternion.Euler(0, yaw0 + k * 360f / limbs + GR(-14f, 14f), 0) * Vector3.forward; var reach = GR(4.6f, 6.6f) * s; var dips = grand ? k % 3 != 2 : k % 3 == 0; if (dips && !grand) { var e = crown + d * reach * .7f; if (grow.Clear(e.x, e.z) < 4f || grow.Clear(crown.x + d.x * reach, crown.z + d.z * reach) < 3f) dips = false; }
                var a = crown + d * reach * .34f + up * GR(1f, 1.6f) * s; var b = crown + d * reach * .7f + up * (dips ? -.9f : .9f) * s; var tip = crown + d * reach + up * (dips ? .5f : 1.5f) * s;
                if (dips) { var gy = ctx.Ground(b.x, b.z) + .25f * s; b.y = Mathf.Max(gy, Mathf.Min(b.y, gy + .2f)); if (tip.y < b.y + 1f) tip.y = b.y + 1.2f * s; }
                // a long bending limb: up and out, sagging (to the ground, if it dips), lifting again at the tip
                spine.Clear(); rad.Clear();
                for (var q = 0; q <= 8; q++)
                {
                    var t = q / 8f; var flat = crown + d * reach * t;
                    var y = t < .34f ? Mathf.SmoothStep(crown.y, a.y, t / .34f) : t < .7f ? Mathf.SmoothStep(a.y, b.y, (t - .34f) / .36f) : Mathf.SmoothStep(b.y, tip.y, (t - .7f) / .3f);
                    spine.Add(new Vector3(flat.x, y, flat.z)); rad.Add(Mathf.Lerp(.42f, .1f, t) * s);
                }
                Grown.Tube(tk, bark, spine, rad, 5);
                tl.Blob(k % 2 == 0 ? oakLeafA : oakLeafB, a + up * 1.3f * s, new Vector3(2.5f, 1.4f, 2.5f) * s, grng, .3f);
                tl.Blob(k % 2 == 0 ? oakLeafB : oakLeafA, tip + up * .9f * s, new Vector3(2.3f, 1.25f, 2.3f) * s, grng, .3f);
                if (!dips) tl.Blob(oakLeafA, b + up * 1.2f * s, new Vector3(2.2f, 1.2f, 2.2f) * s, grng, .3f);
                for (var m = 0; m < (grand ? 5 : 3); m++) { var t = GR(.15f, 1f); var on = t < .5f ? Vector3.Lerp(crown, a, t * 2f) : Vector3.Lerp(a, dips ? tip : b, t * 2f - 1f); if (on.y - ctx.Ground(on.x, on.z) < 2.6f) continue; MossStrand(on - up * .25f * s, Mathf.Min(GR(1.4f, 3.4f) * Mathf.Min(1.4f, s), on.y - ctx.Ground(on.x, on.z) - 1.9f)); }
            }
            tl.Blob(oakLeafB, crown + up * 2.6f * s, new Vector3(3.8f, 1.9f, 3.8f) * s, grng, .3f);
            solid.Box(bark, p + up * 1.5f, new Vector3(1.7f * s, 4f, 1.7f * s));
        }

        void YoungOak(Vector3 p, float s, MeshKit solid)
        {
            var up = Vector3.up; var h = GR(4.6f, 6.6f) * s; var lean = new Vector3(GR(-1f, 1f), 0, GR(-1f, 1f)) * s;
            spine.Clear(); rad.Clear(); spine.Add(p - up * .4f); spine.Add(p + up * h * .45f + lean * .3f); spine.Add(p + up * h + lean);
            rad.Add(.36f * s); rad.Add(.24f * s); rad.Add(.12f * s);
            Grown.Tube(tk, bark, spine, rad, 6);
            var top = p + up * h + lean;
            for (var k = 0; k < 3; k++) { var c = top + new Vector3(GR(-1.5f, 1.5f), GR(-.9f, .7f), GR(-1.5f, 1.5f)) * s; tl.Blob(k == 0 ? youngLeaf : oakLeafB, c, new Vector3(GR(1.7f, 2.4f), GR(1.1f, 1.5f), GR(1.7f, 2.4f)) * s, grng, .32f); if (k < 2) MossStrand(c - up * 1f * s + new Vector3(GR(-1.2f, 1.2f), 0, GR(-1.2f, 1.2f)) * s, GR(1f, 2.2f)); }
            solid.Box(bark, p + up * 1.5f, new Vector3(.75f * s, 3.4f, .75f * s));
        }

        /// A cabbage palm: a thin grey curving trunk and a round head of fans.
        void Palm(Vector3 p, float s, MeshKit solid)
        {
            var up = Vector3.up; var h = GR(5f, 9f) * s; var lean = new Vector3(GR(-1f, 1f), 0, GR(-1f, 1f)) * 1.2f;
            spine.Clear(); rad.Clear(); spine.Add(p - up * .4f); spine.Add(p + up * h * .5f + lean * .25f); spine.Add(p + up * h + lean);
            rad.Add(.27f); rad.Add(.2f); rad.Add(.22f);
            Grown.Tube(tk, palmTrunk, spine, rad, 6);
            var top = p + up * h + lean; var yaw = GR(0f, 6f); var r = GR(1.7f, 2.3f) * Mathf.Lerp(.8f, 1.1f, s - .5f);
            Grown.Skirt(tl, palmM, top - up * .1f, r, .7f, .9f, 8, yaw, grng);
            Grown.Skirt(tl, palmM2, top + up * .35f, r * .72f, .9f, -.25f, 6, yaw + .5f, grng);
            solid.Box(palmTrunk, p + up * 1.5f, new Vector3(.6f, 3.4f, .6f));
        }

        /// A saw palmetto: fans of stiff blades from the ground.
        void Fan(LandContext ctx, Vector3 at, float s)
        {
            var up = Vector3.up;
            for (var k = 0; k < (s > 1.1f ? 2 : 1); k++)
            {
                var p = k == 0 ? at : ctx.OnGround(at.x + GR(-1.4f, 1.4f), at.z + GR(-1.4f, 1.4f));
                for (var f = 0; f < 7; f++)
                {
                    var d = (Quaternion.Euler(0, f * 51f + GR(-10f, 10f), 0) * Vector3.forward + up * GR(.5f, 1.5f)).normalized;
                    var tip = p + d * GR(1.1f, 1.7f) * s; var w = Vector3.Cross(d, up).normalized * .4f * s;
                    tu.Tri(fanM, p + up * .1f, tip + w, tip - w, up); tu.Tri(fanM, p + up * .1f, tip - w, tip + w, Vector3.down);
                }
            }
        }

        void Fern(LandContext ctx, Vector3 p, float s)
        {
            var up = Vector3.up;
            for (var f = 0; f < 6; f++)
            {
                var d = Quaternion.Euler(0, f * 60f + GR(-15f, 15f), 0) * Vector3.forward; var len = GR(.8f, 1.3f) * s;
                var mid = p + d * len * .55f + up * .55f * s; var tip = p + d * len + up * .2f * s; var w = Vector3.Cross(d, up) * .22f * s;
                tu.Tri(fernM, p + up * .05f, mid + w, mid - w, up); tu.Tri(fernM, p + up * .05f, mid - w, mid + w, Vector3.down);
                tu.Tri(fernM, mid + w, tip, mid - w, up); tu.Tri(fernM, mid - w, tip, mid + w, Vector3.down);
            }
        }

        /// A clump of river cane, taller than you: pale stalks, a few blades at the tops.
        void CaneClump(LandContext ctx, Vector3 at, float s)
        {
            var up = Vector3.up;
            for (var k = 0; k < 8; k++)
            {
                var p = ctx.OnGround(at.x + GR(-1.1f, 1.1f), at.z + GR(-1.1f, 1.1f)); var d = (up + new Vector3(GR(-.14f, .14f), 0, GR(-.14f, .14f))).normalized; var len = GR(2.6f, 4.3f) * s;
                tu.Prism(caneM, p - up * .1f, d, .05f, len, 3, .4f, 0f, false);
                for (var b = 0; b < 2; b++) { var o = p + d * len * GR(.55f, .95f); var bd = (Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward + up * .3f).normalized; var tip = o + bd * GR(.6f, 1f); var w = up * .07f; tu.Tri(caneM, o + w, o - w, tip, o + Vector3.Cross(bd, up)); tu.Tri(caneM, o - w, o + w, tip, o - Vector3.Cross(bd, up)); }
            }
        }

        /// Blue flag iris at the water's edge.
        void Iris(LandContext ctx, Vector3 at, float s)
        {
            var up = Vector3.up;
            for (var k = 0; k < 3; k++)
            {
                var p = ctx.OnGround(at.x + GR(-.7f, .7f), at.z + GR(-.7f, .7f));
                for (var f = 0; f < 4; f++) { var d = (up + Quaternion.Euler(0, f * 90f + GR(-30f, 30f), 0) * Vector3.forward * .35f).normalized; var tip = p + d * GR(.6f, .95f) * s; var w = Vector3.Cross(d, Vector3.right).normalized * .07f; tu.Tri(irisLeaf, p + w, p - w, tip, p + Vector3.forward); tu.Tri(irisLeaf, p - w, p + w, tip, p - Vector3.forward); }
                tu.Prism(irisLeaf, p, up, .02f, .85f * s, 3, 1f, 0f, false); tu.Box(irisM, p + up * .9f * s, new Vector3(.2f, .14f, .2f), Quaternion.Euler(20f, GR(0f, 90f), 20f));
            }
        }

        // ---------------------------------------------------------------- the hidden places
        /// The Gator Hole: a dark round pool in the wood, lily pads on it, an old alligator asleep on a log, another
        /// pair of eyes out in the water. A stump to sit on, if you dare.
        void GatorHole(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = wayIn - c; face.y = 0; face.Normalize(); var sd = Vector3.Cross(up, face); const float R = 6f;
            var wy = c.y; for (var k = 0; k < 16; k++) { var a = k * Mathf.PI / 8f; wy = Mathf.Max(wy, ctx.Ground(c.x + Mathf.Cos(a) * R, c.z + Mathf.Sin(a) * R)); }
            var w = new Vector3(c.x, wy + .12f, c.z);
            for (var k = 0; k < 16; k++)
            {
                float a0 = k * Mathf.PI / 8f, a1 = (k + 1) * Mathf.PI / 8f; Vector3 p0 = w + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * R, p1 = w + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * R;
                mk.Tri(water, w, p0, p1, w - up);
                var g = ctx.Ground(p0.x, p0.z); var drop = Mathf.Max(0f, w.y - g);
                mk.Blob(mudM, new Vector3(p0.x, w.y - drop / 2f - .1f, p0.z) + (p0 - w).normalized * .5f, new Vector3(1.7f, .45f + drop / 2f, 1.7f), grng, .25f);
                if (k % 2 == 0) { var kp = ctx.OnGround(p0.x + (p0.x - w.x) * .3f, p0.z + (p0.z - w.z) * .3f); mk.Cone(bark, kp - up * .1f, GR(.16f, .26f), GR(.5f, 1.1f), 5); }
            }
            for (var k = 0; k < 9; k++) { var a = GR(0f, 6.28f); var q = w + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * GR(1.5f, 5f) + up * .03f; mk.Prism(padM, q, up, GR(.3f, .5f), .03f, 7); if (k % 3 == 0) mk.Cone(WorldMaterials.Surface(new Color(1f, .95f, .8f), Surface.Painted), q + up * .03f, .14f, .2f, 6); }
            // the log and the sleeper
            var l0 = w - face * 1.5f - sd * 4.6f + up * .12f; var run = (sd + face * .25f).normalized; var len = 6.4f;
            mk.Prism(bark, l0, run, .42f, len, 7, .8f); solid.Box(bark, l0 + run * len / 2f + up * .2f, new Vector3(1f, 1.3f, len), Quaternion.LookRotation(run));
            var body = l0 + run * 1f + up * .5f; spine.Clear(); rad.Clear();
            foreach (var (t, lift, r) in new[] { (0f, -.12f, .04f), (.9f, -.05f, .15f), (1.7f, .02f, .3f), (2.5f, .06f, .38f), (3.2f, .04f, .33f), (3.7f, .02f, .25f), (4.1f, 0f, .24f), (4.75f, -.04f, .14f) }) { spine.Add(body + run * t + up * lift); rad.Add(r); }
            Grown.Tube(mk, gatorM, spine, rad, 6);
            var side2 = Vector3.Cross(up, run);
            foreach (var t in new[] { 1.9f, 3.1f }) foreach (var s in new[] { -1f, 1f }) mk.Box(gatorM, body + run * t + side2 * s * .42f - up * .12f, new Vector3(.34f, .14f, .2f), Quaternion.LookRotation(run) * Quaternion.Euler(0, s * 30f, 0));
            var eyeGlow = GlowM(new Color(1f, .85f, .2f), 2.6f); var head = body + run * 4.05f + up * .24f;
            foreach (var s in new[] { -1f, 1f }) { mk.Box(gatorM, head + side2 * s * .13f, new Vector3(.12f, .1f, .16f)); mk.Box(eyeGlow, head + side2 * s * .15f + run * .03f + up * .03f, new Vector3(.05f, .05f, .08f)); }
            // the other one, out in the water
            var other = w + face * 1.6f + sd * 1.2f; var look = (face * .8f - sd * .3f).normalized; var os = Vector3.Cross(up, look);
            mk.Box(gatorM, other + up * .03f, new Vector3(.3f, .1f, .9f), Quaternion.LookRotation(look)); mk.Box(gatorM, other - look * 1.5f + up * .02f, new Vector3(.36f, .08f, 1.2f), Quaternion.LookRotation(look));
            foreach (var s in new[] { -1f, 1f }) { mk.Box(gatorM, other - look * .25f + os * s * .12f + up * .1f, new Vector3(.1f, .1f, .14f), Quaternion.LookRotation(look)); mk.Box(eyeGlow, other - look * .21f + os * s * .13f + up * .13f, new Vector3(.05f, .05f, .07f), Quaternion.LookRotation(look)); }
            halos.Add(other + up * .2f, .35f, new Color(1f, .85f, .2f), .5f);
            // the stump
            var st = ctx.OnGround(c.x + face.x * (R + 2.2f), c.z + face.z * (R + 2.2f)); mk.Prism(bark, st - up * .2f, up, .46f, .68f, 7, .9f); solid.Box(bark, st + up * .2f, new Vector3(.9f, .7f, .9f));
            Interact.Seat(life.transform, st + up * .5f, -face, "Sit by the gator hole");
            ArtistBits.PointLight(ctx.Root, w + up * 2.4f, new Color(.6f, .9f, .4f), 13f, 1.3f);
            Shot(ctx, "the gator hole", c + face * 12f + sd * 3f + up * 2.4f, w + up * .3f);
            Shot(ctx, "the gator on his log", w + face * 3.5f + sd * 1f + up * 1.5f, body + run * 3f);
        }

        /// The Bottle Tree: a bare grey tree with a glass bottle on every twig, most of them blue, glowing; bottles
        /// set neck-down in a ring round its foot. A rocking chair faces it.
        void BottleTree(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = wayIn - c; face.y = 0; face.Normalize(); var sd = Vector3.Cross(up, face);
            var blue = GlowM(new Color(.2f, .42f, 1f), 2.4f); var aqua = GlowM(new Color(.35f, .9f, 1f), 2f); var amber = GlowM(new Color(1f, .68f, .18f), 2.2f);
            spine.Clear(); rad.Clear(); spine.Add(c - up * .5f); spine.Add(c + up * 1.4f + sd * .1f); spine.Add(c + up * 3.2f - sd * .15f); spine.Add(c + up * 4.6f + face * .1f);
            rad.Add(.5f); rad.Add(.3f); rad.Add(.22f); rad.Add(.12f);
            Grown.Tube(mk, greyWood, spine, rad, 7); solid.Box(greyWood, c + up * 1.5f, new Vector3(.8f, 3.4f, .8f));
            var n = 0;
            for (var k = 0; k < 11; k++)
            {
                var y = 1.7f + k * .29f; var d = (Quaternion.Euler(0, k * 137.5f, 0) * Vector3.forward + up * GR(.35f, .9f)).normalized; var len = GR(1.5f, 2.6f) * (1f - k * .035f);
                var from = c + up * y; var tip = from + d * len; mk.Prism(greyWood, from, d, .085f, len, 5, .4f, 0f, false);
                Material Pick() => n % 5 == 3 ? amber : n % 5 == 1 ? aqua : blue;
                mk.Prism(Pick(), tip - d * .12f, d, .095f, .34f, 5, .4f); n++;
                if (k % 4 == 0) halos.Add(tip, .7f, new Color(.25f, .5f, 1f), .55f);
                for (var t = 0; t < 2; t++) { var o = from + d * len * GR(.45f, .8f); var td = (d + Quaternion.Euler(0, GR(0f, 360f), 0) * Vector3.forward * .8f + up * .5f).normalized; var tl2 = GR(.5f, .9f); mk.Prism(greyWood, o, td, .045f, tl2, 4, .5f, 0f, false); mk.Prism(Pick(), o + td * (tl2 - .1f), td, .085f, .3f, 5, .4f); n++; }
            }
            mk.Prism(blue, c + up * 4.5f, (up + face * .1f).normalized, .1f, .36f, 5, .4f);
            for (var k = 0; k < 12; k++) { var a = k * Mathf.PI / 6f; var q = ctx.OnGround(c.x + Mathf.Cos(a) * 2.3f, c.z + Mathf.Sin(a) * 2.3f); mk.Prism(k % 4 == 2 ? amber : blue, q - up * .06f, up, .09f, .24f, 5, .9f); }
            halos.Add(c + up * 3.4f, 3.2f, new Color(.25f, .5f, 1f), .35f);
            ArtistBits.PointLight(ctx.Root, c + up * 3.4f + face * 1.2f, new Color(.35f, .55f, 1f), 14f, 1.8f);
            var chair = ctx.OnGround(c.x + face.x * 4.2f + sd.x * 1.3f, c.z + face.z * 4.2f + sd.z * 1.3f); RockingChair(mk, solid, chair, (c - chair + up * (chair.y - c.y)).normalized);
            Shot(ctx, "the bottle tree", c + face * 10f - sd * 3f + up * 1.7f, c + up * 3f);
        }

        /// The Grandfather Oak: the oldest live oak in the bayou, its limbs resting their elbows on the ground all
        /// round, jars of fireflies hung from them, a tyre swing.
        void GrandfatherOak(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 c, Vector3 wayIn)
        {
            var up = Vector3.up; var face = wayIn - c; face.y = 0; face.Normalize(); var sd = Vector3.Cross(up, face); const float s = 2.5f;
            GrownOak(ctx, c, s, solid, 9, true); BigOne(c.x, c.z, 4f);
            var glow = GlowM(new Color(1f, .78f, .3f), 2.4f);
            for (var k = 0; k < 10; k++)
            {
                var a = k * .63f + .3f; var r = k % 2 == 0 ? 5.2f : 9f; var q = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r; var g = ctx.Ground(q.x, q.z); var jar = new Vector3(q.x, g + GR(2.3f, 3f), q.z);
                mk.Box(rope, jar + up * 1.6f, new Vector3(.02f, 3f, .02f)); mk.Box(glow, jar, new Vector3(.18f, .26f, .18f)); mk.Box(tin, jar + up * .15f, new Vector3(.2f, .04f, .2f));
                halos.Add(jar, .7f, new Color(1f, .75f, .3f), .6f);
            }
            // the tyre swing, on its own limb toward the way in
            var seat = ctx.OnGround(c.x + face.x * 7.5f + sd.x * 2.5f, c.z + face.z * 7.5f + sd.z * 2.5f); var crown = c + up * (2.9f * s - .2f); var over = seat + up * 6.2f;
            spine.Clear(); rad.Clear(); spine.Add(crown); spine.Add(Vector3.Lerp(crown, over, .5f) + up * 1.2f); spine.Add(over); spine.Add(over + (over - crown).normalized * 2.5f + up * .6f); rad.Add(.8f); rad.Add(.55f); rad.Add(.38f); rad.Add(.16f);
            Grown.Tube(tk, bark, spine, rad, 6); tl.Blob(oakLeafA, over + (over - crown).normalized * 2.5f + up * 1.8f, new Vector3(4f, 2f, 4f), grng, .3f);
            var hub = seat + up * 1.05f; mk.Box(rope, (over + hub + up * .45f) / 2f, new Vector3(.04f, over.y - hub.y - .45f, .04f));
            spine.Clear(); rad.Clear(); for (var k = 0; k <= 10; k++) { var a = k * Mathf.PI * 2f / 10f; spine.Add(hub + sd * Mathf.Cos(a) * .45f + up * Mathf.Sin(a) * .45f); rad.Add(.13f); }
            Grown.Tube(mk, tyreM, spine, rad, 5, false);
            Interact.Seat(life.transform, hub - up * .3f, face, "Sit in the tyre swing"); ArtistBits.PostCollider(ctx.Root, seat, 1.6f, .5f);
            ArtistBits.PointLight(ctx.Root, c + face * 5f + up * 3f, new Color(1f, .75f, .35f), 20f, 2f); ArtistBits.PointLight(ctx.Root, c - face * 5f + up * 3f, new Color(1f, .75f, .35f), 18f, 1.6f);
            Shot(ctx, "the grandfather oak", c + face * 24f + sd * 6f + up * 1.7f, c + up * 6f);
            Shot(ctx, "under the grandfather oak", c + face * 9f - sd * 5f + up * 1.6f, c + up * 5f);
        }
    }
}
