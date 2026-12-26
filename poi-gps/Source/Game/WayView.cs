using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PoiGps
{
    /// <summary>
    /// Draws a way: a strip along the floor with marks running along it, arrows floating over it, and a frame
    /// round each block that has to be broken or used. Only a stretch ahead of the player shows. The stretch moves
    /// along a line that is worked out once, so nothing jumps about while you walk.
    /// </summary>
    internal sealed class WayView
    {
        internal struct Corner
        {
            internal Vector3 At;
            internal bool OffFloor;
            /// <summary>Blocks to break before getting here.</summary>
            internal Bounds[] Smash;
            /// <summary>Key racks, switches and buttons to use here.</summary>
            internal Bounds[] Use;
        }

        private struct Sample
        {
            internal Vector3 At;
            internal Vector3 Side;
            internal bool OffFloor;
            internal bool Steep;
            internal bool Smash;
        }

        private struct Frame
        {
            internal Bounds Box;
            internal float Along;
            internal bool Use;
        }

        private const float Spacing = 0.25f, HalfWidth = 0.17f, Lift = 0.05f;
        private const float FirstArrow = 2f, ArrowEvery = 3.5f, ArrowHeight = 1.15f, ArrowSize = 0.46f, Lean = 25f;
        private const float FadeIn = 0.25f, FadeOut = 1.6f, FadeAhead = 6f;
        // What a player stands on: blocks, terrain, glass (the ground mask of the game's own player controller).
        private const int Ground = 1084850184;

        private static readonly Color Warning = new Color(1f, 0.45f, 0.05f);
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static Material stripMaterial, solidMaterial, ghostMaterial;
        private static Mesh arrowMesh, frameMesh;

        private readonly GameObject root;
        private readonly Mesh strip;
        private readonly MeshRenderer stripRenderer;
        private readonly List<MeshRenderer> arrows = new List<MeshRenderer>();
        private readonly List<MeshRenderer> frames = new List<MeshRenderer>();
        // The next arrow once more, faint, where a wall or a closed door hides it.
        private readonly MeshRenderer ghost;
        private readonly MaterialPropertyBlock paint = new MaterialPropertyBlock();
        private readonly List<Sample> samples = new List<Sample>();
        private readonly List<Frame> marked = new List<Frame>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> triangles = new List<int>();
        private readonly float born = Time.time;

        // How far along the line the player is, and the same smoothed for drawing.
        private float reached, drawn;
        // Where along the line the first arrow would stand. Carried over from the line before, so arrows stay put.
        private float arrowPhase;
        private int settled;

        internal WayView()
        {
            root = new GameObject("PoiGps");
            Object.DontDestroyOnLoad(root);
            strip = new Mesh { name = "PoiGpsStrip" };
            strip.MarkDynamic();
            Prepare();
            stripRenderer = Part("Strip", strip, stripMaterial);
            ghost = Part("Ghost", arrowMesh, ghostMaterial);
        }

        /// <summary>How far the player is from the line.</summary>
        internal float Apart { get; private set; }

        /// <summary>How much of the line is left ahead of the player.</summary>
        internal float Left => ((samples.Count - 1) * Spacing) - reached;

        /// <summary>Whether a block ahead still has to be broken or used.</summary>
        internal bool Blocked => marked.Exists(m => m.Along > reached + 0.5f);

        internal void Destroy()
        {
            Object.Destroy(strip);
            Object.Destroy(root);
        }

        private MeshRenderer Part(string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        /// <summary>Takes a new line, in place of the one it may be showing.</summary>
        internal void Show(List<Corner> line, Vector3 player)
        {
            Vector3 oldArrow = default;
            bool carry = samples.Count > 1;
            if (carry)
            {
                float next = NextArrow(drawn + FirstArrow);
                carry = next < (samples.Count - 1) * Spacing;
                oldArrow = carry ? PointAt(next) : default;
            }

            Resample(line);
            settled = 0;
            reached = drawn = Nearest(player, 0f, 20f, out float apart);
            Apart = apart;
            arrowPhase = carry ? Mathf.Repeat(Nearest(oldArrow, 0f, 40f, out _), ArrowEvery) : 0f;
        }

        // The line as points a fixed distance apart.
        private void Resample(List<Corner> line)
        {
            samples.Clear();
            marked.Clear();
            float along = 0f, next = 0f;
            for (int i = 0; i < line.Count; i++)
            {
                Vector3 from = i == 0 ? line[0].At : line[i - 1].At, to = line[i].At;
                float length = Vector3.Distance(from, to);
                while (next <= along + length && (length > 0f || i == 0))
                {
                    samples.Add(new Sample { At = Vector3.Lerp(from, to, length <= 0f ? 0f : (next - along) / length), OffFloor = line[i].OffFloor });
                    next += Spacing;
                }

                along += length;
                if (line[i].Use != null)
                {
                    foreach (Bounds box in line[i].Use)
                    {
                        marked.Add(new Frame { Box = box, Along = along, Use = true });
                    }
                }

                if (line[i].Smash != null)
                {
                    foreach (Bounds box in line[i].Smash)
                    {
                        marked.Add(new Frame { Box = box, Along = along });
                    }
                }
            }

            Vector3 side = Vector3.right;
            var soft = new Vector3[samples.Count];
            for (int i = 0; i < samples.Count; i++)
            {
                // Corners a little rounder.
                Vector3 before = samples[Mathf.Max(0, i - 1)].At, here = samples[i].At, after = samples[Mathf.Min(samples.Count - 1, i + 1)].At;
                soft[i] = new Vector3((before.x + (2f * here.x) + after.x) / 4f, here.y, (before.z + (2f * here.z) + after.z) / 4f);
            }

            for (int i = 0; i < samples.Count; i++)
            {
                Vector3 way = soft[Mathf.Min(samples.Count - 1, i + 2)] - soft[Mathf.Max(0, i - 2)];
                bool steep = Mathf.Abs(way.y) > 0.8f * way.magnitude;
                way.y = 0f;
                if (way.sqrMagnitude > 0.01f)
                {
                    side = new Vector3(way.z, 0f, -way.x).normalized;
                }

                Sample sample = samples[i];
                sample.At = soft[i];
                sample.Side = side;
                sample.Steep = steep && sample.OffFloor;
                foreach (Frame frame in marked)
                {
                    sample.Smash |= !frame.Use && Mathf.Abs(frame.Along - (i * Spacing)) < 1.2f;
                }

                samples[i] = sample;
            }
        }

        // The planner knows floors to an eighth of a block and terrain only by whole ones, so ask the ground itself.
        private void Settle(int upTo)
        {
            for (; settled <= upTo && settled < samples.Count; settled++)
            {
                Sample sample = samples[settled];
                if (!sample.OffFloor && Physics.Raycast(sample.At + new Vector3(0f, 0.65f, 0f) - Origin.position, Vector3.down, out RaycastHit hit, 1.4f, Ground, QueryTriggerInteraction.Ignore))
                {
                    sample.At.y = hit.point.y + Origin.position.y;
                    samples[settled] = sample;
                }
            }
        }

        private float Nearest(Vector3 position, float from, float to, out float apart)
        {
            int best = 0;
            float bestSquare = float.MaxValue;
            for (int i = Mathf.Max(0, (int)(from / Spacing)); i < samples.Count && i * Spacing <= to; i++)
            {
                Vector3 off = samples[i].At - position;
                // Up and down counts for less, because of jumps, but another floor is still far.
                off.y *= Mathf.Abs(off.y) < 1.5f ? 0.4f : 1f;
                if (off.sqrMagnitude < bestSquare)
                {
                    bestSquare = off.sqrMagnitude;
                    best = i;
                }
            }

            apart = Mathf.Sqrt(bestSquare);
            return best * Spacing;
        }

        private Vector3 PointAt(float along)
        {
            float at = Mathf.Clamp(along / Spacing, 0f, samples.Count - 1.001f);
            int i = Mathf.Max(0, (int)at);
            return Vector3.Lerp(samples[i].At, samples[Mathf.Min(i + 1, samples.Count - 1)].At, at - i);
        }

        private float NextArrow(float along) => (Mathf.Ceil((along - arrowPhase) / ArrowEvery) * ArrowEvery) + arrowPhase;

        /// <summary>Draws this frame. False once it has faded away.</summary>
        internal bool Draw(Vector3 player, float left)
        {
            float shine = Mathf.Clamp01((Time.time - born) / FadeIn) * Mathf.Clamp01(1f + (left / FadeOut));
            if (shine <= 0f && left < 0f)
            {
                return false;
            }

            reached = Mathf.Max(reached, Nearest(player, reached - 1f, reached + 8f, out float apart));
            Apart = apart;
            drawn = Mathf.MoveTowards(drawn, reached, Time.deltaTime * Mathf.Max(8f, 4f * (reached - drawn)));
            root.transform.position = -Origin.position;
            float end = Mathf.Min(drawn + GpsSettings.Distance, (samples.Count - 1) * Spacing);
            Settle((int)(end / Spacing) + 8);
            stripRenderer.enabled = GpsSettings.ShowLine;
            if (GpsSettings.ShowLine)
            {
                DrawStrip(end, shine);
            }

            DrawArrows(end, shine);
            DrawFrames(end, shine);
            return true;
        }

        // Full in the middle of the stretch, gone at the player's feet and at the far end.
        private float Fade(float along, float end)
        {
            bool last = end >= ((samples.Count - 1) * Spacing) - 0.01f;
            return Mathf.Clamp01((along - drawn - 0.3f) / 0.9f) * (last ? 1f : Mathf.Clamp01((end - along) / FadeAhead));
        }

        // Steps make a slope over their edges, or they would cut the strip to pieces.
        private float StripHeight(int i)
        {
            float Highest(int at)
            {
                float here = samples[at].At.y, high = here;
                for (int j = Mathf.Max(0, at - 2); j <= Mathf.Min(samples.Count - 1, at + 2); j++)
                {
                    float y = samples[j].At.y - (0.12f * (Mathf.Abs(j - at) - 1));
                    if (y > high && y - here < 0.6f && !samples[j].OffFloor)
                    {
                        high = y;
                    }
                }

                return high;
            }

            if (samples[i].OffFloor)
            {
                return samples[i].At.y;
            }

            float height = Highest(i), sum = 0f;
            int count = 0;
            for (int j = Mathf.Max(0, i - 2); j <= Mathf.Min(samples.Count - 1, i + 2); j++)
            {
                float y = Highest(j);
                if (!samples[j].OffFloor && Mathf.Abs(y - height) < 0.6f)
                {
                    sum += y;
                    count++;
                }
            }

            return Mathf.Max(samples[i].At.y, sum / count);
        }

        // On a ladder the way goes right through the player's head. Nothing shows that close.
        private static float Clear(Vector3 fromEye) => Mathf.Clamp01((fromEye.magnitude - 0.9f) / 0.8f);

        private void DrawStrip(float end, float shine)
        {
            vertices.Clear();
            uvs.Clear();
            colors.Clear();
            triangles.Clear();
            Camera camera = Camera.main;
            Vector3 eye = camera == null ? Vector3.zero : camera.transform.position + Origin.position;
            int first = Mathf.Max(0, (int)(drawn / Spacing)), last = Mathf.Min(samples.Count - 1, Mathf.CeilToInt(end / Spacing));
            for (int i = first; i <= last; i++)
            {
                Sample sample = samples[i];
                var at = new Vector3(sample.At.x, StripHeight(i) + Lift, sample.At.z);
                Color color = sample.Smash ? Warning : GpsSettings.Color;
                color.a = shine * Fade(i * Spacing, end) * Clear(at - eye);
                Vector3 side = sample.Side * HalfWidth;
                if (sample.Steep)
                {
                    // On a ladder or in a drop the strip hangs like a banner, turned to the player.
                    var across = new Vector3(at.z - eye.z, 0f, eye.x - at.x);
                    side = across.sqrMagnitude < 0.25f ? side : (Vector3.Dot(across, side) < 0f ? -across : across).normalized * HalfWidth;
                }

                vertices.Add(at - side);
                vertices.Add(at + side);
                float v = (i * Spacing) - arrowPhase;
                uvs.Add(new Vector2(0f, v));
                uvs.Add(new Vector2(1f, v));
                colors.Add(color);
                colors.Add(color);
                if (i > first)
                {
                    int n = vertices.Count;
                    triangles.Add(n - 4);
                    triangles.Add(n - 2);
                    triangles.Add(n - 3);
                    triangles.Add(n - 3);
                    triangles.Add(n - 2);
                    triangles.Add(n - 1);
                }
            }

            strip.Clear();
            strip.SetVertices(vertices);
            strip.SetUVs(0, uvs);
            strip.SetColors(colors);
            strip.SetTriangles(triangles, 0);
            strip.RecalculateBounds();
            stripMaterial.mainTextureOffset = new Vector2(0f, -Mathf.Repeat(Time.time * 1.1f, 1f));
        }

        private void DrawArrows(float end, float shine)
        {
            int used = 0;
            ghost.enabled = false;
            Camera camera = Camera.main;
            if (GpsSettings.ShowArrows && camera != null)
            {
                Vector3 eye = camera.transform.position + Origin.position;
                for (float along = NextArrow(drawn + FirstArrow); along <= end; along += ArrowEvery)
                {
                    if (used == arrows.Count)
                    {
                        arrows.Add(Part("Arrow", arrowMesh, solidMaterial));
                    }

                    Vector3 way = PointAt(along + 0.6f) - PointAt(along - 0.6f);
                    Vector3 at = PointAt(along);
                    bool steep = way.normalized.y > 0.85f || way.normalized.y < -0.85f;
                    at.y += (steep ? 0.5f : ArrowHeight) + (Mathf.Sin((Time.time * 2.2f) - along) * 0.05f);
                    Color color = samples[Mathf.Clamp((int)(along / Spacing), 0, samples.Count - 1)].Smash ? Warning : GpsSettings.Color;
                    Quaternion turn = Turn(way.normalized, at - eye, steep);
                    float seen = shine * Fade(along, end) * Clear(at - eye);
                    if (used == 0)
                    {
                        Place(ghost, at, turn, ArrowSize, color, 0.3f * seen);
                    }

                    Place(arrows[used++], at, turn, ArrowSize, color, seen);
                }
            }

            for (; used < arrows.Count; used++)
            {
                arrows[used].enabled = false;
            }
        }

        // Lays the arrow flat along the way, leaning a little towards the player like a tilted compass: enough to
        // show its shape from eye height, not so much that it seems to point at the ceiling. On a ladder or in a
        // drop it stands up, with its flat side to the player.
        private static Quaternion Turn(Vector3 way, Vector3 look, bool steep)
        {
            if (way.sqrMagnitude < 0.01f)
            {
                way = Vector3.forward;
            }

            if (steep)
            {
                Vector3 face = Vector3.ProjectOnPlane(-look, way);
                return Quaternion.LookRotation(way, face.sqrMagnitude < 0.001f ? Vector3.forward : face);
            }

            // No axis when the arrow is right overhead or underfoot: then it simply lies flat.
            return Quaternion.AngleAxis(Lean, Vector3.Cross(Vector3.up, new Vector3(-look.x, 0f, -look.z)).normalized) * Quaternion.LookRotation(way, Vector3.up);
        }

        private void DrawFrames(float end, float shine)
        {
            for (int i = 0; i < Mathf.Max(marked.Count, frames.Count); i++)
            {
                if (i == frames.Count)
                {
                    frames.Add(Part("Frame", frameMesh, solidMaterial));
                }

                bool on = i < marked.Count && marked[i].Along > drawn - 1f && marked[i].Along <= end;
                frames[i].enabled = on;
                if (on)
                {
                    float pulse = 0.65f + (0.35f * Mathf.Sin(Time.time * 5f));
                    Place(frames[i], marked[i].Box.center, Quaternion.identity, 1f, marked[i].Use ? GpsSettings.Color : Warning, shine * pulse);
                    frames[i].transform.localScale = marked[i].Box.size + (Vector3.one * 0.04f);
                }
            }
        }

        private void Place(MeshRenderer part, Vector3 at, Quaternion turn, float size, Color color, float shine)
        {
            part.enabled = shine > 0.01f;
            part.transform.localPosition = at;
            part.transform.localRotation = turn;
            part.transform.localScale = Vector3.one * size;
            color.a = shine;
            paint.SetColor(ColorId, color);
            part.SetPropertyBlock(paint);
        }

        // ---- what it is made of, once per session ------------------------------------------------

        private static void Prepare()
        {
            if (stripMaterial != null)
            {
                return;
            }

            // Both shaders are unlit and part of the game: they look the same in a dark cellar and at noon.
            stripMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = StripTexture(), renderQueue = 3010 };
            solidMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { renderQueue = 3020 };
            solidMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            solidMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            solidMaterial.SetInt("_Cull", (int)CullMode.Back);
            solidMaterial.SetInt("_ZWrite", 1);
            solidMaterial.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            ghostMaterial = new Material(solidMaterial) { renderQueue = 3015 };
            ghostMaterial.SetInt("_ZWrite", 0);
            ghostMaterial.SetInt("_ZTest", (int)CompareFunction.Greater);
            arrowMesh = ArrowMesh();
            frameMesh = FrameMesh();
        }

        // One block of the strip: a soft band with a dark edge and one bright mark that points along it.
        private static Texture2D StripTexture()
        {
            const int Size = 64;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, anisoLevel = 8 };
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float across = Mathf.Abs(((x + 0.5f) / Size * 2f) - 1f);
                    float mark = Mathf.Repeat(((y + 0.5f) / Size) + (across * 0.32f), 1f);
                    float bright = Mathf.Clamp01(Mathf.Min(mark - 0.35f, 0.7f - mark) * 20f) * Mathf.Clamp01((0.8f - across) * 12f);
                    float edge = Mathf.Clamp01((across - 0.8f) * 12f), outside = Mathf.Clamp01((1f - across) * 14f);
                    float shade = Mathf.Lerp(Mathf.Lerp(0.75f, 1f, bright), 0.05f, edge);
                    float alpha = Mathf.Lerp(Mathf.Lerp(0.42f, 1f, bright), 0.55f, edge) * outside;
                    pixels[(y * Size) + x] = new Color(shade, shade, shade, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        // An arrow head with a notch, a block long, pointing along z and lying flat: a bright face inside a dark rim.
        private static Mesh ArrowMesh()
        {
            Vector2[] outer = { new Vector2(0f, 0.55f), new Vector2(0.5f, -0.45f), new Vector2(0f, -0.2f), new Vector2(-0.5f, -0.45f) };
            Vector2[] inner = { new Vector2(0f, 0.4f), new Vector2(0.37f, -0.33f), new Vector2(0f, -0.12f), new Vector2(-0.37f, -0.33f) };
            const float Thick = 0.05f;
            var rim = new Color(0.03f, 0.05f, 0.07f, 0.9f);
            var points = new List<Vector3>();
            var paints = new List<Color>();
            var corners = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                int n = points.Count;
                points.AddRange(new[] { a, b, c, d });
                paints.AddRange(new[] { color, color, color, color });
                corners.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }

            Vector3 P(Vector2 p, float y) => new Vector3(p.x, y, p.y);
            foreach (int up in new[] { 1, -1 })
            {
                float y = Thick * up;
                for (int half = 0; half < 2; half++)
                {
                    // The two halves of the head, front to back round the notch, wound to face out.
                    int wing = half == 0 ? 1 : 3;
                    bool flip = (half == 0) != (up > 0);
                    void Half(Vector2[] shape, float height, Color color)
                    {
                        Vector3 tip = P(shape[0], height), side = P(shape[wing], height), notch = P(shape[2], height);
                        Quad(tip, flip ? notch : side, flip ? side : notch, tip, color);
                    }

                    Half(outer, y, rim);
                    Half(inner, y + (0.012f * up), Color.white);
                }
            }

            for (int i = 0; i < outer.Length; i++)
            {
                Vector2 a = outer[i], b = outer[(i + 1) % outer.Length];
                Quad(P(a, Thick), P(a, -Thick), P(b, -Thick), P(b, Thick), rim);
            }

            return Build("PoiGpsArrow", points, paints, corners);
        }

        // The twelve edges of a block as thin bars.
        private static Mesh FrameMesh()
        {
            const float Bar = 0.02f;
            var points = new List<Vector3>();
            var paints = new List<Color>();
            var corners = new List<int>();
            void Box(Vector3 low, Vector3 high)
            {
                int n = points.Count;
                for (int i = 0; i < 8; i++)
                {
                    points.Add(new Vector3((i & 1) == 0 ? low.x : high.x, (i & 2) == 0 ? low.y : high.y, (i & 4) == 0 ? low.z : high.z));
                    paints.Add(Color.white);
                }

                foreach (int c in new[] { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 })
                {
                    corners.Add(n + c);
                }
            }

            for (int axis = 0; axis < 3; axis++)
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 at = Vector3.zero;
                    at[(axis + 1) % 3] = (corner & 1) == 0 ? -0.5f : 0.5f;
                    at[(axis + 2) % 3] = (corner & 2) == 0 ? -0.5f : 0.5f;
                    Vector3 half = Vector3.one * Bar;
                    half[axis] = 0.5f + Bar;
                    Box(at - half, at + half);
                }
            }

            return Build("PoiGpsFrame", points, paints, corners);
        }

        private static Mesh Build(string name, List<Vector3> points, List<Color> paints, List<int> corners)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetColors(paints);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
