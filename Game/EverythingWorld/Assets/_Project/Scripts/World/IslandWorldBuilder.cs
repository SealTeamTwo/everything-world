using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EverythingWorld.World
{
    /// Builds the island world when the scene starts, from the data exported by build/islandmap.py:
    /// low-poly terrain (flat-shaded, coloured per island from its look brief), bridges, causeways,
    /// fast-travel towers, island name signs and the sea. Nothing is hand-placed, so a new export
    /// just needs Play again.
    [DefaultExecutionOrder(-100)]
    public class IslandWorldBuilder : MonoBehaviour
    {
        [Header("Data from build/islandmap.py")]
        public TextAsset layoutJson;   // world_layout.json
        public TextAsset heightBytes;  // world_height.bytes
        public TextAsset islandBytes;  // world_island.bytes

        [Tooltip("Grid cells per terrain chunk (each cell is 5 m).")]
        public int chunkCells = 64;
        public bool islandNameSigns = true;

        [Header("Look")]
        [Tooltip("Album covers for artist plaques: Assets/_Project/Art/CoverAtlas.jpg")]
        public Texture2D coverAtlas;
        [Tooltip("Use the Toon Shaders Pro shader for built scenery, if it's imported.")]
        public bool toonShading = true;
        [Tooltip("Blend the ground colours where two lands meet, over this many metres on each side, with a ragged edge, so one land doesn't stop against the next in a hard straight line. 0 = hard borders.")]
        public float borderBlend = 40f;
        [Tooltip("A faint, slightly pixelly grain on built scenery and the ground (Valheim-like), so big flat surfaces don't look like plastic. Off to compare.")]
        public bool surfaceGrain = true;
        [Tooltip("Lands that mark what things are made of (stone, wood, bark, cloth, metal, paint, glass, leaves) draw each kind with one shared material that has its own finish and fine texture, the colour carried in the mesh. Off: one plain material per colour, as before.")]
        public bool surfaceKinds = true;
        [Tooltip("Shimmering curtains where lands meet, at bridge ends and round artist-radio areas.")]
        public bool zoneFields = true;
        [Tooltip("Frames per second to aim for. Without a cap the editor runs the GPU flat out (loud fans).")]
        public int targetFrameRate = 60;
        [Tooltip("In the editor, check each hand-built land after it's built (missing colliders, crowded or misplaced artists, empty stretches, light) and write a report and a picture to Logs/LandAudit/. Slow (it about doubles the start-up), so it's off for normal play; the photo tour always runs it.")]
        public bool auditLands = false;
        [Tooltip("Build a land's scenery only when you come within this many metres of where you arrive in it, nearest first, one land a frame (a short pause as each one appears). 0 builds every land at the start, which takes a minute or two.")]
        public float buildDistance = 1200f;
        [Tooltip("Build every land while a loading screen shows at the start (about half a minute to a minute), so there are no pauses later as you travel. Off: lands are built as you come within buildDistance of them.")]
        public bool loadAllAtStart = true;
        [Tooltip("Off: every land is built behind the loading screen at the start, so nothing pauses later. On, in the editor only (a built game loads every land first). With Load All At Start: the loading screen builds only the lands within Build Distance of you; the rest are built afterwards in the background, a piece at a time (a land's scenery, each artist area, its finish), nearest first, using about Background Share of the time so play stays smooth.")]
        public bool buildWhilePlaying = false;   // (off since 2026-11-17: the pauses while lands built during play were worse than a longer loading screen)
        /// Background loading is for testing in the editor; a built game builds every land behind the loading screen.
        bool Background => buildWhilePlaying && Application.isEditor;
        [Range(.05f, 1f)] public float backgroundShare = .3f;
        [Tooltip("Hide grass, small props, glows and lights on built lands when they're far away (LandCuller). Turn off to compare.")]
        public bool cullByDistance = true;

        public static IslandWorldBuilder Instance { get; private set; }
        public IslandWorldData Data { get; private set; }
        public List<Transform> Towers { get; } = new List<Transform>();

        LandKit[] kits;
        readonly HashSet<int> dressed = new HashSet<int>();
        readonly List<int> pending = new List<int>();   // lands with a kit, not built yet
        Transform landsRoot; LandCuller culler; Transform player;

        /// True for lands built in full (with a kit). Artist stations and rings only exist there for now,
        /// so you don't hit an invisible circle in an empty field that changes the music.
        public bool IsDressed(int sceneId) => dressed.Contains(sceneId);

        /// Set by the photo tour's quick mode (take_shots.py --quick): build only these lands (names without "The ")
        /// and skip the land audit, so a quick look at one place takes about a minute instead of six. The other
        /// lands stay bare ground, so far views are not to be trusted in a quick photo.
        public static HashSet<string> QuickLands;
        /// Set by the photo tour: build every land at the start (the tour needs them all) and, unless it's a quick tour, audit them.
        public static bool BuildEverything, ForceAudit;
        /// Set by the photo tour: audit only these lands (names without "The "); null audits every land built.
        public static HashSet<string> AuditOnly;
        /// True while the loading screen is up (every land being built at the start).
        public bool Loading { get; private set; }
        /// How far the start-up building has got: lands built, lands to build, and the one being built.
        public (int done, int total, string name) LoadProgress => (loadDone, loadTotal, loadName);
        /// Set by the title screen: build only the hub at first (so the menu runs smoothly over it), and the rest
        /// once you press Enter the World (BeginLoading).
        public static bool DeferLoading;

        /// Builds every remaining land behind the loading screen, holding the player still until it's done
        /// (or, with loadAllAtStart off, lets lands build as you come near them).
        public void BeginLoading(EverythingWorld.Player.SimplePlayerController who)
        {
            DeferLoading = false;
            if (!loadAllAtStart || pending.Count == 0) { if (who != null) who.enabled = true; return; }
            Loading = true; loadTotal = LoadScreenCount(); loadDone = 0; loadStarted = Time.realtimeSinceStartup;
            heldPlayer = who; if (heldPlayer != null) heldPlayer.enabled = false;
        }
        /// How many lands the loading screen builds: all of them, or with background loading only those near you.
        int LoadScreenCount()
        {
            if (!Background) return pending.Count;
            var at = player != null ? player.position : new Vector3(Data.layout.spawnX, 0f, Data.layout.spawnZ); var n = 0;
            foreach (var i in pending) if (Distance(i, at) <= buildDistance) n++;
            return Mathf.Max(1, n);
        }
        int loadTotal, loadDone; string loadName; float loadStarted;
        EverythingWorld.Player.SimplePlayerController heldPlayer;

        /// True once every land with a kit has been built.
        public bool AllBuilt => pending.Count == 0 && building < 0;
        static bool Wanted(string land) => QuickLands == null || QuickLands.Contains(land.StartsWith("The ") ? land.Substring(4) : land);

        // shared terrain colours
        static readonly Color Seabed = new Color32(126, 136, 104, 255);
        static readonly Color Sand = new Color32(222, 205, 160, 255);
        static readonly Color Rock = new Color32(138, 126, 112, 255);
        static readonly Color Peak = new Color32(214, 210, 200, 255);

        void Awake()
        {
            Instance = this;
            WorldMaterials.UseToon = toonShading; WorldMaterials.UseGrain = surfaceGrain; WorldMaterials.UseSurfaces = surfaceKinds;
            IndoorSpaces.Clear();
            SurpriseSpots.Clear();
            if (GetComponent<SurpriseDirector>() == null) gameObject.AddComponent<SurpriseDirector>();
            Data = IslandWorldData.Load(layoutJson, heightBytes, islandBytes);
            kits = new LandKit[Data.layout.islands.Length];
            for (var i = 0; i < kits.Length; i++)
            {
                kits[i] = Wanted(Data.layout.islands[i].name) ? LandKit.For(Data.layout.islands[i].name) : null;
                if (kits[i] != null) dressed.Add(Data.layout.islands[i].sceneId);
            }
            for (var i = 0; i < kits.Length; i++)
                if (kits[i] != null)
                    try { kits[i].ShapeGround(Data, i); } catch (System.Exception e) { Debug.LogException(e); }
            var t0 = Time.realtimeSinceStartup;
            BorderMap();
            BuildTerrain();
            BuildSea();
            BuildBridges();
            BuildTowers();
            if (islandNameSigns) BuildSigns();
            DressLands();
            if (zoneFields) ZoneFields.Build(Data, transform, IslandColors(), IsDressed);
            Application.targetFrameRate = targetFrameRate; // the editor otherwise renders as fast as the GPU can
            Debug.Log($"Island world built in {(Time.realtimeSinceStartup - t0) * 1000:0} ms: " +
                      $"{Data.layout.islands.Length} islands, {Data.layout.bridges.Length} crossings, {Data.layout.towers.Length} towers");
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        static Material Mat(Color c, float smooth = .08f) => WorldMaterials.Solid(c, smooth);

        static Color Rgb(int[] c) => c != null && c.Length == 3 ? new Color32((byte)c[0], (byte)c[1], (byte)c[2], 255) : Color.grey;

        // ---------- terrain ----------
        void BuildTerrain()
        {
            var root = new GameObject("Terrain").transform;
            root.SetParent(transform, false);
            int cells = chunkCells;
            for (var r0 = 0; r0 < Data.Nz - 1; r0 += cells)
            for (var c0 = 0; c0 < Data.Nx - 1; c0 += cells)
                BuildChunk(root, c0, r0, Mathf.Min(cells, Data.Nx - 1 - c0), Mathf.Min(cells, Data.Nz - 1 - r0));
        }

        void BuildChunk(Transform root, int c0, int r0, int w, int h)
        {
            var verts = new List<Vector3>();
            var byMaterial = new Dictionary<Material, List<int>>();
            // with surface kinds on, the ground is one material and each triangle's colour goes into the mesh
            groundMat = WorldMaterials.KindShared(Surface.Ground); var cols = groundMat != null ? new List<Color>() : null;
            var corner = new Vector3[4];
            var uv = new List<Vector2>();
            if (cols != null && RichGround(0)) ChunkColours(c0, r0, w, h);
            for (var r = r0; r < r0 + h; r++)
            for (var c = c0; c < c0 + w; c++)
            {
                corner[0] = Data.VertexPosition(c, r); corner[1] = Data.VertexPosition(c + 1, r);
                corner[2] = Data.VertexPosition(c + 1, r + 1); corner[3] = Data.VertexPosition(c, r + 1);
                var top = Mathf.Max(Mathf.Max(corner[0].y, corner[1].y), Mathf.Max(corner[2].y, corner[3].y));
                // open sea: not drawn. The seabed is drawn down to where the water has reached its deepest colour
                // (Water.shader's depth range, 7 m), or the sea shows a square-stepped edge where the seabed stops
                if (top < -8.5f) continue;

                var island = CellIsland(c, r);
                // alternate the diagonal so the facets don't line up
                if (((c + r) & 1) == 0)
                {
                    AddTri(verts, cols, byMaterial, corner[0], corner[1], corner[2], island, c, r);
                    AddTri(verts, cols, byMaterial, corner[0], corner[2], corner[3], island, c, r);
                }
                else
                {
                    AddTri(verts, cols, byMaterial, corner[0], corner[1], corner[3], island, c, r);
                    AddTri(verts, cols, byMaterial, corner[1], corner[2], corner[3], island, c, r);
                }
            }
            if (verts.Count == 0) return;

            var mesh = new Mesh { name = $"Terrain {c0},{r0}", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            foreach (var v in verts) uv.Add(MeshKit.GrainUV(v, Vector3.up));
            mesh.SetUVs(0, uv);
            if (cols != null) mesh.SetColors(cols);
            mesh.subMeshCount = byMaterial.Count;
            var mats = new Material[byMaterial.Count];
            var i = 0;
            foreach (var kv in byMaterial) { mesh.SetTriangles(kv.Value, i); mats[i++] = kv.Key; }
            mesh.RecalculateNormals(); // every triangle has its own vertices, so this gives flat, faceted shading
            foreach (var m in mats) if (RichSurfaces.IsRich(m)) { mesh.RecalculateTangents(); break; }   // rich ground's relief needs them
            mesh.RecalculateBounds();

            var go = new GameObject(mesh.name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterials = mats;
            // The ground receives shadows (trees, buildings) but doesn't cast them: with a low sun, every
            // facet of the low-poly hills would shade the ones behind it, giving a jagged dark patch round
            // the player that ends where Unity stops drawing detailed shadows.
            rend.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
        }

        // ---------- where two lands meet ----------
        byte[] borderOther; float[] borderDist;
        /// For every ground point near a border with another land: which land is across it and how many grid
        /// steps away (a spreading search from the border points, a few steps deep).
        void BorderMap()
        {
            borderOther = null; if (borderBlend <= 0f) return;
            int nx = Data.Nx, nz = Data.Nz, n = nx * nz; var reach = borderBlend / Data.Step;
            borderOther = new byte[n]; borderDist = new float[n];
            for (var i = 0; i < n; i++) { borderOther[i] = 255; borderDist[i] = float.MaxValue; }
            var queue = new Queue<int>();
            for (var r = 0; r < nz; r++)
            for (var c = 0; c < nx; c++)
            {
                var a = Data.IslandIndexAtVertex(c, r); if (a == 255) continue;
                foreach (var (dc, dr) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int cc = c + dc, rr = r + dr; if (cc < 0 || rr < 0 || cc >= nx || rr >= nz) continue;
                    var b = Data.IslandIndexAtVertex(cc, rr);
                    if (b == 255 || b == a) continue;
                    var k = r * nx + c; borderOther[k] = b; borderDist[k] = .5f; queue.Enqueue(k); break;
                }
            }
            while (queue.Count > 0)
            {
                var k = queue.Dequeue(); int c = k % nx, r = k / nx; var a = Data.IslandIndexAtVertex(c, r);
                if (borderDist[k] + 1f > reach) continue;
                foreach (var (dc, dr) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int cc = c + dc, rr = r + dr; if (cc < 0 || rr < 0 || cc >= nx || rr >= nz) continue;
                    var kk = rr * nx + cc;
                    if (Data.IslandIndexAtVertex(cc, rr) != a || borderDist[kk] <= borderDist[k] + 1f) continue;
                    borderDist[kk] = borderDist[k] + 1f; borderOther[kk] = borderOther[k]; queue.Enqueue(kk);
                }
            }
        }

        int CellIsland(int c, int r)
        {
            for (var k = 0; k < 4; k++)
            {
                var id = Data.IslandIndexAtVertex(c + (k & 1), r + (k >> 1));
                if (id != 255) return id;
            }
            return -1;
        }

        Material groundMat;

        void AddTri(List<Vector3> verts, List<Color> cols, Dictionary<Material, List<int>> byMaterial, Vector3 a, Vector3 b, Vector3 c, int island, int col, int row)
        {
            // clockwise seen from above, so the faces point up
            var n = Vector3.Cross(b - a, c - a);
            if (n.y < 0) { var t = b; b = c; c = t; }
            var avg = (a.y + b.y + c.y) / 3f;
            var slope = Mathf.Max(Mathf.Max(a.y, b.y), c.y) - Mathf.Min(Mathf.Min(a.y, b.y), c.y);
            Material mat;
            if (cols != null)
            {
                // one material: the colour (no longer rounded to a few shades) goes into the triangle's corners
                var tc = TerrainColor(avg, slope, island, col, row); var lin = tc.linear; mat = groundMat;
                if (RichGround(island))
                {
                    // rich ground: grass, earth, sand, rock or snow, with relief; and each corner its own colour, blended
                    // from the ground round it, so one kind of ground shades into the next instead of in triangles
                    Color ca = SoftColor(a), cb = SoftColor(b), cc = SoftColor(c);
                    mat = RichSurfaces.Ground(RichSurfaces.GroundOf((ca + cb + cc) / 3f, slope), groundMat);
                    cols.Add(ca.linear); cols.Add(cb.linear); cols.Add(cc.linear);
                }
                else { cols.Add(lin); cols.Add(lin); cols.Add(lin); }
            }
            else mat = Mat(Quantise(TerrainColor(avg, slope, island, col, row)));
            if (!byMaterial.TryGetValue(mat, out var list)) byMaterial[mat] = list = new List<int>();
            list.Add(verts.Count); verts.Add(a);
            list.Add(verts.Count); verts.Add(b);
            list.Add(verts.Count); verts.Add(c);
        }

        /// The ground's colour at a grid corner, softened: the colours of the corner and the corners round it (each with
        /// its own land, height and steepness) blended, the corner itself counting most. One colour per corner whatever
        /// land the triangles round it belong to, so the ground shades smoothly within a land and from one land into
        /// the next. Remembered per corner while a terrain chunk is built.
        Color[] softArr, baseArr; int arrC0, arrR0, arrW;
        void ChunkColours(int c0, int r0, int w, int h)
        {
            arrC0 = c0 - 3; arrR0 = r0 - 3; arrW = w + 7; var n = arrW * (h + 7);
            if (softArr == null || softArr.Length < n) { softArr = new Color[n]; baseArr = new Color[n]; }
            for (var k = 0; k < n; k++) { softArr[k].a = -1f; baseArr[k].a = -1f; }
        }
        float H(int c, int r) => Data.VertexHeight(Mathf.Clamp(c, 0, Data.Nx - 1), Mathf.Clamp(r, 0, Data.Nz - 1));
        Color BaseColor(int c, int r)
        {
            var k = (r - arrR0) * arrW + (c - arrC0);
            if (baseArr[k].a >= 0f) return baseArr[k];
            var h = H(c, r);
            var sl = Mathf.Max(Mathf.Max(Mathf.Abs(H(c + 1, r) - h), Mathf.Abs(H(c - 1, r) - h)), Mathf.Max(Mathf.Abs(H(c, r + 1) - h), Mathf.Abs(H(c, r - 1) - h))) * 1.2f;
            var id = Data.IslandIndexAtVertex(Mathf.Clamp(c, 0, Data.Nx - 1), Mathf.Clamp(r, 0, Data.Nz - 1));
            var col = SmoothTerrainColor(h, sl, id == 255 ? -1 : id, c, r); col.a = 1f;
            return baseArr[k] = col;
        }
        Color SoftColor(Vector3 p)
        {
            int c0 = Mathf.RoundToInt(p.x / Data.Step), r0 = Mathf.RoundToInt((Data.layout.depth - p.z) / Data.Step);
            var k = (r0 - arrR0) * arrW + (c0 - arrC0);
            if (softArr[k].a >= 0f) return softArr[k];
            var sum = Color.clear; var wsum = 0f;
            for (var dr = -2; dr <= 2; dr++)
            for (var dc = -2; dc <= 2; dc++)
            {
                var d2 = dc * dc + dr * dr; if (d2 > 5) continue;
                var w = d2 == 0 ? 6f : d2 == 1 ? 4f : d2 == 2 ? 2.5f : 1f;
                sum += BaseColor(c0 + dc, r0 + dr) * w; wsum += w;
            }
            var col = sum / wsum; col.a = 1f;
            return softArr[k] = col;
        }

        /// TerrainColor, but blended toward the next land smoothly (no steps), for the softened ground.
        Color SmoothTerrainColor(float height, float slope, int island, int col, int row)
        {
            var own = OwnTerrainColor(height, slope, island, col, row);
            if (borderOther == null || island < 0 || height < 1.6f) return own;
            var k = Mathf.Clamp(row, 0, Data.Nz - 1) * Data.Nx + Mathf.Clamp(col, 0, Data.Nx - 1);
            var other = borderOther[k]; if (other == 255 || other == island) return own;
            var w = .5f * (1f - borderDist[k] * Data.Step / borderBlend);
            if (w <= 0f) return own;
            var jag = Mathf.PerlinNoise(col * .19f + 11.7f, row * .19f + 3.1f) - .5f;
            var t = Mathf.Clamp01(w + jag * .3f);
            return t <= 0f ? own : Color.Lerp(own, OwnTerrainColor(height, slope, other, col, row), t);
        }

        /// Rich ground textures (RichSurfaces) and softly blended colours: everywhere, sea floor and beaches too.
        bool RichGround(int island) => !WorldLook.Old;

        /// Round a ground colour to one of a limited set of shades. Each distinct colour is its own material,
        /// drawn separately, and the built lands blend their ground colours smoothly: unrounded, one terrain chunk
        /// had thousands of materials, and looking toward the built lands took 140 ms a frame (4 ms without the
        /// terrain). 24 steps per channel can't be seen on low-poly ground.
        static Color Quantise(Color c)
        {
            const float Q = 24f;
            return new Color(Mathf.Round(c.r * Q) / Q, Mathf.Round(c.g * Q) / Q, Mathf.Round(c.b * Q) / Q, 1f);
        }

        /// The ground's colour, blended toward the next land's near a border: halfway at the border itself, fading
        /// to this land's own colour 'borderBlend' metres in, with a ragged, patchy edge (like one kind of country
        /// giving way to another) rather than a smooth gradient. The blend is in a few steps, so the ground keeps a
        /// small number of materials.
        Color TerrainColor(float height, float slope, int island, int col, int row)
        {
            var own = OwnTerrainColor(height, slope, island, col, row);
            if (borderOther == null || island < 0 || height < 1.6f) return own;
            var k = Mathf.Clamp(row, 0, Data.Nz - 1) * Data.Nx + Mathf.Clamp(col, 0, Data.Nx - 1);
            var other = borderOther[k]; if (other == 255 || other == island) return own;
            var w = .5f * (1f - borderDist[k] * Data.Step / borderBlend);
            if (w <= 0f) return own;
            var jag = Mathf.PerlinNoise(col * .31f + 11.7f, row * .31f + 3.1f) - .5f;
            var t = Mathf.Clamp01(w + jag * .45f);
            t = Mathf.Round(t * 6f) / 6f; if (t <= 0f) return own;
            return Color.Lerp(own, OwnTerrainColor(height, slope, other, col, row), t);
        }

        Color OwnTerrainColor(float height, float slope, int island, int col, int row)
        {
            if (height < -.2f) return Seabed;
            if (height < 1.6f || island < 0) return Sand;
            // patches about 40 m across
            var patch = Mathf.PerlinNoise(col * .12f + island * 7.3f, row * .12f);
            if (kits[island] != null && kits[island].GroundAt(col * Data.Step, Data.layout.depth - row * Data.Step, height, slope, patch, out var kitColor)) return kitColor;
            if (height > 38f) return Peak;
            if (slope > 7f || height > 26f) return Rock;
            var isl = Data.layout.islands[island];
            return patch > .55f ? Rgb(isl.tintB) : Rgb(isl.tintA);
        }

        // ---------- sea ----------
        void BuildSea()
        {
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea";
            Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(transform, false);
            var size = Mathf.Max(Data.layout.width, Data.layout.depth) * 1.6f;
            sea.transform.localPosition = new Vector3(Data.layout.width / 2, Data.layout.waterLevel, Data.layout.depth / 2);
            sea.transform.localScale = new Vector3(size / 10f, 1, size / 10f);
            Shader.SetGlobalFloat("_EW_WaterY", Data.layout.waterLevel);   // the mist pass stops at the sea's surface
            // the Water shader: ripples, shallows and depths, shore foam, sun glitter and a hint of sky reflection
            var water = Shader.Find("Everything World/Water");
            var r = sea.GetComponent<Renderer>();
            r.sharedMaterial = water != null ? new Material(water) { name = "Sea" } : Mat(new Color32(74, 128, 140, 255), .85f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- bridges and causeways ----------
        /// The deck of a crossing, as points along its middle (on the deck's surface), every few metres from the
        /// first land to the second. Each end walks inland from the planned landing until it reaches solid ground
        /// above the water, so no crossing stops short in the sea; over land the deck follows the ground (never
        /// under a rise, and flush with the ground where you step off); over water it runs straight between the
        /// shores, at least a metre above the sea. Shared with the bridge check in the photo tour.
        public static List<Vector3> BridgePath(IslandWorldData data, IslandWorldData.Bridge b)
        {
            var a = new Vector3(b.ax, 0, b.az); var e = new Vector3(b.bx, 0, b.bz);
            var along = e - a; along.y = 0; along.Normalize();
            bool Dry(Vector3 q, int island) { var isl = data.IslandAt(q.x, q.z); return isl != null && isl.sceneId == island && data.HeightAt(q.x, q.z) > .3f; }
            Vector3 Land(Vector3 p, Vector3 outward, int island)
            {
                // straight on along the crossing until it's dry ground on the right land (with dry ground beyond)
                for (var s = 0f; s <= 40f; s += 1f) { var q = p + outward * s; if (Dry(q, island) && Dry(q + outward * 2f, island)) return q + outward * 1.5f; }
                // else the nearest dry ground of that land, searching outward in rings (the crossing bends a little)
                for (var r = 2f; r <= 90f; r += 2f)
                {
                    Vector3 best = Vector3.zero; var bd = float.MaxValue;
                    for (var k = 0; k < 48; k++) { var ang = k * Mathf.PI / 24f; var q = p + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * r; if (!Dry(q, island)) continue; var dd = Vector3.Dot(q - p, outward); if (dd < -2f) continue; var score = (q - p).sqrMagnitude - dd * 2f; if (score < bd) { bd = score; best = q; } }
                    if (bd < float.MaxValue) { var o = (best - p); o.y = 0; o.Normalize(); return best + o * 1.5f; }
                }
                return p;
            }
            a = Land(a, -along, b.a); e = Land(e, along, b.b);
            var len = Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(e.x, 0, e.z));
            var n = Mathf.Max(2, Mathf.CeilToInt(len / 3f));
            float ya = Mathf.Max(data.HeightAt(a.x, a.z), 1f) + .15f, ye = Mathf.Max(data.HeightAt(e.x, e.z), 1f) + .15f;
            var pts = new List<Vector3>();
            for (var k = 0; k <= n; k++)
            {
                var t = k / (float)n; var p = Vector3.Lerp(a, e, t);
                var ground = data.HeightAt(p.x, p.z);
                var y = Mathf.Max(Mathf.Lerp(ya, ye, t), ground + .15f, 1f);
                pts.Add(new Vector3(p.x, y, p.z));
            }
            // soften: a deck can't kink sharply from one plank to the next (but never sink into the ground)
            for (var pass = 0; pass < 3; pass++)
                for (var k = 1; k < pts.Count - 1; k++)
                {
                    var p = pts[k]; var avg = (pts[k - 1].y + pts[k + 1].y) / 2f;
                    p.y = Mathf.Max(avg, data.HeightAt(p.x, p.z) + .15f, 1f); pts[k] = p;
                }
            return pts;
        }

        void BuildBridges()
        {
            var root = new GameObject("Bridges").transform;
            root.SetParent(transform, false);
            var wood = Mat(new Color32(140, 98, 62, 255));
            var stone = Mat(new Color32(196, 184, 160, 255));
            var up = Vector3.up;
            foreach (var b in Data.layout.bridges)
            {
                var pts = BridgePath(Data, b);
                var width = b.causeway ? 6f : 3.5f; var mat = b.causeway ? stone : wood;
                var mk = new MeshKit(); var walls = new MeshKit();
                var go = new GameObject((b.causeway ? "Causeway " : "Bridge ") + b.a + "-" + b.b).transform; go.SetParent(root, false);
                var post = 0f; var pier = 8f; var run = 0f;
                for (var k = 0; k + 1 < pts.Count; k++)
                {
                    Vector3 p = pts[k], q = pts[k + 1]; var d = q - p; var len = d.magnitude; if (len < .01f) continue;
                    var rot = Quaternion.LookRotation(d / len, up); var side = rot * Vector3.right; var mid = (p + q) / 2f;
                    mk.Box(mat, mid - rot * Vector3.up * .2f, new Vector3(width, .4f, len + .12f), rot);
                    walls.Box(mat, mid - rot * Vector3.up * .2f, new Vector3(width, .4f, len + .12f), rot);
                    foreach (var s in new[] { -1f, 1f })
                    {
                        var off = side * (width / 2f - .15f) * s;
                        mk.Box(mat, mid + off + up * .9f, new Vector3(.18f, .12f, len + .05f), rot);
                        walls.Box(mat, mid + side * (width / 2f) * s + up * 1f, new Vector3(.2f, 2.2f, len + .05f), rot);   // keeps people from falling off
                    }
                    for (; post <= run + len; post += b.causeway ? 6f : 3f)
                    {
                        var t = (post - run) / len; var pp = Vector3.Lerp(p, q, t);
                        foreach (var s in new[] { -1f, 1f }) mk.Box(mat, pp + side * (width / 2f - .15f) * s + up * .45f, new Vector3(.25f, .9f, .25f), rot);
                    }
                    if (b.causeway)
                        for (; pier <= run + len; pier += 14f)
                        {
                            var pp = Vector3.Lerp(p, q, (pier - run) / len); var ground = Data.HeightAt(pp.x, pp.z);
                            if (ground > pp.y - 1.5f) continue;   // on land the deck sits on the ground
                            var depth = pp.y - Mathf.Min(ground, 0f) + 10f;
                            mk.Box(stone, pp - up * (depth / 2f + .4f), new Vector3(width * .8f, depth, 2.4f), Quaternion.LookRotation(new Vector3(d.x, 0, d.z)));
                        }
                    run += len;
                }
                var deck = mk.Build("Deck", go, false); if (deck != null) deck.isStatic = true;
                walls.BuildCollider("Deck and edges", go);
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        // ---------- towers ----------
        void BuildTowers()
        {
            var root = new GameObject("Towers").transform;
            root.SetParent(transform, false);
            var wall = Mat(new Color32(226, 214, 184, 255));
            var roof = Mat(new Color32(140, 47, 28, 255));
            var beacon = WorldMaterials.Glow(new Color32(240, 180, 70, 255), 2.4f);
            foreach (var t in Data.layout.towers)
            {
                var ground = Data.HeightAt(t.x, t.z);
                var tower = new GameObject("Tower: " + t.name).transform;
                tower.SetParent(root, false);
                tower.position = new Vector3(t.x, ground, t.z);
                if (!TowerStyles.Build(tower, t))     // each realm's own tower; the hub's mast keeps the plain shape
                {
                    Part(tower, PrimitiveType.Cylinder, new Vector3(0, 14, 0), new Vector3(9, 14, 9), wall, true);      // 28 m shaft
                    Part(tower, PrimitiveType.Cylinder, new Vector3(0, 29, 0), new Vector3(12, 1.2f, 12), wall, false); // balcony
                    for (var k = 0; k < 8; k++)                                                                          // battlements
                    {
                        var ang = k * Mathf.PI / 4;
                        Part(tower, PrimitiveType.Cube, new Vector3(Mathf.Cos(ang) * 5.4f, 31.2f, Mathf.Sin(ang) * 5.4f), new Vector3(1.6f, 2f, 1.6f), wall, false);
                    }
                    Part(tower, PrimitiveType.Sphere, new Vector3(0, 33, 0), Vector3.one * 3.2f, beacon, false);
                    Part(tower, PrimitiveType.Cylinder, new Vector3(0, 38, 0), new Vector3(.3f, 4, .3f), wall, false);
                    Part(tower, PrimitiveType.Cube, new Vector3(1.6f, 40.6f, 0), new Vector3(3.2f, 1.6f, .1f), roof, false); // pennant
                    Part(tower, PrimitiveType.Cube, new Vector3(0, 1.8f, -4.4f), new Vector3(3, 3.6f, .6f), roof, false);   // door
                    var light = new GameObject("Beacon light").AddComponent<Light>();
                    light.transform.SetParent(tower, false);
                    light.transform.localPosition = new Vector3(0, 33, 0);
                    light.type = LightType.Point; light.range = 60; light.intensity = 4; light.color = new Color(1f, .75f, .4f);
                }
                var info = tower.gameObject.AddComponent<TowerInfo>();
                info.towerName = t.name; info.realm = t.realm; info.sceneId = t.sceneId;
                Towers.Add(tower);
            }
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Destroy(go.GetComponent<Collider>());
        }

        /// Each land's curtain colour, from its look-brief palette in scenes.json (the MusicDirector's data).
        Color[] IslandColors()
        {
            var director = FindFirstObjectByType<EverythingWorld.Music.MusicDirector>();
            var catalog = director != null && director.sceneData != null ? EverythingWorld.Music.SceneCatalog.FromJson(director.sceneData) : null;
            var colors = new Color[Data.layout.islands.Length];
            for (var i = 0; i < colors.Length; i++)
            {
                var isl = Data.layout.islands[i];
                var fallback = Color.Lerp(Rgb(isl.tintA), Color.white, .3f);
                colors[i] = ZoneFields.VividColor(catalog?.Get(isl.sceneId)?.palette, fallback);
            }
            return colors;
        }

        // ---------- lands with a kit: scenery and artist areas ----------
        void DressLands()
        {
            landsRoot = new GameObject("Lands").transform;
            landsRoot.SetParent(transform, false);
            // hide what's too far away to matter (detail, small props, glows, lights), so views across built
            // lands stay smooth; each land is added to it as it's built
            if (cullByDistance) culler = gameObject.AddComponent<LandCuller>();
            for (var i = 0; i < kits.Length; i++) if (kits[i] != null) pending.Add(i);
            var p = FindFirstObjectByType<EverythingWorld.Player.SimplePlayerController>();
            player = p != null ? p.transform : null;
            // build the lands near where you start (the spawn point, where IslandExplorer puts you on Play) now; the rest
            // as you come near them (Update)
            var everything = BuildEverything || buildDistance <= 0f;
            if (!BuildEverything && !EverythingWorld.Player.MainMenu.Skip && player != null) DeferLoading = true;   // the title screen comes first: just the hub under it
            var start = new Vector3(Data.layout.spawnX, 0f, Data.layout.spawnZ);
            var t0 = Time.realtimeSinceStartup; var n = 0;
            for (var k = pending.Count - 1; k >= 0; k--)
            {
                var i = pending[k];
                if (DeferLoading ? Data.layout.islands[i].sceneId != 1000 : !everything && Distance(i, start) > buildDistance) continue;   // (the title screen: just the hub for now)
                pending.RemoveAt(k); DressLand(i); n++;
            }
            Debug.Log($"Built {n} lands at the start in {(Time.realtimeSinceStartup - t0) * 1000:0} ms; {pending.Count} more " + (loadAllAtStart && !everything && pending.Count > 0 ? "behind the loading screen" : "will be built as you come near them"));
            // the rest behind the loading screen, nearest first, one a frame (so the screen can show progress); you
            // stay put until it's done
            if (loadAllAtStart && !everything && !DeferLoading && pending.Count > 0)
            {
                Loading = true; loadTotal = LoadScreenCount(); loadDone = 0; loadStarted = Time.realtimeSinceStartup;
                heldPlayer = p; if (heldPlayer != null) heldPlayer.enabled = false;
            }
        }

        float Distance(int i, Vector3 at)
        {
            var isl = Data.layout.islands[i]; return Vector2.Distance(new Vector2(isl.labelX, isl.labelZ), new Vector2(at.x, at.z));
        }

        /// Builds the nearest unbuilt land once you're within buildDistance of it: one land a frame.
        void Update()
        {
            if (pending.Count == 0 || DeferLoading) return;
            var at = player != null ? player.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            if (Loading)
            {
                int near = 0; for (var k = 1; k < pending.Count; k++) if (Distance(pending[k], at) < Distance(pending[near], at)) near = k;
                // with background loading, the loading screen ends once every land near you is built
                var rest = Background && Distance(pending[near], at) > buildDistance;
                if (!rest) { var li = pending[near]; pending.RemoveAt(near); loadName = Data.layout.islands[li].name; DressLand(li); loadDone++; }
                if (pending.Count == 0 || rest)
                {
                    Loading = false; if (heldPlayer != null && !EverythingWorld.Player.MainMenu.Showing) heldPlayer.enabled = true;   // (the title screen lets you go itself)
                    Debug.Log($"Loading screen: built {loadDone} lands in {Time.realtimeSinceStartup - loadStarted:0.0} s" + (pending.Count > 0 ? $"; {pending.Count} more in the background" : ""));
                    if (pending.Count == 0) LogMaterials(); else bgStarted = Time.realtimeSinceStartup;
                }
                return;
            }
            // background loading: the nearest unbuilt land, a piece at a time
            if (building >= 0) return;
            if (Background && loadAllAtStart && Time.realtimeSinceStartup >= bgNext) { StartCoroutine(BuildInBackground(at)); return; }
            int best = -1; var bestD = buildDistance;
            for (var k = 0; k < pending.Count; k++) { var d = Distance(pending[k], at); if (d <= bestD) { bestD = d; best = k; } }
            if (best < 0) return;
            var i = pending[best]; pending.RemoveAt(best);
            DressLand(i);
        }

        int building = -1; float bgNext, bgStarted;

        /// Builds the nearest unbuilt land in pieces, one a frame (its scenery, each artist area, its finish), and after
        /// each piece lets the game run on its own for a while, so the building takes about backgroundShare of the
        /// time. A land you're close to (within buildDistance) is built without the pauses.
        System.Collections.IEnumerator BuildInBackground(Vector3 at)
        {
            int near = 0; for (var k = 1; k < pending.Count; k++) if (Distance(pending[k], at) < Distance(pending[near], at)) near = k;
            var i = pending[near]; pending.RemoveAt(near); building = i;
            var t0 = Time.realtimeSinceStartup; var busy = 0f;
            LandContext ctx = null; var steps = new List<System.Action>();
            steps.Add(() =>
            {
                ctx = new LandContext(Data, i, landsRoot, coverAtlas); kits[i].Dress(ctx);
                foreach (var a in ctx.Artists) { var aa = a; steps.Add(() => kits[i].BuildArtist(ctx, aa)); }
                steps.Add(() => kits[i].Finish(ctx));
            });
            var failed = false;
            for (var s = 0; s < steps.Count && !failed; s++)
            {
                var s0 = Time.realtimeSinceStartup;
                // the land is switched off between its pieces, so nothing in it starts (or reads lists still being
                // filled) until it's complete
                try { if (ctx != null) ctx.Root.gameObject.SetActive(true); BuildFlags(i, true); steps[s](); }
                catch (System.Exception e) { Debug.LogException(e); failed = true; }
                finally { BuildFlags(i, false); if (ctx != null && s + 1 < steps.Count && !failed) ctx.Root.gameObject.SetActive(false); }
                var took = Time.realtimeSinceStartup - s0; busy += took;
                // rest: let the game run on its own long enough that building stays at its share of the time
                bool Close()   // you're near this land, or near another one still waiting (after a teleport, say): no resting
                {
                    if (player == null) return false; var pp = player.position; if (Distance(i, pp) <= buildDistance) return true;
                    foreach (var k in pending) if (Distance(k, pp) <= buildDistance) return true;
                    return false;
                }
                var until = Time.realtimeSinceStartup + (Close() ? 0f : took * (1f / Mathf.Max(.05f, backgroundShare) - 1f));
                do yield return null; while (Time.realtimeSinceStartup < until && !Close());
            }
            if (ctx != null) ctx.Root.gameObject.SetActive(true);
            if (!failed && ctx != null) AfterLand(i, ctx, busy, $" in pieces over {Time.realtimeSinceStartup - t0:0.0} s");
            building = -1;
            if (pending.Count == 0) { Debug.Log($"Background loading: every land built, {Time.realtimeSinceStartup - bgStarted:0.0} s after the loading screen"); LogMaterials(); }
        }

        /// The look switches a land is built with (bevels, rich surfaces, soft path edges), on while its pieces build.
        void BuildFlags(int i, bool on)
        {
            MeshKit.Bevel = on && !WorldLook.Old ? WorldLook.Bevel : 0f;
            RichSurfaces.On = on && !WorldLook.Old; RichSurfaces.Scale = on && kits[i].Land == "The Everything Hub" ? .55f : 1f;   // the Hub's stone drawn finer
            SoftEdges.On = on && !WorldLook.Old && !SoftEdges.BuiltPaths.Contains(kits[i].Land);
        }

        /// After a land built in pieces: lamp shadows near you, the distance culler, the log line.
        void AfterLand(int i, LandContext ctx, float seconds, string how)
        {
            if (!WorldLook.Old && ctx.Root.GetComponent<NearShadows>() == null) ctx.Root.gameObject.AddComponent<NearShadows>();
            if (culler != null) culler.Add(ctx.Root);
            Debug.Log($"{kits[i].Land}: dressed in {seconds * 1000:0} ms{how}, {ctx.Artists.Count} artist areas");
        }

        void DressLand(int i)
        {
            var t0 = Time.realtimeSinceStartup; var audit = 0f;
            try
            {
                var ctx = new LandContext(Data, i, landsRoot, coverAtlas);
                MeshKit.Bevel = WorldLook.Old ? 0f : WorldLook.Bevel;   // bevelled box edges everywhere (WorldLook)
                RichSurfaces.On = !WorldLook.Old; RichSurfaces.Scale = kits[i].Land == "The Everything Hub" ? .55f : 1f;   // detailed textures with relief (RichSurfaces); the Hub's stone finer
                SoftEdges.On = !WorldLook.Old && !SoftEdges.BuiltPaths.Contains(kits[i].Land);   // worn paths wander, built ones stay straight
                kits[i].Dress(ctx);
                foreach (var a in ctx.Artists) kits[i].BuildArtist(ctx, a);
                kits[i].Finish(ctx);
                MeshKit.Bevel = 0f; RichSurfaces.On = false; SoftEdges.On = false; RichSurfaces.Scale = 1f;
                if (!WorldLook.Old && ctx.Root.GetComponent<NearShadows>() == null) ctx.Root.gameObject.AddComponent<NearShadows>();   // lamp shadows near you
                if ((auditLands || ForceAudit) && Application.isEditor && QuickLands == null && (AuditOnly == null || AuditOnly.Contains(kits[i].Land.StartsWith("The ") ? kits[i].Land.Substring(4) : kits[i].Land)))
                {
                    var a0 = Time.realtimeSinceStartup;
                    try { LandAudit.Run(Data, ctx, kits[i].Land); } catch (System.Exception e) { Debug.LogException(e); }
                    audit = Time.realtimeSinceStartup - a0;
                }
                if (culler != null) culler.Add(ctx.Root);
                Debug.Log($"{kits[i].Land}: dressed in {(Time.realtimeSinceStartup - t0 - audit) * 1000:0} ms" + (audit > 0f ? $" (+{audit * 1000:0} ms audit)" : "") + $", {ctx.Artists.Count} artist areas");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e); // one broken land should not stop the rest of the world
            }
            finally { MeshKit.Bevel = 0f; RichSurfaces.On = false; SoftEdges.On = false; }
        }

        /// How many different materials the built world draws with, grouped by kind (by the start of each material's
        /// name), printed once every land is built. Each different material is a separate draw setup for the GPU.
        static void LogMaterials()
        {
            var used = new HashSet<Material>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials) if (m != null) used.Add(m);
            var kinds = new Dictionary<string, int>();
            foreach (var m in used)
            {
                var n = m.name; var cut = n.IndexOfAny(new[] { ' ', '(' }); var k = cut > 0 ? n.Substring(0, cut) : n;
                if (n.StartsWith("Song glow")) k = "Song glow"; else if (n.StartsWith("Ground") || n.StartsWith("Terrain")) k = "Ground";
                kinds[k] = kinds.TryGetValue(k, out var c) ? c + 1 : 1;
            }
            var list = new List<KeyValuePair<string, int>>(kinds); list.Sort((x, y) => y.Value.CompareTo(x.Value));
            var sb = new System.Text.StringBuilder($"Materials: {used.Count} different materials on the world's renderers ({Resources.FindObjectsOfTypeAll<Material>().Length} loaded in all). By kind: ");
            for (var i = 0; i < list.Count && i < 15; i++) sb.Append(i == 0 ? "" : ", ").Append(list[i].Key).Append(' ').Append(list[i].Value);
            Debug.Log(sb.ToString());
        }

        // ---------- the loading screen ----------
        GUIStyle loadTitle, loadText; Texture2D loadBack, loadBar, loadBarOff;
        void OnGUI()
        { EverythingWorld.World.Ui.Begin();
            if (!Loading || EverythingWorld.Player.MainMenu.Showing) return;   // the title screen shows the progress itself
            if (loadBack == null)
            {
                loadBack = new Texture2D(1, 1); loadBack.SetPixel(0, 0, new Color(.05f, .045f, .06f)); loadBack.Apply();
                loadBar = new Texture2D(1, 1); loadBar.SetPixel(0, 0, new Color(1f, .8f, .45f)); loadBar.Apply();
                loadBarOff = new Texture2D(1, 1); loadBarOff.SetPixel(0, 0, new Color(1f, 1f, 1f, .12f)); loadBarOff.Apply();
                loadTitle = new GUIStyle { font = GameFonts.Sign, fontSize = 46, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, .86f, .6f) } };
                loadText = new GUIStyle { font = GameFonts.Speech, fontSize = 18, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(.85f, .83f, .8f) } };
            }
            GUI.depth = -100;
            GUI.DrawTexture(new Rect(0, 0, EverythingWorld.World.Ui.W, EverythingWorld.World.Ui.H), loadBack);
            var cy = EverythingWorld.World.Ui.H / 2f;
            GUI.Label(new Rect(0, cy - 90, EverythingWorld.World.Ui.W, 60), "THE EVERYTHING WORLD", loadTitle);
            GUI.Label(new Rect(0, cy - 20, EverythingWorld.World.Ui.W, 30), loadName != null ? $"Building {loadName}\u2026" : "Getting ready\u2026", loadText);
            var w = Mathf.Min(520f, EverythingWorld.World.Ui.W - 80f); var bar = new Rect((EverythingWorld.World.Ui.W - w) / 2f, cy + 24, w, 8);
            GUI.DrawTexture(bar, loadBarOff); GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * (loadTotal > 0 ? loadDone / (float)loadTotal : 0f), bar.height), loadBar);
            GUI.Label(new Rect(0, cy + 40, EverythingWorld.World.Ui.W, 30), $"{loadDone} of {loadTotal} lands", loadText);
        }

        // ---------- island name signs ----------
        void BuildSigns()
        {
            var root = new GameObject("Island names").transform;
            root.SetParent(transform, false);
            var font = GameFonts.Sign;   // must match ArtistBits.TextMaterial (its letters come from this font)
            var textMat = ArtistBits.TextMaterial;
            foreach (var isl in Data.layout.islands)
            {
                var go = new GameObject("Name: " + isl.name);
                go.transform.SetParent(root, false);
                // above the highest ground near it, not just the ground beneath it (the Shards' name sat inside a hill)
                var top = Data.HeightAt(isl.labelX, isl.labelZ); for (var dx = -100f; dx <= 100f; dx += 20f) for (var dz = -100f; dz <= 100f; dz += 20f) top = Mathf.Max(top, Data.HeightAt(isl.labelX + dx, isl.labelZ + dz));
                go.transform.position = new Vector3(isl.labelX, top + 45f, isl.labelZ);
                var text = go.AddComponent<TextMesh>();
                text.text = isl.name;
                text.font = font; text.fontSize = 64; text.characterSize = 1.6f;
                text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
                text.color = new Color(1f, .97f, .88f);
                go.GetComponent<MeshRenderer>().sharedMaterial = textMat;
                go.AddComponent<Billboard>().fadeWithFog = true;
            }
        }
    }
}
