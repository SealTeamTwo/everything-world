using System.Collections.Generic;
using UnityEngine;

namespace EverythingWorld.World
{
    /// The rest of the Shoegaze Fens. In the water: lily pads (some with glowing flowers), broken pillars from
    /// the cathedral standing in the shallows with candles on them, amps and pedals half sunk with their lights
    /// still on, weeping willows along the banks. On the hills round the fen: willows, pink flowering shrubs,
    /// pairs of standing stones, benches with a lamp facing the water, a fallen speaker overgrown with flowers,
    /// and at the end of each trail something to find: a ruined bell tower, a stone circle, a moon gate, a great
    /// willow hung with lanterns.
    public partial class FensKit
    {
        void Wilds(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var maxR = 0f; foreach (var e in edge) maxR = Mathf.Max(maxR, e);
            var pad = WorldMaterials.Surface(new Color(.35f, .5f, .38f), World.Surface.Foliage); var padB = WorldMaterials.Surface(new Color(.42f, .55f, .4f), World.Surface.Foliage);
            int lilies = 0, pillars = 0, sunk = 0, willows = 0;

            // ---------------------------------------------------------------- in the water
            for (var tries = 0; tries < 9000; tries++)
            {
                var a = ctx.Range(0, Mathf.PI * 2f); var r = Mathf.Sqrt(ctx.Range(0f, 1f)) * maxR;
                float x = heart.x + Mathf.Cos(a) * r, z = heart.y + Mathf.Sin(a) * r;
                if (!InMarsh(x, z, 1f) || OnIsland(x, z, -2f) || NearPath(x, z, 2.2f) || !Wet(ctx, x, z)) continue;
                var roll = ctx.Range(0f, 1f);
                var w = new Vector3(x, waterY, z);
                if (roll < .8f && lilies < 700)
                {
                    // a cluster of lily pads
                    var n = ctx.Rng.Next(2, 6);
                    for (var k = 0; k < n; k++)
                    {
                        var p = w + new Vector3(ctx.Range(-1.6f, 1.6f), 0, ctx.Range(-1.6f, 1.6f));
                        if (OnIsland(p.x, p.z, -1f)) continue;
                        var rr = ctx.Range(.35f, .8f);
                        // each pad in a cluster floats 5 mm above the one before, so overlapping pads of the
                        // two greens never share a surface
                        mk.Prism(k % 2 == 0 ? pad : padB, p - Vector3.up * (WaterDrop - .005f - k * .005f), Vector3.up, rr, .02f, 9, 1f, ctx.Range(0, 40f));
                        lilies++;
                        if (ctx.Chance(.22f))
                        {
                            var col = ctx.Chance(.5f) ? HotPink : ctx.Chance(.5f) ? new Color(1f, .95f, .95f) : Lilac;
                            var fp = p + Vector3.up * .05f;
                            for (var j = 0; j < 5; j++) { var d = Quaternion.Euler(0, j * 72f, 0) * Vector3.forward; mk.Box(GlowM(col, 2f), fp + d * .1f + Vector3.up * .05f, new Vector3(.08f, .04f, .18f), Quaternion.LookRotation(d) * Quaternion.Euler(-30f, 0, 0)); }
                            if (ctx.Chance(.4f)) halos.Add(fp + Vector3.up * .4f, .8f, col, .7f);
                        }
                    }
                }
                else if (roll < .88f && pillars < 18 && r > CathR + 10f && !NearPath(x, z, 6f))
                {
                    // a broken pillar standing in the shallows, a candle burning on some
                    var h = ctx.Range(2f, 6f); var floor = waterY - FloorDrop;
                    var g = new Vector3(x, floor, z);
                    mk.Prism(stoneM, g, (Vector3.up + new Vector3(ctx.Range(-.08f, .08f), 0, ctx.Range(-.08f, .08f))).normalized, .55f, h + FloorDrop, 9, .95f);
                    mk.Box(stoneM, g + Vector3.up * (h + FloorDrop), new Vector3(1.3f, .3f, 1.3f), Quaternion.Euler(ctx.Range(-6f, 6f), ctx.Range(0, 90f), ctx.Range(-6f, 6f)));
                    ArtistBits.PostCollider(ctx.Root, g, h + FloorDrop, .6f);
                    if (ctx.Chance(.6f))
                    {
                        var top = g + Vector3.up * (h + FloorDrop + .15f);
                        mk.Prism(WorldMaterials.Solid(new Color(.95f, .92f, .88f)), top, Vector3.up, .06f, .3f, 6);
                        mk.Blob(GlowM(new Color(1f, .7f, .45f), 3f), top + Vector3.up * .38f, new Vector3(.04f, .08f, .04f), ctx.Rng, 0f);
                        halos.Add(top + Vector3.up * .4f, .9f, new Color(1f, .7f, .45f), .9f);
                    }
                    pillars++;
                }
                else if (roll < .93f && sunk < 10 && !NearPath(x, z, 5f))
                {
                    // an amp or a pedal half sunk, its light still on
                    var rot = Quaternion.Euler(ctx.Range(-25f, 25f), ctx.Range(0, 360f), ctx.Range(-20f, 20f));
                    var big = ctx.Chance(.5f);
                    var size = big ? new Vector3(1.6f, 1.3f, .8f) : new Vector3(1.4f, .5f, 1.1f);
                    var c = w + Vector3.up * (big ? .1f : -.1f);
                    mk.Box(big ? black : WorldMaterials.Surface(Glows[sunk % Glows.Length] * .7f, World.Surface.Painted), c, size, rot);
                    var col = Glows[(sunk + 2) % Glows.Length];
                    var led = c + rot * new Vector3(size.x * .35f, size.y * .5f + .01f, size.z * .3f);
                    mk.Box(GlowM(col, 3.4f), led, Vector3.one * .08f, rot);
                    halos.Add(led + Vector3.up * .3f, .9f, col, .9f);
                    solid.Box(black, c, size, rot);
                    sunk++;
                }
            }
            // weeping willows round the banks, standing in the shallows
            for (var k = 0; k < 64; k += 3)
            {
                var a = k * Mathf.PI * 2f / 64f + ctx.Range(-.05f, .05f);
                var r = edge[k] - ctx.Range(2f, 6f);
                float x = heart.x + Mathf.Cos(a) * r, z = heart.y + Mathf.Sin(a) * r;
                if (OnIsland(x, z, -4f) || NearPath(x, z, 5f) || InNoGrass(x, z, 2f)) continue;
                Willow(ctx, mk, soft, new Vector3(x, ctx.Ground(x, z), z), ctx.Range(.9f, 1.3f));
                willows++;
            }

            // ---------------------------------------------------------------- the hills
            var shrub = WorldMaterials.Surface(new Color(.4f, .5f, .42f), World.Surface.Foliage); var blossom = WorldMaterials.Surface(DustyPink, World.Surface.Foliage); var blossomB = WorldMaterials.Surface(new Color(.95f, .78f, .85f), World.Surface.Foliage);
            int things = 0;
            const float cell = 34f;
            for (var x = ctx.MinX; x < ctx.MaxX; x += cell)
            for (var z = ctx.MinZ; z < ctx.MaxZ; z += cell)
            {
                float px = x + ctx.Range(0f, cell), pz = z + ctx.Range(0f, cell);
                if (InMarsh(px, pz, -6f) || !Open(ctx, px, pz, 5f)) continue;
                var inWood = Thick(px, pz) > .1f;                                    // the wood grows its own; loose lamps, benches and speakers are gone (they read as sprinkled)
                var p = ctx.OnGround(px, pz);
                var toFen = new Vector3(heart.x - px, 0, heart.y - pz).normalized;
                var roll = ctx.Range(0f, 1f);
                if (inWood || roll >= .6f) continue;
                if (roll < .3f) { Willow(ctx, mk, soft, p, ctx.Range(.8f, 1.2f)); willows++; }
                else if (roll < .52f)
                {
                    // flowering shrubs
                    var n = ctx.Rng.Next(2, 5);
                    for (var k = 0; k < n; k++)
                    {
                        var q = ctx.OnGround(px + ctx.Range(-3f, 3f), pz + ctx.Range(-3f, 3f));
                        var s = ctx.Range(.6f, 1.2f);
                        soft.Blob(shrub, q + Vector3.up * s * .5f, new Vector3(s, s * .7f, s), ctx.Rng, .3f);
                        for (var j = 0; j < 6; j++) soft.Blob(j % 2 == 0 ? blossom : blossomB, q + Vector3.up * s * .5f + Random3(ctx) * s * .9f, Vector3.one * .14f, ctx.Rng, .2f);
                    }
                }
                else if (roll < .6f)
                {
                    // two standing stones leaning together
                    foreach (var sd in new[] { -1f, 1f })
                    {
                        var q = p + Vector3.Cross(Vector3.up, toFen) * sd * 1.2f;
                        q = ctx.OnGround(q.x, q.z);
                        var h = ctx.Range(2.4f, 3.6f);
                        mk.Box(stoneDark, q + Vector3.up * (h / 2f - .3f), new Vector3(.9f, h, .5f), Quaternion.LookRotation(toFen) * Quaternion.Euler(0, 0, -sd * 8f));
                        solid.Box(stoneDark, q + Vector3.up * (h / 2f - .3f), new Vector3(.9f, h, .5f), Quaternion.LookRotation(toFen));
                    }
                    if (ctx.Chance(.5f)) { var col = Glows[things % Glows.Length]; mk.Blob(GlowM(col, 3f), p + Vector3.up * .4f, Vector3.one * .15f, ctx.Rng, 0f); halos.Add(p + Vector3.up * .5f, 1f, col, .9f); }
                }
                else if (roll < .72f && Tilt(ctx, px, pz, 2f) > .8f) continue;   // the bench and the fallen cabinet only on gentle ground
                else if (roll < .68f)
                {
                    // a bench with a lamp, facing the fen
                    var rot = Quaternion.LookRotation(toFen); var sd = Vector3.Cross(Vector3.up, toFen);
                    mk.Box(wood, p + Vector3.up * .46f, new Vector3(1.8f, .08f, .45f), rot);
                    mk.Box(wood, p + Vector3.up * .8f - toFen * .22f, new Vector3(1.8f, .35f, .06f), rot * Quaternion.Euler(-10f, 0, 0));
                    foreach (var s in new[] { -1f, 1f }) mk.Box(iron, p + sd * s * .8f + Vector3.up * .23f, new Vector3(.08f, .46f, .42f), rot);
                    solid.Box(wood, p + Vector3.up * .5f, new Vector3(1.8f, 1f, .5f), rot);
                    Lamp(ctx, mk, ctx.Root, ctx.OnGround(p.x + sd.x * 1.6f, p.z + sd.z * 1.6f), Glows[things % Glows.Length], 2.5f);
                }
                else if (roll < .72f)
                {
                    // a speaker cabinet fallen on its back, its two cones to the sky, overgrown: ivy over its edges,
                    // flowers in the cones, its little power light still on (a plain black box read as a stray cube)
                    var yaw = Quaternion.Euler(0, ctx.Range(0, 360f), ctx.Range(-6f, 6f));
                    var cab = WorldMaterials.Surface(new Color(.2f, .18f, .22f), World.Surface.Painted); var grille = WorldMaterials.Surface(new Color(.55f, .55f, .6f), World.Surface.Metal);
                    var cone = WorldMaterials.Solid(new Color(.1f, .1f, .11f));
                    mk.Box(cab, p + Vector3.up * .45f, new Vector3(1.4f, .9f, 2f), yaw);
                    mk.Box(grille, p + Vector3.up * .92f, new Vector3(1.46f, .05f, 2.06f), yaw);
                    mk.Box(cab, p + Vector3.up * .935f, new Vector3(1.3f, .04f, 1.9f), yaw);
                    var top = p + Vector3.up * .96f;
                    mk.Prism(cone, top + yaw * new Vector3(0, 0, -.35f), Vector3.up, .5f, .02f, 16); mk.Prism(grille, top + yaw * new Vector3(0, .02f, -.35f), Vector3.up, .14f, .02f, 10);
                    mk.Prism(cone, top + yaw * new Vector3(0, 0, .62f), Vector3.up, .2f, .02f, 12);
                    mk.Box(GlowM(Glows[things % Glows.Length], 3f), top + yaw * new Vector3(.55f, .01f, .85f), new Vector3(.07f, .04f, .07f), yaw);
                    for (var j = 0; j < 7; j++) mk.Blob(leafM, p + yaw * new Vector3(ctx.Range(-.8f, .8f), ctx.Range(.2f, .95f), j % 2 == 0 ? -1f : 1f), new Vector3(.35f, .3f, .25f), ctx.Rng, .3f);
                    for (var j = 0; j < 10; j++) mk.Blob(j % 2 == 0 ? GlowM(HotPink, 1.4f) : blossom, top + yaw * new Vector3(ctx.Range(-.6f, .6f), ctx.Range(.03f, .2f), ctx.Range(-.85f, .85f)), Vector3.one * .17f, ctx.Rng, .2f);
                    halos.Add(top + Vector3.up * .5f, 1.2f, HotPink, .4f);
                    solid.Box(cab, p + Vector3.up * .5f, new Vector3(1.5f, 1f, 2.1f), yaw);
                }
                else if (roll < .78f) Lamp(ctx, mk, ctx.Root, p, Glows[things % Glows.Length], ctx.Range(2.4f, 3.2f));
                else continue;
                noGrass.Add(new Vector3(px, 2f, pz));
                things++;
            }

            // ---------------------------------------------------------------- at the end of each trail
            for (var i = 0; i < life.hillSpots.Count; i++)
            {
                var s = life.hillSpots[i];
                var toFen = new Vector3(heart.x - s.x, 0, heart.y - s.z).normalized;
                switch (i % 4)
                {
                    case 0: BellTower(ctx, mk, solid, s, toFen); break;
                    case 1: StoneCircle(ctx, mk, solid, s); break;
                    case 2: MoonGate(ctx, mk, solid, s, toFen); break;
                    default: LanternWillow(ctx, mk, s); break;
                }
                noGrass.Add(new Vector3(s.x, 8f, s.z));
            }
            // ---------------------------------------------------------------- a finer layer on the hills
            // the hills read empty between the bigger things: foxglove clumps with softly glowing bells, drifts of
            // feather grass, and now and then a little cairn with a candle on top
            var stalk = WorldMaterials.Surface(new Color(.36f, .46f, .38f), World.Surface.Foliage); var feather = WorldMaterials.Surface(new Color(.86f, .8f, .74f), World.Surface.Foliage);
            Color[] bells = { HotPink, Lilac, new Color(1f, .92f, .95f) };
            int foxgloves = 0, cairns = 0;
            const float fine = 20f;
            for (var x = ctx.MinX + fine / 2f; x < ctx.MaxX; x += fine)
            for (var z = ctx.MinZ + fine / 2f; z < ctx.MaxZ; z += fine)
            {
                float px = x + ctx.Range(-8f, 8f), pz = z + ctx.Range(-8f, 8f);
                if (InMarsh(px, pz, -4f) || !Open(ctx, px, pz, 2.5f) || !ctx.IsFree(px, pz, 2f)) continue;
                var roll = ctx.Range(0f, 1f);
                if (Thick(px, pz) > .5f) continue;
                if (roll < .38f)
                {
                    var col = bells[(int)(ctx.Range(0f, 2.99f))]; var glow = GlowM(col, 1.3f);
                    for (var k = 0; k < ctx.Rng.Next(3, 7); k++)
                    {
                        var q = ctx.OnGround(px + ctx.Range(-1.2f, 1.2f), pz + ctx.Range(-1.2f, 1.2f)); var h = ctx.Range(.7f, 1.4f);
                        soft.Prism(stalk, q, Vector3.up, .025f, h, 4);
                        for (var j = 0; j < 5; j++) soft.Blob(glow, q + Vector3.up * (h * .45f + j * h * .11f) + new Vector3(.05f, 0, .03f), new Vector3(.05f, .07f, .05f) * (1.15f - j * .12f), ctx.Rng, 0f);
                    }
                    foxgloves++;
                }
                else if (roll < .7f)
                {
                    for (var k = 0; k < ctx.Rng.Next(5, 10); k++)
                    {
                        var q = ctx.OnGround(px + ctx.Range(-1.8f, 1.8f), pz + ctx.Range(-1.8f, 1.8f)); var lean = new Vector3(ctx.Range(-.25f, .25f), 1f, ctx.Range(-.25f, .25f)).normalized;
                        soft.Prism(feather, q, lean, .02f, ctx.Range(.6f, 1.1f), 3, .2f);
                        soft.Blob(feather, q + lean * ctx.Range(.8f, 1.15f), new Vector3(.05f, .14f, .05f), ctx.Rng, .1f);
                    }
                }
                else if (roll < .74f && cairns < 40)
                {
                    var q = ctx.OnGround(px, pz); var y = 0f;
                    for (var k = 0; k < 4; k++) { var rr = .35f - k * .06f; mk.Blob(k % 2 == 0 ? stoneM : stoneDark, q + Vector3.up * (y + rr * .4f), new Vector3(rr, rr * .45f, rr * .9f), ctx.Rng, .15f); y += rr * .75f; }
                    mk.Prism(WorldMaterials.Solid(new Color(.95f, .92f, .88f)), q + Vector3.up * y, Vector3.up, .04f, .14f, 6);
                    mk.Blob(GlowM(new Color(1f, .7f, .45f), 3f), q + Vector3.up * (y + .2f), new Vector3(.03f, .06f, .03f), ctx.Rng, 0f);
                    halos.Add(q + Vector3.up * (y + .3f), .7f, new Color(1f, .7f, .45f), .8f);
                    ArtistBits.PostCollider(ctx.Root, q, y, .3f);
                    cairns++;
                }
            }
            Debug.Log($"The Shoegaze Fens: {foxgloves} foxglove clumps and {cairns} candle cairns on the hills");
            // three photo spots out on the hills, looking back over the fen (the photo tour shoots every "Shot:" mark)
            foreach (var k in new[] { 8, 30, 52 })
            {
                var a = k * Mathf.PI * 2f / 64f; var r = edge[k] + 30f;
                float hx = heart.x + Mathf.Cos(a) * r, hz = heart.y + Mathf.Sin(a) * r;
                if (!ctx.IsLand(hx, hz, 4f)) continue;
                var cam = ctx.OnGround(hx, hz) + Vector3.up * 1.6f;
                var look = new Vector3(heart.x, waterY + 2f, heart.y) - cam;
                var m = new GameObject("Shot: the hills " + k).transform; m.SetParent(ctx.Root, false);
                m.SetPositionAndRotation(cam, Quaternion.LookRotation(look.normalized));
            }
            Debug.Log($"The Shoegaze Fens: {lilies} lily pads, {pillars} pillars, {sunk} sunken amps, {willows} willows, {things} things on the hills");
        }

        /// The ground's tilt round a spot: the biggest height difference across a circle of radius r.
        static float Tilt(LandContext ctx, float x, float z, float r)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (var k = 0; k < 8; k++) { var a = k * Mathf.PI / 4f; var h = ctx.Ground(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
            return hi - lo;
        }

        static Vector3 Random3(LandContext ctx) => new Vector3(ctx.Range(-1f, 1f), ctx.Range(-.3f, 1f), ctx.Range(-1f, 1f)).normalized;

        /// A weeping willow: a dark leaning trunk splitting into limbs that arch up and out and droop at their ends,
        /// long tapering curtains of leaves hanging from all along them (pale green, some tinged pink, a few
        /// with blossom at the tips), and a few soft clumps of leaves over the crown. Leaves go in 'leaves' (you
        /// walk through them); the trunk has a collider.
        void Willow(LandContext ctx, MeshKit mk, MeshKit leaves, Vector3 at, float scale)
        {
            var bark = WorldMaterials.Surface(new Color(.3f, .26f, .28f), World.Surface.Bark);
            var greens = new[] { WorldMaterials.Surface(new Color(.55f, .66f, .5f), World.Surface.Foliage), WorldMaterials.Surface(new Color(.64f, .72f, .56f), World.Surface.Foliage), WorldMaterials.Surface(new Color(.72f, .64f, .68f), World.Surface.Foliage), WorldMaterials.Surface(new Color(.48f, .6f, .48f), World.Surface.Foliage) };
            var lean = (Vector3.up + new Vector3(ctx.Range(-.15f, .15f), 0, ctx.Range(-.15f, .15f))).normalized;
            var h = 4f * scale;
            mk.Prism(bark, at - Vector3.up * .5f, lean, .42f * scale, h + .5f, 8, .55f);
            var crown = at + lean * h;
            var limbs = ctx.Rng.Next(6, 9);
            for (var k = 0; k < limbs; k++)
            {
                var yaw = k * 360f / limbs + ctx.Range(-18f, 18f);
                var outDir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                var reach = ctx.Range(2.6f, 3.8f) * scale; var lift = ctx.Range(1.2f, 2.2f) * scale;
                // the limb: up and out, then drooping (a short curve of pieces)
                Vector3 L(float t) => crown + outDir * reach * t + Vector3.up * (lift * Mathf.Sin(t * Mathf.PI * .8f) - t * t * .6f * scale);
                for (var i = 0; i < 4; i++)
                {
                    var a = L(i / 4f); var b = L((i + 1) / 4f);
                    mk.Prism(bark, a, (b - a).normalized, .13f * scale * (1f - i * .2f), Vector3.Distance(a, b) + .05f, 5, .8f);
                }
                // curtains hanging from along the limb
                for (var j = 0; j < 9; j++)
                {
                    var t = ctx.Range(.25f, 1f);
                    var top = L(t) + new Vector3(ctx.Range(-.3f, .3f), 0, ctx.Range(-.3f, .3f));
                    var ground = Mathf.Max(ctx.Ground(top.x, top.z), waterY);
                    var len = Mathf.Min(top.y - ground - ctx.Range(.2f, 1.2f), ctx.Range(2.2f, 4.8f) * scale);
                    if (len < .6f) continue;
                    var w = ctx.Range(.12f, .2f) * scale;
                    // each leaf colour hangs at its own slight turn (5 degrees apart), so two curtains of
                    // different greens never lie in the same plane and flicker
                    var shade = (k + j) % greens.Length;
                    var across = Quaternion.Euler(0, shade * 5f - 7.5f, 0) * Vector3.Cross(Vector3.up, outDir) * w;
                    var tip = top - Vector3.up * len + outDir * ctx.Range(-.1f, .25f);
                    var m = greens[shade];
                    foreach (var inside in new[] { top + outDir, top - outDir })
                    {
                        leaves.Tri(m, top - across, top + across, tip, inside);
                        leaves.Tri(m, top, tip + across * .3f, tip - across * .3f, inside);
                    }
                    if (j % 4 == 0) leaves.Blob(WorldMaterials.Surface(new Color(.95f, .76f, .84f), World.Surface.Foliage), tip, Vector3.one * .07f, ctx.Rng, .2f);
                }
            }
            for (var k = 0; k < 4; k++)
                leaves.Blob(greens[k % greens.Length], crown + Vector3.up * ctx.Range(.8f, 1.6f) * scale + new Vector3(ctx.Range(-1.2f, 1.2f), 0, ctx.Range(-1.2f, 1.2f)) * scale, new Vector3(1.6f, .7f, 1.6f) * scale, ctx.Rng, .3f);
            ArtistBits.PostCollider(ctx.Root, at, h, .45f * scale);
            noGrass.Add(new Vector3(at.x, 1.2f, at.z));
        }

        void BellTower(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at, Vector3 face)
        {
            var rot = Quaternion.LookRotation(face); var up = Vector3.up; const float H = 14f;
            foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                var p = at + rot * new Vector3(sx * 1.6f, 0, sz * 1.6f);
                var h = H - (sx > 0 && sz > 0 ? 3.5f : ctx.Range(0f, 1f));
                // each leg reaches down to the ground under it (on a hillside the downhill legs hung in the air)
                var low = Mathf.Max(0f, at.y - ctx.Ground(p.x, p.z)); h += low; p -= up * low;
                mk.Box(stoneM, p + up * (h / 2f - .5f), new Vector3(1f, h, 1f), rot);
                solid.Box(stoneM, p + up * (h / 2f - .5f), new Vector3(1f, h, 1f), rot);
            }
            mk.Box(stoneM, at + up * 6f, new Vector3(4.2f, .5f, 4.2f), rot);
            mk.Box(stoneM, at + up * (H - 3f), new Vector3(4.2f, .4f, 4.2f), rot);
            var bell = at + up * (H - 5f);
            var brass = WorldMaterials.Surface(new Color(.8f, .62f, .32f), World.Surface.Metal);
            mk.Prism(brass, bell - up * .8f, up, .9f, 1.3f, 14, .5f);
            mk.Box(iron, bell + up * .7f, new Vector3(.1f, .5f, .1f), Quaternion.identity);
            mk.Blob(GlowM(Lilac, 3f), bell - up * 1.1f, Vector3.one * .25f, ctx.Rng, 0f);
            halos.Add(bell - up * .5f, 2.4f, Lilac, 1f);
            ArtistBits.PointLight(ctx.Root, bell - up * 1.5f, Lilac, 16f, 1.6f);
            life.hillBell = bell;
        }

        void StoneCircle(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at)
        {
            var up = Vector3.up;
            for (var k = 0; k < 9; k++)
            {
                var a = k * Mathf.PI * 2f / 9f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var p = ctx.OnGround(at.x + d.x * 7f, at.z + d.z * 7f);
                var h = ctx.Range(2.5f, 4f);
                var rot = Quaternion.LookRotation(d) * Quaternion.Euler(ctx.Range(-5f, 5f), 0, ctx.Range(-5f, 5f));
                mk.Box(stoneDark, p + up * (h / 2f - .4f), new Vector3(1.2f, h, .7f), rot);
                solid.Box(stoneDark, p + up * (h / 2f - .4f), new Vector3(1.2f, h, .7f), rot);
                var col = Glows[k % Glows.Length];
                mk.Box(GlowM(col, 3f), p + up * (h / 2f - .4f) + rot * new Vector3(0, h * .05f + .4f, -.4f), new Vector3(.12f, h * .5f, .02f), rot);   // in the stone's own frame (it leans), so the slit stays proud of its face
                halos.Add(p + up * (h * .55f) - d * 1.5f, 1.2f, col, .8f);
            }
            mk.Box(stoneM, at + up * .4f, new Vector3(2.4f, .8f, 1.4f), Quaternion.identity);
            solid.Box(stoneM, at + up * .4f, new Vector3(2.4f, .8f, 1.4f), Quaternion.identity);
            mk.Blob(GlowM(HotPink, 3.4f), at + up * 1.3f, Vector3.one * .4f, ctx.Rng, .05f);
            halos.Add(at + up * 1.3f, 2.4f, HotPink, 1f);
            ArtistBits.PointLight(ctx.Root, at + up * 2f, HotPink, 16f, 1.6f);
        }

        void MoonGate(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at, Vector3 face)
        {
            var up = Vector3.up; var side = Vector3.Cross(up, face); var c = at + up * 2.6f;
            for (var k = 0; k < 24; k++)
            {
                float a0 = k * Mathf.PI / 12f, a1 = (k + 1) * Mathf.PI / 12f;
                Vector3 P(float a, float r) => c + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
                var p0 = P(a0, 2.9f); var p1 = P(a1, 2.9f);
                mk.Box(stoneM, (p0 + p1) / 2f, new Vector3(.7f, .7f, Vector3.Distance(p0, p1) + .1f), Quaternion.LookRotation(p1 - p0, face));
                var g0 = P(a0, 2.45f); var g1 = P(a1, 2.45f);
                mk.Box(GlowM(Lilac, 2.6f), (g0 + g1) / 2f, new Vector3(.12f, .12f, Vector3.Distance(g0, g1) + .02f), Quaternion.LookRotation(g1 - g0, face));
            }
            foreach (var s in new[] { -1f, 1f }) ArtistBits.PostCollider(ctx.Root, at + side * s * 2.6f, 4f, .5f);
            solid.Box(stoneM, c + up * 2.7f, new Vector3(5f, .8f, .8f), Quaternion.LookRotation(face));
            halos.Add(c + face * 2f, 2.6f, Lilac, .9f); halos.Add(c - face * 2f, 2.6f, Lilac, .9f);
            ArtistBits.PointLight(ctx.Root, c, Lilac, 14f, 1.4f);
        }

        void LanternWillow(LandContext ctx, MeshKit mk, Vector3 at)
        {
            Willow(ctx, mk, soft, at, 1.8f);
            for (var k = 0; k < 14; k++)
            {
                var a = ctx.Range(0, Mathf.PI * 2f); var r = ctx.Range(2f, 5f);
                var p = at + new Vector3(Mathf.Cos(a) * r, ctx.Range(3.5f, 6.5f), Mathf.Sin(a) * r);
                var col = Glows[k % Glows.Length];
                mk.Box(WorldMaterials.Surface(new Color(.6f, .55f, .5f), World.Surface.Wood), p + Vector3.up * .5f, new Vector3(.02f, 1f, .02f), Quaternion.identity);
                mk.Box(GlowM(col, 2.8f), p, new Vector3(.25f, .35f, .25f), Quaternion.Euler(0, a * Mathf.Rad2Deg, 0));
                if (k % 2 == 0) halos.Add(p, 1.2f, col, .9f);
            }
            ArtistBits.PointLight(ctx.Root, at + Vector3.up * 4f, HotPink, 18f, 1.5f);
        }
    }
}
