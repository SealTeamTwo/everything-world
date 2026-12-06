using System.Collections.Generic;
using UnityEngine;
using static EverythingWorld.World.PlaceTools;

namespace EverythingWorld.World
{
    /// The Amber: the Rainwood's contrast. The old trees weep glowing resin, the sweetness under the sludge, bright
    /// and warm against the cold dim wood. It runs from deep red through orange to yellow: every part of the wood has
    /// its own shade, in seams down the trunks of the old trees with a small pool at each foot. It rises at the
    /// Heartwood, a great wounded cedar deep in the old growth, bleeding red; it runs from there as a slow stream you
    /// can walk on, warming from red to orange to gold; and it gathers in the Amber Pool beside a road, where things
    /// from another time stand caught in blocks of it. All of it swells with the music.
    public partial class GrungeKit
    {
        public static readonly Color[] AmberTones = { new Color(.9f, .07f, .03f), new Color(1f, .26f, .04f), new Color(1f, .46f, .05f), new Color(1f, .66f, .1f), new Color(1f, .84f, .22f) };
        Material[] amberM; MeshKit am; bool hasAmber; Vector3 amberSource, amberPool; List<Vector3> amberRun; int seams;

        /// Which shade of amber a part of the wood weeps (0 red to 4 yellow).
        static int Vein(float x, float z) => Mathf.Clamp(Mathf.FloorToInt(Mathf.SmoothStep(0f, 1f, (WindMesh.Patch(x, z, .0055f, 61f) - .28f) / .44f) * 5f), 0, 4);

        void AmberMaterials()
        {
            amberM = new Material[AmberTones.Length]; life.amber.Clear();
            for (var i = 0; i < amberM.Length; i++)
            {
                amberM[i] = new Material(WorldMaterials.Glow(AmberTones[i], 1f)) { name = "Glow amber " + i }; amberM[i].SetColor("_BaseColor", AmberTones[i] * .55f);
                life.amber.Add((amberM[i], AmberTones[i] * (1.1f - i * .08f)));
            }
        }

        /// Where the amber rises, where it gathers, and the way it runs between (before the wood is grown, so the
        /// wood grows round it).
        void AmberWays(LandContext ctx, System.Func<float, float, float> cost, List<(float lean, Vector3 p)> cands)
        {
            hasAmber = false; amberRun = null; seams = 0; AmberMaterials(); var tried = 0;
            foreach (var (_, src) in cands)
            {
                var ok = true; foreach (var h in hidden) if ((h - src).sqrMagnitude < 150f * 150f) ok = false;
                if (!ok) continue;
                if (tried++ > 14) break;
                // the pool: flat ground a few steps off a road, lower than the source if it can be
                Vector3 best = default; var bestScore = float.MaxValue;
                for (var i = 4; i + 4 < walkPoints.Count; i += 9)
                {
                    var (q, w) = walkPoints[i]; if (w < 1 || w >= 1000 || walkPoints[i + 4].w != w) continue;
                    var d = Vector3.Distance(q, src); if (d < 110f || d > 270f) continue;
                    var dir = walkPoints[i + 4].p - q; dir.y = 0; if (dir.sqrMagnitude < .01f) continue; dir.Normalize(); var sd = Vector3.Cross(Vector3.up, dir);
                    foreach (var e in new[] { -13f, 13f })
                    {
                        var c = q + sd * e;
                        if (!ctx.IsLand(c.x, c.z, 30f) || cost(c.x, c.z) < 0f || NearPath(c.x, c.z, 8.5f) || InFootprint(ctx, c.x, c.z, 20f) || InNoGrass(c.x, c.z, 14f) || InKeep(c.x, c.z, 9f)) continue;
                        var lean = GrowthField.Lean(ctx, c.x, c.z, 7f); if (lean > 1.5f) continue;
                        var score = lean * 6f + (ctx.Ground(c.x, c.z) - src.y) + Mathf.Abs(d - 180f) * .03f;
                        if (score < bestScore) { bestScore = score; best = ctx.OnGround(c.x, c.z); }
                    }
                }
                if (bestScore == float.MaxValue) continue;
                var way = GrowthField.FindWay(ctx, new Vector2(src.x, src.z), new Vector2(best.x, best.z), (x, z) => { var v = cost(x, z); return v < 0f ? v : 0f; }, 3f, 2.4f, 9f);
                if (way == null) continue;
                var thin = new List<Vector2>(); for (var i = 0; i < way.Count; i++) if (i == 0 || i == way.Count - 1 || i % 2 == 0) thin.Add(way[i]);
                var pts = Smooth(ctx, thin, false, 2f, 3f); pts.RemoveAll(p => InRiver(p.x, p.z, 1.5f)); if (pts.Count < 12) continue;
                amberSource = src; amberPool = best; amberRun = pts; hasAmber = true;
                foreach (var p in pts) Remember(p, 3000);
                break;
            }
        }

        /// Roughly how wide an old trunk is at a height (flared at the root).
        static float TrunkR(float r0, float y) => (y < 1.5f ? Mathf.Lerp(1.72f, 1.1f, Mathf.Clamp01((y + .6f) / 2.1f)) : 1.1f - (y - 1.5f) * .012f) * r0 + .02f;

        /// A run of resin down a trunk: it wanders a little, thickens as it goes down and ends in a bead.
        void Run(Material m, Vector3 p, Vector3 o, float r0, float top, float bottom, float w)
        {
            var sd = Vector3.Cross(Vector3.up, o); spine.Clear(); rad.Clear(); const int n = 5; var wob = GR(0f, 6f);
            for (var k = 0; k <= n; k++)
            {
                var t = k / (float)n; var y = Mathf.Lerp(bottom, top, t);
                spine.Add(p + o * TrunkR(r0, y) + sd * Mathf.Sin(wob + t * 4f) * w * 1.7f * (1f - t * .3f) + Vector3.up * y); rad.Add(w * Mathf.Lerp(1.5f, .4f, t));
            }
            Grown.Tube(am, m, spine, rad, 4);
            am.Blob(m, spine[0], Vector3.one * w * 2f, grng, .2f);
        }

        /// A puddle of resin lying on the ground: an uneven edge that follows the ground, a little swollen in the middle.
        void Puddle(LandContext ctx, Material m, Vector3 c, float r, float lift = .05f, int n = 14)
        {
            var up = Vector3.up; var ph = GR(0f, 6f); var mid = ctx.OnGround(c.x, c.z) + up * (lift + r * .035f); Vector3 prev = default;
            for (var k = 0; k <= n; k++)
            {
                var a = k * Mathf.PI * 2f / n; var rr = r * (1f + .2f * Mathf.Sin(3f * a + ph) + .1f * Mathf.Sin(5f * a + ph * 2f));
                var q = ctx.OnGround(c.x + Mathf.Cos(a) * rr, c.z + Mathf.Sin(a) * rr) + up * lift;
                if (k > 0) am.Tri(m, prev, q, mid, mid - up);
                prev = q;
            }
        }

        /// Glowing resin down the trunk of an old tree, and a small puddle of it at the foot.
        void Seam(LandContext ctx, Vector3 p, float r0, float reach, int tone)
        {
            if (am == null) return;
            var up = Vector3.up; var yaw = GR(0f, 360f); var n = 2 + grng.Next(2);
            for (var k = 0; k < n; k++)
            {
                var o = Quaternion.Euler(0, yaw + k * (360f / n) + GR(-25f, 25f), 0) * Vector3.forward; var len = reach * GR(.5f, 1f); var m = amberM[Mathf.Clamp(tone + (k == 1 ? 1 : 0), 0, 4)];
                Run(m, p, o, r0, 1.5f + len, k == 0 ? -.1f : GR(.5f, 2.2f), .045f + r0 * .03f);
                if (k != 0) continue;
                var g = ctx.OnGround(p.x + o.x * (r0 * 1.75f + .35f), p.z + o.z * (r0 * 1.75f + .35f));
                Puddle(ctx, m, g, .45f + r0 * .32f, .05f, 9);
                halos.Add(g + o * .4f + up * 1.3f, .9f + r0 * .4f, AmberTones[tone], .5f);
            }
            seams++;
        }

        /// The Heartwood, the stream and the Amber Pool.
        void AmberPlaces(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            am = new MeshKit(); if (!hasAmber) return;
            var up = Vector3.up; var pts = amberRun;
            // the stream: a slow run of resin lying on the ground, red where it rises, gold where it gathers: a dark
            // crust along its edges, the glowing run, a brighter thread down its middle, and puddles where it has spilled
            var crust = WorldMaterials.Surface(new Color(.2f, .07f, .03f), Surface.Stone);
            while (pts.Count > 14 && Vector3.Distance(pts[0], amberSource) < 1.35f * 1.3f * 1.72f + 3.2f) pts.RemoveAt(0);
            Strip(am, pts, crust, 2.1f, .04f, ctx);
            const int parts = 5; var per = Mathf.Max(2, (pts.Count - 1) / parts + 1);
            for (var k = 0; k < parts; k++)
            {
                var from = k * per; if (from >= pts.Count - 1) break; var to = Mathf.Min(pts.Count - 1, from + per);
                var seg = pts.GetRange(from, to - from + 1); if (seg.Count < 2) continue;
                Strip(am, seg, amberM[k], 1.35f, .075f, ctx);
            }
            // brighter threads in the run: thin, wandering from side to side, breaking off and starting again
            var thread = new List<Vector3>(); var wob = GR(0f, 6f);
            for (var i = 1; i < pts.Count - 1; i++)
            {
                var d0 = pts[i + 1] - pts[i - 1]; d0.y = 0; d0.Normalize(); var s0 = Vector3.Cross(up, d0);
                var gap = Mathf.Sin(i * .23f + wob) > .55f;
                if (!gap) { var q = pts[i] + s0 * Mathf.Sin(i * .37f + wob) * .38f; thread.Add(ctx.OnGround(q.x, q.z)); }
                if ((gap || i == pts.Count - 2) && thread.Count > 0) { if (thread.Count >= 3) Strip(am, thread, amberM[Mathf.Min(4, (i - thread.Count / 2) * parts / pts.Count + 1)], .16f + (i % 3) * .04f, .1f, ctx); thread = new List<Vector3>(); }
            }
            for (var i = 3; i < pts.Count - 2; i += 4)
            {
                var tone = Mathf.Min(4, i * parts / pts.Count); var d = pts[i + 1] - pts[i - 1]; d.y = 0; d.Normalize(); var sd = Vector3.Cross(up, d) * ((i / 4) % 2 == 0 ? 1f : -1f);
                Puddle(ctx, amberM[tone], pts[i] + sd * GR(.7f, 1.1f), GR(.45f, .9f), .08f, 9);
                if (i % 8 == 3) halos.Add(pts[i] + up * 1.1f, 1.5f, AmberTones[tone], .4f);
                if (i % 24 == 11) ArtistBits.PointLight(ctx.Root, pts[i] + up * 1.6f, AmberTones[tone], 13f, 1.5f);
            }
            Shot(ctx, "the amber stream", pts[pts.Count / 2] + up * 1.7f, pts[Mathf.Min(pts.Count - 1, pts.Count / 2 + 9)] + up * .4f);

            // the Heartwood: the oldest cedar, split down its face and bleeding red
            {
                var c = amberSource; var face = FaceTo(c, pts[Mathf.Min(6, pts.Count - 1)]); var sd = Vector3.Cross(up, face); const float s = 1.3f, r0 = 1.35f * s;
                Cedar(c, s, 0, solid); BigOne(c.x, c.z, 4f);
                // the wound: a dark cleft up the trunk, resin welling out of it in runs of different lengths
                var cleft = WorldMaterials.Solid(new Color(.05f, .02f, .02f)); var a = c + face * (TrunkR(r0, 1.2f) - .12f) + up * 1.2f; var b = c + face * (TrunkR(r0, 12.5f) - .1f) + up * 12.5f;
                tk.Prism(cleft, a, b - a, .42f, Vector3.Distance(a, b), 4, .12f);
                Run(amberM[0], c, face, r0, 12f, -.2f, .16f);
                foreach (var (ang, top, bot, w, tn) in new[] { (-13f, 9f, -.1f, .09f, 1), (12f, 7.5f, -.1f, .1f, 0), (-24f, 5.5f, 1.4f, .06f, 2), (22f, 4.6f, .9f, .06f, 1), (5f, 14.5f, 9f, .05f, 2), (-6f, 6f, 2.6f, .05f, 1) })
                    Run(amberM[tn], c, Quaternion.Euler(0, ang, 0) * face, r0, top, bot, w);
                // it gathers at the foot in a pool with an uneven edge, held in by roots and stones
                var pool = ctx.OnGround(c.x + face.x * (r0 * 1.72f + 2.5f), c.z + face.z * (r0 * 1.72f + 2.5f));
                Puddle(ctx, amberM[0], pool, 3.1f, .06f, 22); Puddle(ctx, amberM[1], pool - face * .5f, 1.5f, .1f, 12);
                foreach (var e in new[] { -1f, 1f }) { var o = (face * .8f + sd * e).normalized; var r1 = c + o * r0 * 1.3f + up * .7f; var r2 = ctx.OnGround(c.x + o.x * (r0 * 1.3f + 4.2f), c.z + o.z * (r0 * 1.3f + 4.2f)) - up * .35f; tk.Prism(cedarBark, r1, r2 - r1, .34f, Vector3.Distance(r1, r2), 6, .3f); }
                for (var k = 0; k < 15; k++)
                {
                    var o = Quaternion.Euler(0, k * 24f + 8f, 0) * Vector3.forward; if (Vector3.Dot(o, face) > .86f || Vector3.Dot(o, face) < -.72f) continue;
                    var q = ctx.OnGround(pool.x + o.x * GR(3.3f, 3.9f), pool.z + o.z * GR(3.3f, 3.9f)); var rs = GR(.45f, .85f);
                    mk.Blob(k % 3 == 0 ? rock : darkRock, q + up * rs * .3f, new Vector3(rs, rs * .6f, rs * .9f), grng, .3f); if (k % 2 == 0) Grown.Pad(mk, mossBright, q + up * rs * .78f, new Vector3(rs * .7f, .08f, rs * .6f), k * 40f);
                }
                var seat = pool + face * 5.6f + sd * 2.4f; LogSeat(mk, seat, FaceTo(seat, c), 2.6f);
                halos.Add(c + face * (r0 + 1.4f) + up * 6f, 2.6f, AmberTones[0], .5f); halos.Add(pool + up * 1.2f, 2.4f, AmberTones[0], .45f);
                ArtistBits.PointLight(ctx.Root, pool + up * 2.6f, AmberTones[1], 22f, 2.2f);
                noGrass.Add(new Vector3(pool.x, 3.6f, pool.z));
                Shot(ctx, "the heartwood", c + face * 16f + sd * 5f + up * 1.7f, c + up * 6f);
            }

            // the Amber Pool: where it gathers, gold, and what it has kept
            {
                var c = amberPool; var back = FaceTo(c, pts[Mathf.Max(0, pts.Count - 8)]);
                Puddle(ctx, amberM[4], c, 6.2f, .07f, 26); Puddle(ctx, amberM[3], c, 3.2f, .12f, 16);
                for (var k = 0; k < 22; k++) { var o = Quaternion.Euler(0, k * 360f / 22f + 5f, 0) * Vector3.forward; if (Vector3.Dot(o, back) > .93f) continue; var q = ctx.OnGround(c.x + o.x * GR(6.9f, 7.6f), c.z + o.z * GR(6.9f, 7.6f)); mk.Blob(k % 3 == 0 ? rock : darkRock, q + up * .1f, new Vector3(GR(.6f, 1.1f), GR(.35f, .6f), GR(.6f, 1f)), grng, .3f); }
                noGrass.Add(new Vector3(c.x, 11.5f, c.z));
                var clear = EverythingWorld.Activities.GolfBuild.Clear("Amber block", new Color(1f, .62f, .12f, .4f)); clear.EnableKeyword("_EMISSION"); clear.SetColor("_EmissionColor", new Color(1f, .5f, .08f) * .35f);
                var things = 0;
                for (var k = 0; k < 5; k++)
                {
                    var o = Quaternion.Euler(0, YawOf(-back) + (k - 2) * 52f, 0) * Vector3.forward; var g = ctx.OnGround(c.x + o.x * 9.2f, c.z + o.z * 9.2f); var look = -o; var rot = Quaternion.LookRotation(look); var mid = g + up * 1.75f;
                    mk.Box(darkRock, g + up * .05f, new Vector3(2f, .5f, 2f), rot); solid.Box(darkRock, g + up * 1.5f, new Vector3(1.8f, 3.2f, 1.8f), rot);
                    var block = new MeshKit(); block.Box(clear, mid, new Vector3(1.6f, 2.7f, 1.6f), rot); var bgo = block.BuildSingle("Amber block", ctx.Root, false);
                    if (bgo != null) foreach (var r in bgo.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Vector3 P(float x, float y, float z) => mid + rot * new Vector3(x, y, z);
                    Material S(float r, float gg, float b2, Surface kind = Surface.Painted) => WorldMaterials.Surface(new Color(r, gg, b2), kind);
                    switch (k)
                    {
                        case 0:   // a guitar
                            mk.Box(S(.7f, .16f, .12f), P(0, -.5f, 0), new Vector3(.62f, .78f, .1f), rot * Quaternion.Euler(0, 0, 8f)); mk.Box(S(.85f, .83f, .78f), P(-.02f, -.45f, .06f), new Vector3(.34f, .4f, .02f), rot * Quaternion.Euler(0, 0, 8f));
                            mk.Box(S(.3f, .2f, .13f, Surface.Wood), P(-.1f, .3f, 0), new Vector3(.1f, 1f, .06f), rot * Quaternion.Euler(0, 0, 8f)); mk.Box(S(.7f, .16f, .12f), P(-.19f, .9f, 0), new Vector3(.16f, .3f, .06f), rot * Quaternion.Euler(0, 0, 8f));
                            break;
                        case 1:   // a cassette
                            mk.Box(S(.14f, .14f, .16f), P(0, 0, 0), new Vector3(1.1f, .7f, .12f), rot); mk.Box(S(.9f, .88f, .8f), P(0, .08f, .065f), new Vector3(.9f, .36f, .01f), rot);
                            foreach (var e in new[] { -.26f, .26f }) mk.Prism(S(.95f, .95f, .95f), P(e, .02f, .07f), look, .1f, .02f, 8);
                            break;
                        case 2:   // a flannel shirt
                            mk.Box(S(.62f, .14f, .12f, Surface.Cloth), P(0, 0, 0), new Vector3(.8f, 1f, .16f), rot);
                            foreach (var e in new[] { -1f, 1f }) mk.Box(S(.62f, .14f, .12f, Surface.Cloth), P(e * .56f, .12f, 0), new Vector3(.26f, .8f, .14f), rot * Quaternion.Euler(0, 0, e * 22f));
                            for (var j = 0; j < 4; j++) mk.Box(S(.1f, .09f, .1f, Surface.Cloth), P(0, -.36f + j * .24f, .085f), new Vector3(.8f, .05f, .01f), rot);
                            for (var j = 0; j < 3; j++) mk.Box(S(.1f, .09f, .1f, Surface.Cloth), P(-.25f + j * .25f, 0, .088f), new Vector3(.05f, 1f, .01f), rot);
                            break;
                        case 3:   // a pair of boots
                            foreach (var e in new[] { -.24f, .24f }) { mk.Box(S(.12f, .1f, .09f), P(e, -.75f, .08f), new Vector3(.28f, .2f, .62f), rot * Quaternion.Euler(0, e * 40f, 0)); mk.Box(S(.12f, .1f, .09f), P(e, -.4f, -.08f), new Vector3(.26f, .6f, .3f), rot * Quaternion.Euler(0, e * 40f, 0)); mk.Box(S(.8f, .7f, .2f), P(e, -.84f, .08f), new Vector3(.3f, .04f, .64f), rot * Quaternion.Euler(0, e * 40f, 0)); }
                            break;
                        default:  // a television, still on
                            mk.Box(S(.3f, .29f, .27f), P(0, -.1f, 0), new Vector3(1f, .82f, .8f), rot); mk.Box(GlowM(new Color(.75f, .9f, 1f), 1.6f), P(0, -.06f, .405f), new Vector3(.74f, .56f, .02f), rot);
                            foreach (var e in new[] { -1f, 1f }) mk.Box(S(.6f, .6f, .62f, Surface.Metal), P(e * .18f, .62f, 0), new Vector3(.02f, .7f, .02f), rot * Quaternion.Euler(0, 0, -e * 24f));
                            break;
                    }
                    halos.Add(mid + look * 1.3f, 1.3f, AmberTones[Mathf.Clamp(4 - k, 0, 4)], .4f); things++;
                }
                foreach (var e in new[] { -1f, 1f }) { var st = c + back * 9.6f + Vector3.Cross(up, back) * e * 4.6f; LogSeat(mk, st, FaceTo(st, c), 2.6f); }
                halos.Add(c + up * 1.4f, 4.6f, AmberTones[4], .4f);
                ArtistBits.PointLight(ctx.Root, c + up * 3.2f, AmberTones[4], 28f, 2.4f);
                Shot(ctx, "the amber pool", c + back * 15f + Vector3.Cross(up, back) * 3f + up * 1.9f, c + up * 1.2f);
                Shot(ctx, "kept in amber", c + up * 1.6f, c - back * 9f + up * 1.7f);
            }
        }
    }
}
