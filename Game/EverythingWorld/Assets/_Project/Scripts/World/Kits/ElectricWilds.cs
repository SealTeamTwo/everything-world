using System.Collections.Generic;
using UnityEngine;
using static EverythingWorld.World.PlaceTools;

namespace EverythingWorld.World
{
    /// The festival round the stages, every part in its own place: a Ferris wheel turning on the highest open hill,
    /// the Camping Field, the Food Court, the Soft Garden of inflatables, the Synth Circle, light towers and
    /// glowsticks where the crowds stand, a ring of hedgerows, and clumps of trees out in the far fields.
    public partial class ElectricKit
    {
        // ---------------------------------------------------------------- laid out, not scattered
        // Everything round the stages has its own place, set by hand (it used to be rolled by dice on a grid, and
        // read as things sprinkled over a lawn): tents in the Camping Field, trucks in the Food Court, every
        // inflatable in the Soft Garden, the hay-bale synths in the Synth Circle. A ring of hedgerows with gaps and
        // trees divides the festival from the outer fields, where clumps of trees each have somewhere to sit.
        static readonly Vector2 CampAt = new Vector2(10180, 6578), FoodAt = new Vector2(9905, 6566), GardenAt = new Vector2(10190, 6790), SynthAt = new Vector2(9940, 6690);
        static readonly (Vector2 at, float r)[] Districts = { (CampAt, 64f), (FoodAt, 20f), (GardenAt, 44f), (SynthAt, 16f) };
        static readonly Vector2[] HedgeRing =
        {
            new Vector2(9640, 6800), new Vector2(9760, 6828), new Vector2(9900, 6815), new Vector2(10010, 6800), new Vector2(10112, 6770),
            new Vector2(10122, 6700), new Vector2(10112, 6640), new Vector2(10118, 6560), new Vector2(10100, 6470), new Vector2(10060, 6360),
            new Vector2(10040, 6250), new Vector2(9940, 6222), new Vector2(9820, 6250), new Vector2(9700, 6240), new Vector2(9600, 6262),
            new Vector2(9520, 6330), new Vector2(9480, 6400), new Vector2(9470, 6500), new Vector2(9500, 6600), new Vector2(9580, 6690), new Vector2(9640, 6800),
        };
        static readonly Vector2[] Copses =
        {
            new Vector2(9380, 6560), new Vector2(9420, 6330), new Vector2(9350, 6640), new Vector2(9560, 6170), new Vector2(9900, 6120), new Vector2(10160, 6360),
            new Vector2(10230, 6300), new Vector2(9760, 6920), new Vector2(10000, 6930), new Vector2(10250, 6890), new Vector2(9690, 5960), new Vector2(9740, 5920),
            new Vector2(9620, 6060), new Vector2(9480, 6230), new Vector2(9300, 6450), new Vector2(10060, 6940), new Vector2(9880, 6960), new Vector2(9560, 6760),
        };
        static readonly Color[] Petals = { new Color(1f, .45f, .65f), new Color(1f, .9f, .35f), new Color(.98f, .97f, .94f), new Color(.45f, .6f, 1f), new Color(1f, .6f, .25f) };
        Material hedgeM, leafM, barkM, troddenM;

        static bool InDistrict(float x, float z, float pad)
        {
            foreach (var (at, r) in Districts) { float dx = x - at.x, dz = z - at.y, rr = r + pad; if (dx * dx + dz * dz < rr * rr) return true; }
            return false;
        }

        static Vector2 V2(Vector3 v) => new Vector2(v.x, v.z);

        Vector3 NearestWalk(Vector3 c)
        {
            var best = center; var bd = float.MaxValue;
            foreach (var (p, w) in walkPoints) { if (w == 0) continue; var d = (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z); if (d < bd) { bd = d; best = p; } }
            return best;
        }

        void Festival(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            hedgeM = WorldMaterials.Surface(new Color(.2f, .36f, .2f), Surface.Foliage); leafM = WorldMaterials.Surface(new Color(.3f, .48f, .28f), Surface.Foliage);
            barkM = WorldMaterials.Surface(new Color(.36f, .28f, .22f), Surface.Bark); troddenM = WorldMaterials.Surface(Trodden, Surface.Stone);
            FerrisWheel(ctx, mk, solid);
            var tents = CampingField(ctx, mk, solid);
            FoodCourt(ctx, mk, solid);
            SoftGarden(ctx, mk, solid);
            SynthCircle(ctx, mk, solid);
            StageCrowd(ctx, mk, solid);
            var hedge = Hedgerow(ctx, mk, solid, HedgeRing);
            var copses = 0; for (var i = 0; i < Copses.Length; i++) if (Copse(ctx, mk, solid, Copses[i], i)) copses++;
            Debug.Log($"The Electric Fields: a camping field of {tents} tents, the food court, the soft garden, the synth circle, {hedge:0} m of hedgerow, {copses} copses");
        }

        /// A string of festoon bulbs swagged from a to b (they pulse with the walkways' strings).
        void Festoon(MeshKit mk, Vector3 a, Vector3 b, float sag = .7f)
        {
            var n = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(a, b) / .9f)); var prev = a;
            for (var j = 1; j <= n; j++)
            {
                var t = j / (float)n; var q = Vector3.Lerp(a, b, t) - Vector3.up * Mathf.Sin(t * Mathf.PI) * sag;
                soft.Box(rope, (prev + q) / 2f, new Vector3(.02f, .02f, Vector3.Distance(prev, q) + .01f), Quaternion.LookRotation(q - prev));
                if (j % 2 == 0 && life.festoon.Length > 0) mk.Blob(life.festoon[(j / 2) % life.festoon.Length], q - Vector3.up * .08f, Vector3.one * .07f, prng, 0f);
                if (j % 6 == 0) halos.Add(q - Vector3.up * .1f, .8f, new Color(1f, .82f, .55f), .7f);
                prev = q;
            }
        }

        void Tree(LandContext ctx, MeshKit mk, Vector3 p, float h)
        {
            var up = Vector3.up; var w = h * .42f;
            mk.Prism(barkM, p - up * .3f, up, .12f + h * .04f, h * .62f + .3f, 7, .65f); ArtistBits.PostCollider(ctx.Root, p, h * .6f, .14f + h * .04f);
            soft.Blob(leafM, p + up * (h * .74f), new Vector3(w, h * .3f, w), prng, .22f);
            soft.Blob(leafM, p + up * (h * .94f) + new Vector3(w * .3f, 0, -w * .2f), new Vector3(w * .7f, h * .22f, w * .7f), prng, .22f);
            soft.Blob(leafM, p + up * (h * .62f) + new Vector3(-w * .45f, 0, w * .3f), new Vector3(w * .6f, h * .18f, w * .6f), prng, .22f);
        }

        // ---------------------------------------------------------------- the hedgerows and the copses
        /// A farm hedge along a line, on the ground, with a tree grown up through it every so often. It stops for
        /// every walkway and place, and has a gap to walk through every fifty metres. Returns the length made.
        float Hedgerow(LandContext ctx, MeshKit mk, MeshKit solid, Vector2[] line)
        {
            var up = Vector3.up; var made = 0f; var run = 0f; var sinceTree = 12f; var k = 0;
            for (var i = 0; i + 1 < line.Length; i++)
            {
                var a = line[i]; var b = line[i + 1]; var len = Vector2.Distance(a, b); if (len < 1f) continue;
                var d2 = (b - a) / len; var rot = Quaternion.LookRotation(new Vector3(d2.x, 0, d2.y));
                for (var t = 0f; t < len; t += 2.6f, run += 2.6f, k++)
                {
                    var q = a + d2 * t;
                    if (run % 52f > 45.5f) continue;                                   // a gap to walk through
                    if (!ctx.IsLand(q.x, q.y, 8f) || NearPath(q.x, q.y, 4.5f) || InFootprint(ctx, q.x, q.y, 4f) || InDistrict(q.x, q.y, 3f) || InNoGrass(q.x, q.y, 2f)) continue;
                    var p = ctx.OnGround(q.x, q.y); var hgt = 1.5f + WindMesh.Patch(q.x, q.y, .08f, 7f) * .7f;
                    mk.Box(hedgeM, p + up * (hgt / 2f - .2f), new Vector3(1.5f, hgt + .4f, 2.9f), rot);
                    solid.Box(hedgeM, p + up * (hgt / 2f), new Vector3(1.3f, hgt, 2.7f), rot);
                    if (k % 2 == 0) soft.Blob(hedgeM, p + up * hgt, new Vector3(1f, .5f, 1.5f), prng, .25f);
                    sinceTree += 2.6f; made += 2.6f;
                    if (sinceTree > 19f + (k % 5) * 3f) { Tree(ctx, mk, p, 6.5f + (k % 4) * 1.3f); sinceTree = 0f; }
                }
            }
            return made;
        }

        /// A clump of trees out in the far fields, one of them tall, with two bales to sit on and a small light,
        /// looking back at the festival.
        bool Copse(LandContext ctx, MeshKit mk, MeshKit solid, Vector2 at, int index)
        {
            if (!ctx.IsLand(at.x, at.y, 16f) || !Open(ctx, at.x, at.y, 10f)) return false;
            var c = ctx.OnGround(at.x, at.y); var n = 5 + index % 4;
            for (var k = 0; k < n; k++)
            {
                var a = k * 2.4f + index; var r = k == 0 ? 0f : 3f + (k * 37 % 10) * .7f;
                var p = ctx.OnGround(c.x + Mathf.Cos(a) * r, c.z + Mathf.Sin(a) * r);
                Tree(ctx, mk, p, k == 0 ? 11.5f : 6f + (k * 13 % 5)); noGrass.Add(new Vector3(p.x, .8f, p.z));
            }
            var face = FaceTo(c, center); var seat = c + face * 12f; var sd = Vector3.Cross(Vector3.up, face);
            if (ctx.IsLand(seat.x, seat.z, 6f) && !NearPath(seat.x, seat.z, 3f))
            {
                BaleSeats(mk, solid, seat, face, 2);
                LightPole(ctx, mk, G(seat - face * 1.4f + sd * 2.6f), Neon[index % Neon.Length], 3f);
                noGrass.Add(new Vector3(seat.x, 2.4f, seat.z));
            }
            return true;
        }

        // ---------------------------------------------------------------- the Camping Field
        /// One field of tents east of the main stage, toward the sea: a scaffold arch, a straw lane down the middle
        /// under festoon lights, six rows of tents with a clearing round every fire, floodlights at the corners and
        /// the toilets at the far end. Returns how many tents.
        int CampingField(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var up = Vector3.up; var c = new Vector3(CampAt.x, 0, CampAt.y); Vector3 X = Vector3.right, Z = Vector3.forward; const float half = 50f;
            Vector3 At(float x, float z) => ctx.OnGround(c.x + x, c.z + z);
            StrawWay(ctx, mk, new[] { new Vector2(c.x - half - 10f, c.z) });
            var lane = new List<Vector3>(); for (var x = -half - 10f; x <= half + 2f; x += 3f) lane.Add(At(x, 0));
            Strip(mk, lane, troddenM, PathW, .05f, ctx); foreach (var p in lane) Remember(p, 701);
            // the arch
            var ar = At(-half - 5f, 0);
            foreach (var s in new[] { -1f, 1f }) { var foot = At(-half - 5f, s * 3.4f); mk.Box(metal, foot + up * 2.6f, new Vector3(.5f, 5.6f, .5f)); ArtistBits.PostCollider(ctx.Root, foot, 5f, .35f); for (var k = 0; k < 3; k++) soft.Box(WorldMaterials.Surface(Bunting[(k + (s > 0 ? 3 : 0)) % Bunting.Length], Surface.Cloth), foot + up * (1.4f + k * 1.2f) - X * .28f, new Vector3(.02f, 1f, .6f)); }
            mk.Box(dark, ar + up * 5.6f, new Vector3(.25f, 1.3f, 7.6f));
            ArtistBits.Label(ctx.Root, "CAMPING", ar + up * 5.6f - X * .14f, -X, .7f, new Color(1f, .9f, .6f), TextAnchor.MiddleCenter);
            ArtistBits.Label(ctx.Root, "BACK TO THE MUSIC", ar + up * 5.6f + X * .14f, X, .42f, new Color(1f, .9f, .6f), TextAnchor.MiddleCenter);
            halos.Add(ar + up * 5.6f - X * 2f, 3.5f, Sunset, .6f); ArtistBits.PointLight(ctx.Root, ar + up * 4.6f - X * 2f, new Color(1f, .78f, .5f), 14f, 1.4f);
            // festoons zigzag down the lane
            Vector3? prev = null; var pk = 0;
            for (var x = -half + 2f; x <= half; x += 12.5f, pk++)
            {
                var g = At(x, pk % 2 == 0 ? 2.7f : -2.7f); mk.Prism(wood, g - up * .3f, up, .07f, 4.3f, 6); ArtistBits.PostCollider(ctx.Root, g, 4f, .1f);
                var top = g + up * 3.9f; if (prev.HasValue) Festoon(mk, prev.Value, top); prev = top;
            }
            // fires in the lanes between the rows, a clearing round each
            var fires = new List<Vector3>();
            foreach (var fz in new[] { -14.5f, 14.5f }) foreach (var fx in new[] { -32f, 0f, 32f }) fires.Add(At(fx + (fz > 0 ? 6f : -6f), fz));
            string[] campTalk =
            {
                "We've been coming to this fire since before it was lit.", "My tent is the blue one. They're all the blue one in the dark.", "Somebody has a guitar. Somebody always has a guitar.",
                "Sit down. You look like you've walked the whole site.", "You can hear three stages from here. They sort of agree.", "I came back for a jumper two hours ago.",
            };
            for (var i = 0; i < fires.Count; i++)
            {
                var f = fires[i];
                mk.Blob(GlowM(new Color(1f, .55f, .2f), 3f), f + up * .25f, new Vector3(.4f, .25f, .4f), ctx.Rng, .3f);
                for (var k = 0; k < 7; k++) { var d = Quaternion.Euler(0, k * 51f, 0) * Z; mk.Blob(WorldMaterials.Surface(new Color(.45f, .44f, .42f), Surface.Stone), f + d * .62f + up * .08f, new Vector3(.18f, .13f, .18f), ctx.Rng, .2f); }
                halos.Add(f + up * .5f, 2f, new Color(1f, .55f, .2f), 1f);
                if (i % 2 == 0) { var fl = ArtistBits.PointLight(ctx.Root, f + up * .9f, new Color(1f, .6f, .3f), 10f, 1.5f); fl.gameObject.AddComponent<FireFlicker>().baseIntensity = 1.5f; }
                for (var k = 0; k < 4; k++)
                {
                    var d = Quaternion.Euler(0, k * 90f + 30f, 0) * Z; var lp = G(f + d * 2.3f); var along = Vector3.Cross(up, d);
                    mk.Prism(wood, lp + up * .25f - along * .9f, along, .25f, 1.8f, 8); solid.Box(wood, lp + up * .25f, new Vector3(.5f, .5f, 1.8f), Quaternion.LookRotation(along));
                    Interact.Seat(plife.transform, lp + up * .52f, -d, "Sit by the fire");
                }
                var who = G(f + Quaternion.Euler(0, 120f, 0) * Z * 2.3f);
                Folk(who + up * .5f, FaceTo(who, f), Resident.Pose.Sit, new[] { campTalk[i % campTalk.Length], campTalk[(i + 3) % campTalk.Length] });
                var pole = G(f + (X + Z).normalized * 3.6f); mk.Prism(wood, pole, up, .05f, 5.4f, 5); ArtistBits.PostCollider(ctx.Root, pole, 5f, .08f);
                var fc = WorldMaterials.Surface(Bunting[i % Bunting.Length], Surface.Cloth);
                soft.Tri(fc, pole + up * 5.4f, pole + up * 4.3f, pole + up * 4.85f + X * 1.5f, pole + Z); soft.Tri(fc, pole + up * 5.4f, pole + up * 4.3f, pole + up * 4.85f + X * 1.5f, pole - Z);
                noGrass.Add(new Vector3(f.x, 3.4f, f.z));
            }
            // the rows
            var tents = 0;
            foreach (var rz in new[] { -30f, -20f, -9f, 9f, 20f, 30f })
                for (var x = -half + 4f; x <= half - 2f; x += 5.3f)
                {
                    float px = c.x + x + ctx.Range(-.8f, .8f), pz = c.z + rz + ctx.Range(-.9f, .9f); var kindRoll = ctx.Range(0f, 1f); var turn = ctx.Range(-22f, 22f);
                    if (kindRoll > .9f || !ctx.IsLand(px, pz, 8f)) continue;
                    var near = false; foreach (var f in fires) if ((f.x - px) * (f.x - px) + (f.z - pz) * (f.z - pz) < 6.6f * 6.6f) near = true;
                    if (near) continue;
                    var p = ctx.OnGround(px, pz); var kind = kindRoll < .12f ? 2 : kindRoll < .52f ? 0 : 1;
                    Tent(ctx, mk, solid, p, Quaternion.Euler(0, turn + (rz > 0 ? 180f : 0f), 0), kind); tents++;
                    noGrass.Add(new Vector3(px, kind == 2 ? 2.2f : 1.6f, pz));
                }
            // floodlights at the corners, the toilets at the far end
            foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f }) { var q = At(sx * (half + 3f), sz * 37f); if (ctx.IsLand(q.x, q.z, 6f)) { LightTower(ctx, mk, solid, q); noGrass.Add(new Vector3(q.x, 1.5f, q.z)); } }
            foreach (var sz in new[] { -6f, 6f }) { var q = At(half + 7f, sz); if (ctx.IsLand(q.x, q.z, 6f)) { Loos(ctx, mk, solid, q, -X); noGrass.Add(new Vector3(q.x, 4f, q.z)); } }
            Shot(ctx, "the camping field", At(-half - 16f, -9f) + up * 7f, At(0, 0) + up * 1f);
            Shot(ctx, "a fire in the camping field", fires[1] + new Vector3(-5f, 1.7f, -4f), fires[1] + up * .8f);
            return tents;
        }

        /// One tent: a ridge tent, a dome, or a canvas bell tent with a lit doorway.
        void Tent(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 p, Quaternion rot, int kind)
        {
            var up = Vector3.up; var fwd = rot * Vector3.forward; var rt = rot * Vector3.right;
            var col = WorldMaterials.Surface(Bunting[ctx.Rng.Next(Bunting.Length)], Surface.Cloth);
            var l = ctx.Range(2.2f, 3f); var w = ctx.Range(1.6f, 2.2f); var h = ctx.Range(1.1f, 1.5f);
            if (kind == 0)
            {
                var a = p - fwd * l / 2f; var b = p + fwd * l / 2f;
                foreach (var s in new[] { -1f, 1f }) mk.Quad(col, a + rt * s * w / 2f, b + rt * s * w / 2f, b + up * h, a + up * h, p - rt * s);
                foreach (var e in new[] { a, b }) mk.Tri(col, e - rt * w / 2f, e + rt * w / 2f, e + up * h, p);
            }
            else if (kind == 1) mk.Blob(col, p + up * .2f, new Vector3(w * .55f, h, l * .5f), ctx.Rng, 0f);
            else
            {
                w = l = 3.6f; h = 2.9f;
                mk.Prism(canvas, p - up * .2f, up, 1.8f, 1.2f, 10); mk.Prism(canvas, p + up * 1f, up, 1.95f, 1.9f, 10, .04f);
                mk.Box(GlowM(new Color(1f, .8f, .5f), 1.2f), p + up * .55f + fwd * 1.74f, new Vector3(.7f, 1f, .06f), rot);
                halos.Add(p + up * .7f + fwd * 2.2f, 1.2f, new Color(1f, .8f, .5f), .5f);
            }
            solid.Box(col, p + up * h / 2f, new Vector3(w, h, l), rot);
        }

        // ---------------------------------------------------------------- the Food Court
        /// Six trucks in a horseshoe on trodden ground, hatches facing in, tables in front of each, and a tall mast
        /// in the middle with a string of lights out to every truck. Open toward the walkway.
        void FoodCourt(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var up = Vector3.up; var c = ctx.OnGround(FoodAt.x, FoodAt.y); var open = FaceTo(c, NearestWalk(c)); var sd = Vector3.Cross(up, open);
            StrawWay(ctx, mk, new[] { V2(c + open * 14f) });
            mk.Prism(troddenM, c - up * .3f, up, 14.5f, .36f, 28); noGrass.Add(new Vector3(c.x, 15f, c.z));
            var mastTop = c + up * 9f; mk.Prism(metal, c - up * .3f, up, .14f, 9.3f, 8); ArtistBits.PostCollider(ctx.Root, c, 9f, .2f);
            mk.Blob(GlowM(new Color(1f, .85f, .55f), 2.6f), mastTop + up * .3f, Vector3.one * .4f, prng, 0f); halos.Add(mastTop + up * .3f, 3f, new Color(1f, .85f, .55f), .8f);
            ArtistBits.PointLight(ctx.Root, c + up * 6f, new Color(1f, .82f, .55f), 26f, 1.5f);
            string[] foodTalk =
            {
                "Chips, then noodles, then chips again. That's the plan.", "The queue's part of it. I've made two friends and a rival.", "What do you want? No, don't look at the board. What do you WANT.",
                "I only came over for a water.", "They do a thing with cheese here that I think about all year.",
            };
            var n = 0;
            foreach (var ang in new[] { -100f, -60f, -20f, 20f, 60f, 100f })
            {
                var d = Quaternion.Euler(0, ang, 0) * -open; var p = G(c + d * 12.2f); var toC = FaceTo(p, c);
                FoodTruck(ctx, mk, solid, p, toC);
                Festoon(mk, mastTop, p + up * 3.4f, 1.2f);
                if (n % 2 == 0) { var q = G(p + toC * 2.6f + Vector3.Cross(up, toC) * .9f); Folk(q, -toC, Resident.Pose.Stand, new[] { foodTalk[n % foodTalk.Length], foodTalk[(n + 1) % foodTalk.Length] }); }
                n++;
            }
            for (var k = 0; k < 6; k++) { var d = Quaternion.Euler(0, k * 60f + 30f, 0) * open; BaleSeats(mk, solid, c + d * 2.3f, d, 1); }
            FlagSign(mk, c + open * 16.5f + sd * 4.5f, open, "FOOD COURT\nopen all night", Sunset);
            Shot(ctx, "the food court", c + open * 20f - sd * 5f + up * 4.5f, c + up * 2.5f);
        }

        // ---------------------------------------------------------------- the Soft Garden
        /// Every inflatable in one garden: in under a rainbow arch, up an avenue of giant flowers that grow taller as
        /// you go, to a ring of mushrooms round a smiling sun that glows, with a great rainbow standing behind it.
        void SoftGarden(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var up = Vector3.up; var c = ctx.OnGround(GardenAt.x, GardenAt.y); var e = FaceTo(c, center); var sd = Vector3.Cross(up, e);
            var gate = G(c + e * 36f);
            StrawWay(ctx, mk, new[] { V2(c + e * 44f) });
            var way = new List<Vector3>(); for (var d = 44f; d >= 7f; d -= 3f) way.Add(G(c + e * d));
            Strip(mk, way, troddenM, PathW, .05f, ctx); foreach (var p in way) Remember(p, 702);
            Rainbow(ctx, mk, solid, gate, sd, 6.5f, .3f);
            for (var i = 0; i < 6; i++)
                foreach (var s in new[] { -1f, 1f })
                { var p = G(c + e * (30.5f - i * 3.6f) + sd * s * (3.8f + i * .55f)); Flower(ctx, mk, p, 3f + i * 1.15f, Petals[(i + (s > 0 ? 2 : 0)) % Petals.Length]); noGrass.Add(new Vector3(p.x, 1f, p.z)); }
            // the ring of mushrooms, open toward the way in, the biggest at the back; little ones at their feet
            for (var k = 0; k < 9; k++)
            {
                var ang = 48f + k * 33f; var d = Quaternion.Euler(0, ang, 0) * e; var back = 1f - Mathf.Abs(ang - 180f) / 132f;
                var p = G(c + d * 11.5f); Mushroom(ctx, mk, p, .65f + .75f * back, true); noGrass.Add(new Vector3(p.x, 2f, p.z));
                for (var j = 0; j < 2; j++) { var q = G(p + Quaternion.Euler(0, ang + 70f + j * 150f, 0) * e * (2.2f + j * .6f)); Mushroom(ctx, mk, q, .2f + j * .08f, true); }
            }
            Sun(ctx, mk, solid, c, e, 1.45f);
            Rainbow(ctx, mk, solid, G(c - e * 15f), sd, 18f, .55f);
            // more flowers beyond the ring, in clumps of three, so the garden has a back
            for (var k = 0; k < 4; k++)
            {
                var d = Quaternion.Euler(0, 110f + k * 47f, 0) * e; var b = c + d * 24f;
                for (var j = 0; j < 3; j++) { var p = G(b + Quaternion.Euler(0, j * 120f + k * 20f, 0) * e * 2.4f); if (!ctx.IsLand(p.x, p.z, 4f)) continue; Flower(ctx, mk, p, 4.5f + j * 1.6f + k * .4f, Petals[(k + j) % Petals.Length]); noGrass.Add(new Vector3(p.x, 1f, p.z)); }
            }
            foreach (var s in new[] { -1f, 1f }) BaleSeats(mk, solid, c + e * 5.5f + sd * s * 5f, -e, 2);
            foreach (var s in new[] { -1f, 1f }) LightPole(ctx, mk, G(c + e * 18f + sd * s * 9f), Neon[s > 0 ? 0 : 1]);
            Folk(G(c + e * 8f + sd * 2f), -e, Resident.Pose.Stand, new[] { "It's smiling at me. It's been smiling at me for an hour. I think we're friends.", "Don't lean on the mushrooms. They lean back." });
            Folk(G(c + e * 24f - sd * 2.4f), e, Resident.Pose.Wave, new[] { "Through the rainbow, up the flowers, say hello to the sun.", "Everything in here is full of air. Me too, a bit." });
            FlagSign(mk, gate + e * 4f + sd * 6f, e, "THE SOFT GARDEN\nplease do not pop", Hot);
            noGrass.Add(new Vector3(c.x, 5f, c.z));
            Shot(ctx, "the soft garden", gate + e * 12f + up * 3.2f, c + up * 6f);
            Shot(ctx, "the sun in the soft garden", c + e * 21f - sd * 1.5f + up * 2.2f, c + up * 6f);
        }

        void Flower(LandContext ctx, MeshKit mk, Vector3 at, float h, Color petal)
        {
            var up = Vector3.up; var pm = WorldMaterials.Surface(petal, Surface.Painted);
            mk.Prism(WorldMaterials.Surface(new Color(.4f, .75f, .35f), Surface.Painted), at - up * .2f, up, .07f * h, h + .2f, 10);
            for (var k = 0; k < 8; k++) { var d = Quaternion.Euler(0, k * 45f, 0) * Vector3.forward; mk.Blob(pm, at + up * (h + .07f * h) + d * (.27f * h), new Vector3(.17f * h, .07f * h, .17f * h), ctx.Rng, 0f); }
            mk.Blob(GlowM(new Color(1f, .85f, .3f), .7f), at + up * (h + .09f * h), new Vector3(.2f * h, .1f * h, .2f * h), ctx.Rng, 0f);
            ArtistBits.PostCollider(ctx.Root, at, h, .09f * h + .1f);
        }

        void Mushroom(LandContext ctx, MeshKit mk, Vector3 at, float sc, bool collide)
        {
            var up = Vector3.up;
            mk.Prism(WorldMaterials.Surface(new Color(.95f, .92f, .85f), Surface.Painted), at - up * .2f, up, 1f * sc, 4f * sc + .2f, 10, .8f);
            mk.Blob(WorldMaterials.Surface(new Color(.9f, .25f, .3f), Surface.Painted), at + up * 4.6f * sc, new Vector3(3.6f, 1.8f, 3.6f) * sc, ctx.Rng, 0f);
            var spot = GlowM(Ink, .5f);
            for (var k = 0; k < 9; k++) { var d = Quaternion.Euler(0, k * 40f, 0) * Vector3.forward; mk.Blob(spot, at + up * (5.2f + (k % 3) * .3f) * sc + d * (1.6f + (k % 2) * .9f) * sc, new Vector3(.4f, .15f, .4f) * sc, ctx.Rng, 0f); }
            if (collide) ArtistBits.PostCollider(ctx.Root, at, 4f * sc, 1.1f * sc);
        }

        void Sun(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at, Vector3 face, float sc)
        {
            var up = Vector3.up; var sd = Vector3.Cross(up, face); var c = at + up * 4.5f * sc; var body = GlowM(new Color(1f, .8f, .2f), .8f);
            mk.Blob(body, c, Vector3.one * 2.6f * sc, ctx.Rng, 0f);
            for (var k = 0; k < 10; k++) { var d = Quaternion.AngleAxis(k * 36f, face) * sd; mk.Prism(GlowM(new Color(1f, .6f, .2f), .7f), c + d * 2.4f * sc, d, .5f * sc, 1.5f * sc, 6, .2f); }
            foreach (var s in new[] { -.8f, .8f }) mk.Blob(dark, c + face * 2.45f * sc + sd * s * sc + up * .5f * sc, new Vector3(.25f, .35f, .1f) * sc, ctx.Rng, 0f);
            for (var k = 0; k < 7; k++) { var a = Mathf.PI * (k + 1) / 8f; mk.Blob(dark, c + face * 2.4f * sc + sd * Mathf.Cos(a) * 1.1f * sc - up * (.4f + Mathf.Sin(a) * .5f) * sc, Vector3.one * .12f * sc, ctx.Rng, 0f); }
            solid.Box(dark, at + up * 3f * sc, new Vector3(4f, 6f, 4f) * sc, Quaternion.identity);
            halos.Add(c + face * 3f, 7f, new Color(1f, .8f, .3f), .5f); ArtistBits.PointLight(ctx.Root, c + face * 5f + up * 1f, new Color(1f, .8f, .4f), 30f, 1.6f);
        }

        /// A rainbow arch of six bands standing across 'across', R to its outer band, walkable under the middle.
        void Rainbow(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at, Vector3 across, float R, float tube)
        {
            var up = Vector3.up;
            at.y = Mathf.Min(ctx.Ground(at.x + across.x * R, at.z + across.z * R), ctx.Ground(at.x - across.x * R, at.z - across.z * R)) - .2f;
            Color[] bands = { new Color(.95f, .3f, .3f), new Color(1f, .65f, .2f), new Color(1f, .9f, .3f), new Color(.4f, .8f, .4f), new Color(.35f, .55f, 1f), new Color(.65f, .4f, .9f) };
            var n = Mathf.Max(14, Mathf.RoundToInt(R * 1.6f));
            for (var b = 0; b < bands.Length; b++)
                for (var k = 0; k < n; k++)
                {
                    float a0 = Mathf.PI * k / n, a1 = Mathf.PI * (k + 1) / n, r = R - b * tube * 1.85f;
                    var p0 = at + across * Mathf.Cos(a0) * r + up * Mathf.Sin(a0) * r; var p1 = at + across * Mathf.Cos(a1) * r + up * Mathf.Sin(a1) * r;
                    mk.Prism(WorldMaterials.Surface(bands[b], Surface.Painted), p0, (p1 - p0).normalized, tube, Vector3.Distance(p0, p1) + .1f, 8);
                }
            foreach (var s in new[] { -1f, 1f }) solid.Box(dark, at + across * s * (R - tube * 5.2f) + up * 1.6f, new Vector3(tube * 13f, 3.6f, tube * 2.7f), Quaternion.LookRotation(Vector3.Cross(up, across)));
        }

        // ---------------------------------------------------------------- the Synth Circle
        /// The hay-bale synths gathered into one place: five stations in an arc on trodden ground, all cabled to a
        /// patch bay standing in the middle, bales to sit on at the open side, a light tower each side.
        void SynthCircle(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var up = Vector3.up; var c = ctx.OnGround(SynthAt.x, SynthAt.y); var open = FaceTo(c, NearestWalk(c)); var sd = Vector3.Cross(up, open); var rot = Quaternion.LookRotation(open);
            StrawWay(ctx, mk, new[] { V2(c + open * 11f) });
            mk.Prism(troddenM, c - up * .3f, up, 11.5f, .36f, 24); noGrass.Add(new Vector3(c.x, 12f, c.z));
            // the patch bay: a dark cabinet with rows of lit sockets on both faces
            mk.Box(dark, c + up * 1.3f, new Vector3(3.2f, 2.3f, .5f), rot); solid.Box(dark, c + up * 1.3f, new Vector3(3.2f, 2.6f, .5f), rot);
            for (var r = 0; r < 4; r++) for (var k = 0; k < 9; k++) foreach (var s in new[] { -1f, 1f })
                mk.Blob(GlowM(Neon[(k + r * 2) % Neon.Length], 2.2f), c + up * (.55f + r * .5f) + sd * ((k - 4f) * .34f) + open * s * .27f, Vector3.one * .06f, prng, 0f);
            halos.Add(c + up * 1.4f + open * 1f, 2.4f, Electric, .5f); halos.Add(c + up * 1.4f - open * 1f, 2.4f, Hot, .5f);
            ArtistBits.PointLight(ctx.Root, c + up * 3.4f, new Color(.8f, .7f, 1f), 20f, 1.4f);
            string[] synthTalk =
            {
                "Turn that one. No, the other that one. There. Hear it? That's you.", "Nobody's in charge. It's been one song since Thursday.", "I don't know what the red cable does. I know not to pull it.",
            };
            var n = 0;
            foreach (var ang in new[] { 104f, 142f, 180f, 218f, 256f })
            {
                var d = Quaternion.Euler(0, ang, 0) * open; var p = G(c + d * 8.2f); var toC = FaceTo(p, c);
                HayBales(ctx, mk, solid, p, toC);
                // a cable from the cabinet's top, sagging to the station
                Vector3 a = c + up * 2.45f + sd * ((n - 2f) * .6f), b = p + up * 1f; var prev = a; var cm = GlowM(Neon[n % Neon.Length], 1.4f);
                for (var j = 1; j <= 10; j++) { var t = j / 10f; var q = Vector3.Lerp(a, b, t) - up * Mathf.Sin(t * Mathf.PI) * 1.1f; soft.Box(cm, (prev + q) / 2f, new Vector3(.04f, .04f, Vector3.Distance(prev, q) + .01f), Quaternion.LookRotation(q - prev)); prev = q; }
                if (n == 1 || n == 3) { var w = G(p + toC * 1.3f); Folk(w, -toC, Resident.Pose.Work, new[] { synthTalk[n % synthTalk.Length], synthTalk[(n + 1) % synthTalk.Length] }).workRate = 1.2f; }
                n++;
            }
            foreach (var s in new[] { -1f, 1f }) BaleSeats(mk, solid, c + open * 7.5f + sd * s * 4.4f, -open, 2);
            foreach (var s in new[] { -1f, 1f }) { var q = G(c - open * 13.5f + sd * s * 8f); LightTower(ctx, mk, solid, q); noGrass.Add(new Vector3(q.x, 1.5f, q.z)); }
            FlagSign(mk, c + open * 13f + sd * 4.6f, open, "SYNTH CIRCLE\nplay anything", Electric);
            Shot(ctx, "the synth circle", c + open * 15f - sd * 4f + up * 3.4f, c + up * 1.4f);
        }

        // ---------------------------------------------------------------- where the crowds stand
        /// Light towers either side of the main stage's crowd, and glowsticks dropped where people dance: in front
        /// of the main stage and round the Silent Disco, nowhere else.
        void StageCrowd(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            var up = Vector3.up;
            foreach (var st in ctx.Artists)
            {
                if (st.name != "Santigold" || !facing.TryGetValue(st.name, out var f)) continue;
                var a0 = new Vector3(st.x, 0, st.z); var sd = Vector3.Cross(up, f);
                foreach (var s in new[] { -1f, 1f }) { var p = G(a0 + f * (Foot(st) + 9f) + sd * s * 19f); if (!NearPath(p.x, p.z, 3f) && ctx.IsLand(p.x, p.z, 6f)) { LightTower(ctx, mk, solid, p); noGrass.Add(new Vector3(p.x, 1.5f, p.z)); } }
                for (var k = 0; k < 8; k++) { var p = a0 + f * (Foot(st) + 4f + (k % 4) * 5f) + sd * ((k * 7 % 5 - 2) * 4.5f); if (!NearPath(p.x, p.z, 2f)) Glowsticks(ctx, mk, G(p)); }
            }
            for (var k = 0; k < 5; k++) { var d = Quaternion.Euler(0, k * 72f + 20f, 0) * Vector3.forward; var p = new Vector3(DiscoAt.x, 0, DiscoAt.y) + d * 16.5f; if (!NearPath(p.x, p.z, 2f) && ctx.IsLand(p.x, p.z, 4f)) Glowsticks(ctx, mk, G(p)); }
        }

        /// How much the ground falls across a round of radius r round 'at'.
        static float Fall(LandContext ctx, Vector3 at, float r)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (var k = 0; k < 8; k++) { var h = ctx.Ground(at.x + Mathf.Cos(k * Mathf.PI / 4f) * r, at.z + Mathf.Sin(k * Mathf.PI / 4f) * r); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
            return hi - lo;
        }

        bool NearWalk(float x, float z, float within)
        {
            foreach (var (p, _) in walkPoints) { float dx = p.x - x, dz = p.z - z; if (dx * dx + dz * dz < within * within) return true; }
            return false;
        }

        // ---------------------------------------------------------------- the Ferris wheel
        void FerrisWheel(LandContext ctx, MeshKit mk, MeshKit solid)
        {
            Vector3 best = default; var bestH = float.MinValue;
            for (var t = 0; t < 400; t++)
            {
                float x = ctx.Range(ctx.MinX, ctx.MaxX), z = ctx.Range(ctx.MinZ, ctx.MaxZ);
                if (!Open(ctx, x, z, 16f)) continue;
                var d = Vector2.Distance(new Vector2(x, z), new Vector2(center.x, center.z));
                if (d < 90f || d > 320f) continue;
                var h = ctx.Ground(x, z) - d * .02f;
                if (h > bestH) { bestH = h; best = ctx.OnGround(x, z); }
            }
            if (bestH == float.MinValue) return;
            var face = new Vector3(center.x - best.x, 0, center.z - best.z).normalized; var side = Vector3.Cross(Vector3.up, face); var up = Vector3.up;
            const float R = 14f;
            var hub = best + up * (R + 2.5f);
            foreach (var s in new[] { -1f, 1f })
                foreach (var f in new[] { -1f, 1f })
                {
                    var foot = best + side * f * 7f + face * s * 1.6f; foot.y = ctx.Ground(foot.x, foot.z) - .3f;
                    var d = hub + face * s * 1.6f - foot;
                    mk.Box(metal, (foot + hub + face * s * 1.6f) / 2f, new Vector3(.4f, .4f, d.magnitude), Quaternion.LookRotation(d));
                    ArtistBits.PostCollider(ctx.Root, foot, 3f, .4f);
                }
            mk.Box(dark, best + up * .6f, new Vector3(5f, 1.2f, 3f), Quaternion.LookRotation(face));
            solid.Box(dark, best + up * .6f, new Vector3(5f, 1.2f, 3f), Quaternion.LookRotation(face));
            // the wheel itself turns (ElectricLife): rims, spokes, light bulbs, and gondolas that hang level
            var wheel = new GameObject("Ferris wheel").transform; wheel.SetParent(ctx.Root, false);
            wheel.SetPositionAndRotation(hub, Quaternion.LookRotation(face));
            var wk = new MeshKit(); var white = WorldMaterials.Solid(new Color(.95f, .94f, .9f));
            const int n = 32;
            var bulbs = new Material(GlowM(new Color(1f, .8f, .5f), 2.4f)) { name = "Wheel bulbs" };
            for (var k = 0; k < n; k++)
            {
                float a0 = k * Mathf.PI * 2f / n, a1 = (k + 1) * Mathf.PI * 2f / n;
                foreach (var zf in new[] { -.8f, .8f })
                {
                    var p0 = new Vector3(Mathf.Cos(a0) * R, Mathf.Sin(a0) * R, zf); var p1 = new Vector3(Mathf.Cos(a1) * R, Mathf.Sin(a1) * R, zf);
                    wk.Box(white, (p0 + p1) / 2f, new Vector3(.25f, .25f, Vector3.Distance(p0, p1) + .05f), Quaternion.LookRotation(p1 - p0));
                    wk.Blob(bulbs, p0 * 1.02f, Vector3.one * .14f, ctx.Rng, 0f);
                }
                if (k % 2 == 0)
                {
                    var rim = new Vector3(Mathf.Cos(a0) * R, Mathf.Sin(a0) * R, 0);
                    wk.Box(white, rim / 2f, new Vector3(.15f, .15f, R), Quaternion.LookRotation(rim));
                }
            }
            wk.Prism(dark, new Vector3(0, 0, -1.6f), Vector3.forward, .8f, 3.2f, 10);
            wk.Build("Wheel", wheel, false);
            var gondolas = new List<Transform>();
            for (var k = 0; k < 12; k++)
            {
                var g = new GameObject("Gondola").transform; g.SetParent(wheel, false);
                var a = k * Mathf.PI * 2f / 12f; g.localPosition = new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0);
                var gk = new MeshKit(); var col = WorldMaterials.Surface(Bunting[k % Bunting.Length], Surface.Painted);
                gk.Box(col, new Vector3(0, -1.4f, 0), new Vector3(1.6f, 1.4f, 1.4f), Quaternion.identity);
                gk.Box(white, new Vector3(0, -.5f, 0), new Vector3(1.8f, .15f, 1.6f), Quaternion.identity);
                gk.Box(metal, new Vector3(0, -.25f, 0), new Vector3(.08f, .5f, .08f), Quaternion.identity);
                gk.Build("Car", g, false);
                gondolas.Add(g);
            }
            life.ferris = wheel; life.gondolas = gondolas; life.wheelBulbs = bulbs;
            halos.Add(hub + face * 3f, 8f, new Color(1f, .78f, .5f), .6f);
            ArtistBits.PointLight(ctx.Root, hub + face * 4f, new Color(1f, .78f, .5f), 30f, 1.4f);
            noGrass.Add(new Vector3(best.x, 12f, best.z));
        }

        void FoodTruck(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at, Vector3 face)
        {
            var up = Vector3.up; var rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, face)); var side = face;
            var col = WorldMaterials.Surface(Bunting[ctx.Rng.Next(Bunting.Length)], Surface.Painted);
            // level at the lowest ground under its wheels, so none hangs in the air
            foreach (var w in new[] { new Vector3(-1.25f, 0, -1.7f), new Vector3(1.25f, 0, -1.7f), new Vector3(-1.25f, 0, 1.7f), new Vector3(1.25f, 0, 1.7f) }) { var q = at + rot * w; at.y = Mathf.Min(at.y, ctx.Ground(q.x, q.z)); }
            mk.Box(col, at + up * 1.7f, new Vector3(2.4f, 2.6f, 5.5f), rot);
            mk.Box(WorldMaterials.Solid(Ink), at + up * 3.1f, new Vector3(2.5f, .2f, 5.6f), rot);
            foreach (var z in new[] { -1.7f, 1.7f }) mk.Prism(dark, at + rot * new Vector3(-1.25f, .45f, z), rot * Vector3.right, .45f, 2.5f, 10);
            var hatch = at + up * 1.9f + side * 1.22f;
            var lit = GlowM(new Color(1f, .78f, .45f), 1.1f);                       // warm, not blown out to white
            mk.Box(lit, hatch, new Vector3(.05f, 1f, 3f), Quaternion.LookRotation(side) * Quaternion.Euler(0, 90f, 0));
            mk.Box(col, hatch + up * .75f + side * .5f, new Vector3(1f, .06f, 3.2f), Quaternion.LookRotation(side) * Quaternion.Euler(0, 90f, 0) * Quaternion.Euler(0, 0, -20f));
            halos.Add(hatch + side * 1.4f, 2f, new Color(1f, .85f, .55f), .8f);
            ArtistBits.PointLight(ctx.Root, hatch + side * 1.5f, new Color(1f, .85f, .55f), 9f, 1.2f);
            solid.Box(col, at + up * 1.7f, new Vector3(2.4f, 3f, 5.5f), rot);
            // a couple of picnic tables in front
            for (var k = 0; k < 2; k++)
            {
                var t = at + side * 4f + Vector3.Cross(Vector3.up, side) * (k * 3f - 1.5f); t = ctx.OnGround(t.x, t.z);
                var tr = Quaternion.LookRotation(side); var along = Vector3.Cross(Vector3.up, side);
                mk.Box(wood, t + up * .75f, new Vector3(.8f, .06f, 1.8f), tr);
                foreach (var s in new[] { -.65f, .65f }) mk.Box(wood, t + up * .45f + along * s, new Vector3(.3f, .05f, 1.8f), tr);
                // A-frame legs at both ends, from the ground up through the seats to the top
                foreach (var e in new[] { -.75f, .75f })
                    foreach (var s in new[] { -1f, 1f })
                    {
                        var foot = t + side * e + along * s * .75f; var top = t + side * e + up * .72f + along * s * .15f;
                        mk.Box(wood, (foot + top) / 2f, new Vector3(.08f, Vector3.Distance(foot, top), .08f), Quaternion.FromToRotation(Vector3.up, (top - foot).normalized));
                    }
                solid.Box(wood, t + up * .4f, new Vector3(1.8f, .8f, 1.8f), Quaternion.LookRotation(side));
            }
        }

        void HayBales(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at, Vector3 face)
        {
            var up = Vector3.up; var rot = Quaternion.LookRotation(face); var side = Vector3.Cross(Vector3.up, face);
            // each bale on its own ground, sunk a little so no corner hangs; the top bale, synths and lamp follow them
            var bl = new Vector3[3];
            for (var k = 0; k < 3; k++)
            {
                var p = at + side * ((k - 1) * 1.6f); p = ctx.OnGround(p.x, p.z) - up * Mathf.Min(.35f, Fall(ctx, p, .8f) * .6f); bl[k] = p;
                mk.Box(straw, p + up * .45f, new Vector3(1.5f, .9f, .9f), rot * Quaternion.Euler(0, ctx.Range(-4f, 4f), 0));
                solid.Box(straw, p + up * .45f, new Vector3(1.5f, .9f, .9f), rot);
            }
            at = bl[1];
            mk.Box(straw, at + up * 1.35f, new Vector3(1.5f, .9f, .9f), rot * Quaternion.Euler(0, 8f, 0)); solid.Box(straw, at + up * 1.35f, new Vector3(1.5f, .9f, .9f), rot * Quaternion.Euler(0, 8f, 0));   // the bale on top
            // synths on top, glowing keys, a lamp and a cable snaking off
            foreach (var s in new[] { -1.6f, 1.6f })
            {
                var syn = (s < 0 ? bl[0] : bl[2]) + up * .95f;
                mk.Box(dark, syn, new Vector3(1.2f, .12f, .45f), rot);
                for (var key = 0; key < 7; key++) mk.Box(GlowM(Neon[(key + (s > 0 ? 2 : 0)) % Neon.Length], 2.2f), syn + up * .07f + side * ((key - 3f) * .15f) + face * .08f, new Vector3(.1f, .02f, .18f), rot);
            }
            var lamp = at + up * 1.85f;
            mk.Prism(GlowM(new Color(1f, .8f, .5f), 2.4f), lamp, up, .18f, .4f, 8);
            halos.Add(lamp + up * .2f, 1.6f, new Color(1f, .8f, .5f), .8f);
        }

        void LightTower(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at)
        {
            var up = Vector3.up; const float H = 10f;
            // the deck sits at the highest leg's ground; every leg reaches down to its own ground
            var hiG = at.y; foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }) hiG = Mathf.Max(hiG, ctx.Ground(at.x + x * .7f, at.z + z * .7f));
            at.y = hiG;
            foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }) { var lg = ctx.Ground(at.x + x * .7f, at.z + z * .7f) - .2f; mk.Box(metal, new Vector3(at.x + x * .7f, (lg + at.y + H) / 2f, at.z + z * .7f), new Vector3(.12f, at.y + H - lg, .12f), Quaternion.identity); }
            for (var y = 1.5f; y < H; y += 2f) mk.Box(metal, at + up * y, new Vector3(1.5f, .08f, 1.5f), Quaternion.identity);
            solid.Box(metal, at + up * H / 2f, new Vector3(1.6f, H, 1.6f), Quaternion.identity);
            var col = Neon[ctx.Rng.Next(Neon.Length)];
            for (var k = 0; k < 4; k++)
            {
                var d = Quaternion.Euler(0, k * 90f, 0) * Vector3.forward;
                mk.Prism(GlowM(col, 3f), at + up * (H + .3f) + d * .5f, (d - up * .4f).normalized, .25f, .35f, 8);
            }
            halos.Add(at + up * (H + .3f), 3f, col, .9f);
            life.towerLights.Add(ArtistBits.PointLight(ctx.Root, at + up * (H - 1f), col, 20f, 1.4f));
            life.towers.Add(at + up * (H + .5f));
        }

        void Loos(LandContext ctx, MeshKit mk, MeshKit solid, Vector3 at, Vector3 face)
        {
            var up = Vector3.up; var rot = Quaternion.LookRotation(face); var side = Vector3.Cross(Vector3.up, face);
            for (var k = 0; k < 5; k++)
            {
                var p = at + side * ((k - 2f) * 1.35f); p = ctx.OnGround(p.x, p.z);
                var col = WorldMaterials.Surface(k % 2 == 0 ? new Color(.3f, .55f, .85f) : new Color(.35f, .7f, .45f), Surface.Painted);
                mk.Box(col, p + up * 1.15f, new Vector3(1.2f, 2.3f, 1.2f), rot);
                mk.Box(WorldMaterials.Solid(Ink), p + up * 2.35f, new Vector3(1.25f, .12f, 1.25f), rot);
                mk.Box(WorldMaterials.Surface(k == 2 ? new Color(.85f, .3f, .3f) : new Color(.4f, .8f, .4f), Surface.Painted), p + up * 1.5f + face * .61f + side * .35f, new Vector3(.18f, .08f, .02f), rot);
            }
            solid.Box(dark, at + up * 1.15f, new Vector3(6.8f, 2.3f, 1.2f), rot);
        }

        void Glowsticks(LandContext ctx, MeshKit mk, Vector3 at)
        {
            for (var k = 0; k < 9; k++)
            {
                var p = ctx.OnGround(at.x + ctx.Range(-4f, 4f), at.z + ctx.Range(-4f, 4f)) + Vector3.up * .03f;
                var col = Neon[ctx.Rng.Next(Neon.Length)];
                mk.Box(GlowM(col, 3f), p, new Vector3(.04f, .04f, .25f), Quaternion.Euler(0, ctx.Range(0, 360f), 0));
                if (k % 3 == 0) halos.Add(p + Vector3.up * .1f, .5f, col, .8f);
            }
        }
    }
}