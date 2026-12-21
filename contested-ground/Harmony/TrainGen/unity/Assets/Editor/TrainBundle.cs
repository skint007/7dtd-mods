using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Turns the baked train cars into block prefabs and packs them into one asset bundle:
///
/// - &lt;name&gt;Block: the car standing on its trucks, a block model like the game's own props
///   (TerrainCollision layer, T_Block tag, box colliders). Under the root, "Car" holds the body
///   ("body", and "bodyFar" seen from a distance), "Truck0" (the A end's) and "Truck1", and the
///   colliders; "CgLook" names what the mod may vary on it (CarLook.cs).
/// - &lt;name&gt;TippedBlock: the same car rolled off its trucks onto its side beside the track, the
///   trucks left behind in the dirt.
/// - &lt;name&gt;DerailedBlock: the car leaning off the rails, its A end truck dragged off them.
///
///   Unity -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod TrainBundle.Build
///         -cgSource &lt;bakes&gt; -cgOut &lt;bundle file&gt; -cgBundle &lt;name&gt; -cgTrains &lt;a,b,...&gt;
///         [-cgLivery &lt;png&gt; -cgLiveryGrid "1x16 0.01" -cgLiveries "boxcar=0.85|0:6B2F1F,1:...;tank=..."]
///
/// &lt;bakes&gt; has one folder per model as TrainGen/make.py writes them (the trucks too). Unity space:
/// x right, y up, z toward the car's A end, the origin on the top of the rails in the middle of the
/// car. The bundle script writes &lt;bakes&gt;/train_bounds.json: each prefab's bounds, which
/// TrainGen/blocks.py turns into the blocks' OversizedBounds.
/// </summary>
public static class TrainBundle
{
    private const string Root = "Assets/Trains";
    private const string ShaderName = "ContestedGround/Car";
    private const string GlassShaderName = "ContestedGround/CarGlass";
    private const int BlockLayer = 16; // TerrainCollision

    private static string TruckModel(string kind) => kind == "switcher" ? "cgTrainTruckSwitcher" : "cgTrainTruck";

    private class TrainInfo
    {
        public string Name;
        public float Length;
        public float Width;
        public float Height;
        public Vector3 Lo;
        public Vector3 Hi;
        public readonly List<KeyValuePair<float, string>> Trucks = new List<KeyValuePair<float, string>>();
        public string LiveryKind = "";
        public string Palette = "";
        public int OddOk;
        public int Windows;
        public int Panels;
        public readonly List<string> Wrecks = new List<string>();
    }

    private class Model
    {
        public Mesh Mesh;
        public Material[] Materials;
        public List<Bounds> Boxes = new List<Bounds>();
        public float CentreZ; // a truck's centre plate height
    }

    private static Texture2D liveryAtlas;
    private static Vector3 liveryGrid = new Vector3(1, 16, 0);
    private static readonly Dictionary<string, string> LiveryCells = new Dictionary<string, string>();
    private static readonly StringBuilder BoundsJson = new StringBuilder();

    public static void Build()
    {
        try
        {
            Run();
        }
        catch (Exception e)
        {
            Debug.LogError("TRAIN_BUILD_FAILED " + e);
            EditorApplication.Exit(1);
        }
    }

    private static void Run()
    {
        string source = Path.GetFullPath(Arg("-cgSource"));
        string outFile = Path.GetFullPath(Arg("-cgOut"));
        string bundleName = Arg("-cgBundle");
        var trains = new List<string>(Arg("-cgTrains").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        trains.Sort(StringComparer.Ordinal);
        Settings();

        if (AssetDatabase.IsValidFolder(Root))
        {
            AssetDatabase.DeleteAsset(Root);
        }

        AssetDatabase.CreateFolder("Assets", "Trains");
        var infos = new Dictionary<string, TrainInfo>();
        var models = new List<string>(trains);
        foreach (string name in trains)
        {
            TrainInfo info = ParseInfo(File.ReadAllText(Path.Combine(source, name, name + ".train.json")));
            infos[name] = info;
            foreach (KeyValuePair<float, string> t in info.Trucks)
            {
                if (!models.Contains(TruckModel(t.Value)))
                {
                    models.Add(TruckModel(t.Value));
                }
            }
        }

        foreach (string name in models)
        {
            string src = Path.Combine(source, name);
            if (!File.Exists(Path.Combine(src, name + ".cgm")))
            {
                throw new FileNotFoundException("no bake for " + name + " in " + source);
            }

            string dst = Root + "/" + name;
            AssetDatabase.CreateFolder(Root, name);
            File.Copy(Path.Combine(src, name + "_color.png"), dst + "/" + name + "_d.png");
            File.Copy(Path.Combine(src, name + "_normal.png"), dst + "/" + name + "_n.png");
            File.WriteAllBytes(dst + "/" + name + "_rmo.png", Pack(src, name, "rough", "metal", "ao", "paint"));
            File.WriteAllBytes(dst + "/" + name + "_w.png", PackWear(src, name));
        }

        string livery = ArgOr("-cgLivery", "");
        bool hasLivery = livery != "" && File.Exists(livery);
        if (hasLivery)
        {
            File.Copy(livery, Root + "/liveries.png");
            string[] layout = ArgOr("-cgLiveryGrid", "1x16 0").Split(' ');
            string[] grid = layout[0].Split('x');
            float margin = layout.Length > 1 ? float.Parse(layout[1], CultureInfo.InvariantCulture) : 0f;
            liveryGrid = new Vector3(int.Parse(grid[0]), int.Parse(grid[1]), margin);
            foreach (string part in ArgOr("-cgLiveries", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split('=');
                LiveryCells[kv[0].Trim()] = kv[1].Trim();
            }
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        if (hasLivery)
        {
            liveryAtlas = Texture(Root + "/liveries.png");
        }

        Shader shader = Shader.Find(ShaderName);
        Shader glass = Shader.Find(GlassShaderName);
        if (shader == null || glass == null)
        {
            throw new InvalidOperationException("shader " + ShaderName + " or " + GlassShaderName + " not found");
        }

        var loaded = new Dictionary<string, Model>();
        foreach (string name in models)
        {
            infos.TryGetValue(name, out TrainInfo info);
            loaded[name] = LoadModel(Path.Combine(source, name, name + ".cgm"), Root + "/" + name, name, shader, glass, info, null);
            string json = Path.Combine(source, name, name + ".train.json");
            string centre = File.Exists(json) ? JsonMaybe(File.ReadAllText(json), "centre_z") : null;
            if (centre != null && centre != "null")
            {
                loaded[name].CentreZ = F(centre);
            }

            string lod = Path.Combine(source, name, name + "_lod1.cgm");
            if (File.Exists(lod))
            {
                loaded[name + "_lod1"] = LoadModel(lod, Root + "/" + name, name + "_lod1", shader, glass, info, loaded[name]);
            }
        }

        var prefabs = new List<string>();
        BoundsJson.Append("{\n");
        bool first = true;
        foreach (string name in trains)
        {
            TrainInfo info = infos[name];
            loaded.TryGetValue(name + "_lod1", out Model far);
            var variants = new List<string> { "" };
            foreach (string w in info.Wrecks)
            {
                variants.Add(char.ToUpperInvariant(w[0]) + w.Substring(1));
            }

            foreach (string v in variants)
            {
                string prefab = MakeBlock(info, v, loaded[name], far, loaded, Root + "/" + name, out Bounds bounds);
                prefabs.Add(prefab);
                BoundsJson.Append(first ? "" : ",\n");
                first = false;
                BoundsJson.AppendFormat(CultureInfo.InvariantCulture, " \"{0}{1}Block\": {{\"center\": [{2:0.###}, {3:0.###}, {4:0.###}], \"size\": [{5:0.###}, {6:0.###}, {7:0.###}]}}",
                    name, v, bounds.center.x, bounds.center.y, bounds.center.z, bounds.size.x, bounds.size.y, bounds.size.z);
            }
        }

        BoundsJson.Append("\n}\n");
        File.WriteAllText(Path.Combine(source, "train_bounds.json"), BoundsJson.ToString());

        AssetDatabase.SaveAssets();
        string stage = Path.GetFullPath("Bundles");
        Directory.CreateDirectory(stage);
        var build = new AssetBundleBuild { assetBundleName = bundleName, assetNames = prefabs.ToArray() };
        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
            stage,
            new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,
            BuildTarget.StandaloneWindows64);
        if (manifest == null)
        {
            throw new InvalidOperationException("the bundle build failed");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outFile));
        File.Copy(Path.Combine(stage, bundleName), outFile, true);
        Debug.Log("TRAIN_BUILD_OK " + prefabs.Count + " prefabs, " + new FileInfo(outFile).Length + " bytes -> " + outFile);
    }

    // ---- the json make.py writes (JsonUtility can't read its nested arrays) ---------------------
    private static float F(string s) => float.Parse(s.Trim(), CultureInfo.InvariantCulture);

    private static TrainInfo ParseInfo(string json)
    {
        var info = new TrainInfo
        {
            Name = JsonMaybe(json, "name").Trim('"'),
            Length = F(JsonMaybe(json, "length")),
            Width = F(JsonMaybe(json, "width")),
            Height = F(JsonMaybe(json, "height")),
            Lo = Vec(json, "lo"),
            Hi = Vec(json, "hi"),
            LiveryKind = (JsonMaybe(json, "livery_kind") ?? "\"\"").Trim('"'),
            Palette = (JsonMaybe(json, "palette") ?? "\"\"").Trim('"'),
            OddOk = int.Parse(JsonMaybe(json, "odd_ok") ?? "0"),
            Windows = int.Parse(JsonMaybe(json, "windows") ?? "0"),
            Panels = int.Parse(JsonMaybe(json, "panels") ?? "1"),
        };
        foreach (Match m in Regex.Matches(json, "\"z\":\\s*(-?[0-9.eE+-]+),\\s*\"kind\":\\s*\"(\\w+)\""))
        {
            info.Trucks.Add(new KeyValuePair<float, string>(F(m.Groups[1].Value), m.Groups[2].Value));
        }

        Match wrecks = Regex.Match(json, "\"wrecks\":\\s*\\[([^\\]]*)\\]");
        if (wrecks.Success)
        {
            foreach (Match w in Regex.Matches(wrecks.Groups[1].Value, "\"(\\w+)\""))
            {
                info.Wrecks.Add(w.Groups[1].Value);
            }
        }

        if (info.Trucks.Count != 2)
        {
            throw new InvalidDataException(info.Name + ": expected 2 trucks, got " + info.Trucks.Count);
        }

        return info;
    }

    private static Vector3 Vec(string json, string key)
    {
        Match m = Regex.Match(json, "\"" + key + "\":\\s*\\[\\s*([^,\\]]+),\\s*([^,\\]]+),\\s*([^,\\]]+)\\]");
        if (!m.Success)
        {
            throw new InvalidDataException("missing " + key);
        }

        return new Vector3(F(m.Groups[1].Value), F(m.Groups[2].Value), F(m.Groups[3].Value));
    }

    private static string JsonMaybe(string json, string key)
    {
        int at = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }

        at = json.IndexOf(':', at) + 1;
        int end = at;
        while (end < json.Length && ",}\n".IndexOf(json[end]) < 0)
        {
            end++;
        }

        return json.Substring(at, end - at).Trim();
    }

    // ---- the prefabs ---------------------------------------------------------------------------
    private static string MakeBlock(TrainInfo info, string variant, Model body, Model far, Dictionary<string, Model> loaded, string folder, out Bounds bounds)
    {
        string name = info.Name + variant + "Block";
        var go = new GameObject(name) { layer = BlockLayer, tag = "T_Block" };
        var car = new GameObject("Car") { layer = BlockLayer, tag = "T_Block" };
        car.transform.SetParent(go.transform, false);

        var close = new List<Renderer>();
        var away = new List<Renderer>();
        Renderer near = Renderer("body", body, car.transform).GetComponent<Renderer>();
        close.Add(near);
        if (far != null)
        {
            away.Add(Renderer("bodyFar", far, car.transform).GetComponent<Renderer>());
        }

        Colliders(go.transform, car.transform, body.Boxes, "collider");

        // the trucks: under the body, or left behind by a wreck
        var trucks = new List<Transform>();
        for (int i = 0; i < info.Trucks.Count; i++)
        {
            Model truck = loaded[TruckModel(info.Trucks[i].Value)];
            var holder = new GameObject("Truck" + i) { layer = BlockLayer, tag = "T_Block" };
            holder.transform.SetParent(go.transform, false);
            holder.transform.localPosition = new Vector3(0f, 0f, info.Trucks[i].Key);
            Renderer r = Renderer("mesh", truck, holder.transform).GetComponent<Renderer>();
            close.Add(r);
            away.Add(r);
            Colliders(go.transform, holder.transform, truck.Boxes, "collider");
            trucks.Add(holder.transform);
        }

        float bottom = info.Lo.y;   // the body's lowest point (the end sills, the brake gear)
        float height = info.Hi.y;
        float halfW = Mathf.Max(Mathf.Abs(info.Lo.x), Mathf.Abs(info.Hi.x));
        switch (variant)
        {
            case "Tipped":
            {
                // rolled onto its right (+x) side beside the track, the underframe toward the
                // rails; the floor's corner a little in the dirt. Rolling -90 about z puts the
                // body's +x side down and its roof out toward +x.
                car.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                float bodyFloor = Mathf.Max(bottom, 0.85f); // the side sill's foot, not the couplers
                car.transform.localPosition = new Vector3(-bodyFloor + 1.65f, halfW - 0.08f, 0f);
                // the trucks stay by the track, off the rails, one slewed round
                trucks[0].localPosition += new Vector3(-0.25f, -0.18f, 0.4f);
                trucks[0].localRotation = Quaternion.Euler(0f, 14f, 3f);
                trucks[1].localPosition += new Vector3(0.1f, -0.16f, -0.3f);
                trucks[1].localRotation = Quaternion.Euler(0f, -6f, -2f);
                break;
            }

            case "Derailed":
            {
                // leaning off the rails toward -x, its A end dragged off them and down
                trucks[0].localPosition += new Vector3(-0.55f, -0.3f, 0f);
                trucks[0].localRotation = Quaternion.Euler(0f, 12f, -4f);
                trucks[1].localRotation = Quaternion.Euler(0f, 2f, 0f);
                float dz = info.Trucks[0].Key - info.Trucks[1].Key;
                float pitch = Mathf.Atan2(0.3f, Mathf.Abs(dz)) * Mathf.Rad2Deg * Mathf.Sign(dz);
                car.transform.localPosition = new Vector3(-0.3f, -0.17f, 0f);
                car.transform.localRotation = Quaternion.Euler(pitch, 2.5f, 6f);
                break;
            }
        }

        Look(info, go.transform);
        LODGroup lods = go.AddComponent<LODGroup>();
        if (far != null)
        {
            lods.SetLODs(new[] { new LOD(0.06f, close.ToArray()), new LOD(0.012f, away.ToArray()) });
        }
        else
        {
            lods.SetLODs(new[] { new LOD(0.012f, close.ToArray()) });
        }

        lods.RecalculateBounds();
        go.AddComponent<UpdateLightOnAllMaterials>();

        bounds = new Bounds();
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = r.bounds; // the prefab root sits at the origin, so world is local here
            if (!any)
            {
                bounds = b;
                any = true;
            }
            else
            {
                bounds.Encapsulate(b);
            }
        }

        return Save(go, folder + "/" + name + ".prefab");
    }

    // Box colliders, each on a child under `parent` that points back at the root so a hit reaches
    // the block.
    private static void Colliders(Transform root, Transform parent, List<Bounds> boxes, string prefix)
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            var owner = new GameObject(prefix + i) { layer = BlockLayer, tag = "T_Block" };
            owner.transform.SetParent(parent, false);
            owner.AddComponent<RootTransformRefParent>().RootTransform = root;
            BoxCollider box = owner.AddComponent<BoxCollider>();
            box.center = boxes[i].center;
            box.size = boxes[i].size;
        }
    }

    // What the mod may vary on this car, as the names of CgLook's children (CarLook.cs).
    private static void Look(TrainInfo info, Transform parent)
    {
        var look = new GameObject("CgLook");
        look.transform.SetParent(parent, false);
        var names = new List<string> { "panels=" + info.Panels, "odd=" + info.OddOk, "windows=" + info.Windows, "wheels=1", "palette=" + info.Palette };
        if (liveryAtlas != null && info.LiveryKind != "" && LiveryCells.TryGetValue(info.LiveryKind, out string cells))
        {
            names.Add("livery=" + cells);
        }

        foreach (string n in names)
        {
            new GameObject(n).transform.SetParent(look.transform, false);
        }
    }

    private static GameObject Renderer(string name, Model model, Transform parent)
    {
        var go = new GameObject(name) { layer = BlockLayer, tag = "T_Block" };
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = model.Materials;
        return go;
    }

    private static Model LoadModel(string cgmPath, string folder, string name, Shader shader, Shader glassShader, TrainInfo info, Model shared)
    {
        var model = new Model();
        bool hasGlass;
        using (var reader = new BinaryReader(File.OpenRead(cgmPath)))
        {
            string magic = new string(reader.ReadChars(4));
            if (magic != "CGM2")
            {
                throw new InvalidDataException(cgmPath + " is not a CGM2 file");
            }

            int vertexCount = reader.ReadInt32();
            int opaqueCount = reader.ReadInt32();
            int glassCount = reader.ReadInt32();
            int boxCount = reader.ReadInt32();
            var positions = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var tangents = new Vector4[vertexCount];
            var uvs = new Vector2[vertexCount];
            var colors = new Color[vertexCount];
            var uv2 = new Vector2[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                tangents[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uvs[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                colors[i] = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uv2[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }

            var opaque = new int[opaqueCount];
            for (int i = 0; i < opaqueCount; i++)
            {
                opaque[i] = reader.ReadInt32();
            }

            var glass = new int[glassCount];
            for (int i = 0; i < glassCount; i++)
            {
                glass[i] = reader.ReadInt32();
            }

            hasGlass = glassCount > 0;
            var mesh = new Mesh { name = name };
            if (vertexCount > 65535)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;
            mesh.uv2 = uv2;
            mesh.colors = colors;
            mesh.subMeshCount = hasGlass ? 2 : 1;
            mesh.SetTriangles(opaque, 0);
            if (hasGlass)
            {
                mesh.SetTriangles(glass, 1);
            }

            mesh.RecalculateBounds();
            for (int i = 0; i < boxCount; i++)
            {
                var center = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var size = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                model.Boxes.Add(new Bounds(center, size));
            }

            MeshUtility.Optimize(mesh);
            AssetDatabase.CreateAsset(mesh, folder + "/" + name + "_mesh.asset");
            model.Mesh = mesh;
        }

        if (shared != null)
        {
            model.Materials = hasGlass ? shared.Materials : new[] { shared.Materials[0] };
            model.Boxes = shared.Boxes;
            return model;
        }

        var material = new Material(shader) { name = name };
        material.SetTexture("_MainTex", Texture(folder + "/" + name + "_d.png"));
        material.SetTexture("_Normal", Texture(folder + "/" + name + "_n.png"));
        material.SetTexture("_RMOM", Texture(folder + "/" + name + "_rmo.png"));
        material.SetTexture("_Wear", Texture(folder + "/" + name + "_w.png"));
        if (liveryAtlas != null && info != null && info.LiveryKind != "")
        {
            material.SetTexture("_Livery", liveryAtlas);
            material.SetVector("_LiveryGrid", new Vector4(liveryGrid.x, liveryGrid.y, liveryGrid.z, 0f));
        }

        AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
        if (hasGlass)
        {
            var glassMaterial = new Material(glassShader) { name = name + "Glass" };
            glassMaterial.SetTexture("_Wear", Texture(folder + "/" + name + "_w.png"));
            AssetDatabase.CreateAsset(glassMaterial, folder + "/" + name + "Glass.mat");
            model.Materials = new[] { material, glassMaterial };
        }
        else
        {
            model.Materials = new[] { material };
        }

        return model;
    }

    // ---- textures and settings (as CarBundle.cs) -----------------------------------------------
    private static void Settings()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(
            BuildTarget.StandaloneWindows64,
            new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore });
        var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        graphics.FindProperty("m_FogStripping").intValue = 1;
        graphics.FindProperty("m_FogKeepLinear").boolValue = true;
        graphics.FindProperty("m_FogKeepExp").boolValue = true;
        graphics.FindProperty("m_FogKeepExp2").boolValue = true;
        graphics.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    private static string ArgOr(string key, string fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, key);
        return at < 0 || at + 1 >= args.Length ? fallback : args[at + 1];
    }

    private static string Arg(string key)
    {
        string value = ArgOr(key, null);
        return value ?? throw new ArgumentException("missing " + key + " <value>");
    }

    private static byte[] Pack(string dir, string name, string r, string g, string b, string a)
    {
        Color32[] cr = Pixels(Path.Combine(dir, name + "_" + r + ".png"), out int width, out int height);
        Color32[] cg = Pixels(Path.Combine(dir, name + "_" + g + ".png"), out _, out _);
        Color32[] cb = Pixels(Path.Combine(dir, name + "_" + b + ".png"), out _, out _);
        string alphaPath = Path.Combine(dir, name + "_" + a + ".png");
        Color32[] ca = File.Exists(alphaPath) ? Pixels(alphaPath, out _, out _) : null;
        if (cg.Length != cr.Length || cb.Length != cr.Length || (ca != null && ca.Length != cr.Length))
        {
            throw new InvalidDataException(name + ": the " + r + ", " + g + ", " + b + " and " + a + " bakes differ in size");
        }

        var packed = new Color32[cr.Length];
        for (int i = 0; i < packed.Length; i++)
        {
            packed[i] = new Color32(cr[i].r, cg[i].r, cb[i].r, ca != null ? ca[i].r : (byte)0);
        }

        return Encode(packed, width, height);
    }

    private static byte[] PackWear(string dir, string name)
    {
        Color32[] wear = Pixels(Path.Combine(dir, name + "_wear.png"), out int width, out int height);
        string glowPath = Path.Combine(dir, name + "_glow.png");
        Color32[] glow = File.Exists(glowPath) ? Pixels(glowPath, out _, out _) : null;
        var packed = new Color32[wear.Length];
        for (int i = 0; i < packed.Length; i++)
        {
            packed[i] = new Color32(wear[i].r, wear[i].g, wear[i].b, glow != null && glow.Length == wear.Length ? glow[i].r : (byte)0);
        }

        return Encode(packed, width, height);
    }

    private static Color32[] Pixels(string path, out int width, out int height)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        if (!texture.LoadImage(File.ReadAllBytes(path)))
        {
            throw new InvalidDataException("cannot read " + path);
        }

        width = texture.width;
        height = texture.height;
        Color32[] pixels = texture.GetPixels32();
        UnityEngine.Object.DestroyImmediate(texture);
        return pixels;
    }

    private static byte[] Encode(Color32[] pixels, int width, int height)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        texture.SetPixels32(pixels);
        byte[] png = texture.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(texture);
        return png;
    }

    private static string Save(GameObject go, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(go, path, out bool saved);
        UnityEngine.Object.DestroyImmediate(go);
        if (!saved)
        {
            throw new InvalidOperationException("could not save " + path);
        }

        return path;
    }

    private static Texture2D Texture(string path)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            throw new FileNotFoundException("texture was not imported", path);
        }

        return texture;
    }
}

/// <summary>How the train textures are compressed, picked by the end of the file name.</summary>
public class TrainTextures : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Trains/", StringComparison.Ordinal))
        {
            return;
        }

        var importer = (TextureImporter)assetImporter;
        string name = Path.GetFileNameWithoutExtension(assetPath);
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.isReadable = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        var standalone = new TextureImporterPlatformSettings
        {
            name = "Standalone",
            overridden = true,
            maxTextureSize = 4096,
            compressionQuality = 100,
        };
        if (name.EndsWith("_n", StringComparison.Ordinal))
        {
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.textureType = TextureImporterType.NormalMap;
            standalone.format = TextureImporterFormat.BC5;
        }
        else if (name == "liveries")
        {
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            standalone.format = TextureImporterFormat.DXT5;
        }
        else if (name.EndsWith("_rmo", StringComparison.Ordinal) || name.EndsWith("_w", StringComparison.Ordinal))
        {
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            standalone.format = TextureImporterFormat.BC7;
        }
        else
        {
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.sRGBTexture = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            standalone.format = TextureImporterFormat.DXT1;
        }

        importer.SetPlatformTextureSettings(standalone);
    }
}
