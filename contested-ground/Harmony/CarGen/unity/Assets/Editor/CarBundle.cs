using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Turns the baked cars into two prefabs each and packs them into one asset bundle:
///
/// - &lt;name&gt;Block, the car standing by the road: a block model like the game's own props
///   (TerrainCollision layer, T_Block tag, box colliders), with its four wheels and a flat-tyre
///   copy of each (Wheel0..3 and Wheel0Flat..3Flat, which the mod switches per car).
/// - &lt;name&gt;, the car you drive: laid out like the game's VTruck4x4P, which is what
///   EntityVehicle reads. Physics (Rigidbody, WheelCollider Wheel0..3, box colliders) and
///   GameObject (the entity's model) holding M (body, SteeringWheel, HeadLights/Lights) and the
///   visible Wheel0..3 the game spins and steers.
///
///   Unity -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod CarBundle.Build
///         -cgSource &lt;bakes&gt; -cgOut &lt;bundle file&gt; -cgBundle &lt;name&gt; -cgCars &lt;a,b,...&gt;
///
/// &lt;bakes&gt; has one folder per model as make.py writes them, including cgCarWheel and
/// cgCarSteer, which every car uses. Wheel order is the game's: front left, front right, rear
/// left, rear right (left is -x; the car faces +z).
/// </summary>
public static class CarBundle
{
    private const string Root = "Assets/Cars";
    private const string ShaderName = "ContestedGround/Car";
    private const int BlockLayer = 16; // TerrainCollision
    private const int PhysicsLayer = 21; // Physics, what the game's vehicles use
    private const string WheelName = "cgCarWheel";
    private const string SteerName = "cgCarSteer";
    private const float WheelModelRadius = 0.33f;
    private const float WheelModelWidth = 0.22f;

    [Serializable]
    private class Seat
    {
        public float[] pos;
        public string kind;
    }

    [Serializable]
    private class CarInfo
    {
        public string name;
        public float length;
        public float width;
        public float wheel_r;
        public float wheel_w;
        public float[][] wheels;
        public float[] steer;
        public float steer_tilt;
        public float[][] head;
        public float[][] tail;
        public float roof;
        public float mass = 1400;
    }

    private class Model
    {
        public Mesh Mesh;
        public Material Material;
        public List<Bounds> Boxes = new List<Bounds>();
    }

    public static void Build()
    {
        try
        {
            Run();
        }
        catch (Exception e)
        {
            Debug.LogError("CAR_BUILD_FAILED " + e);
            EditorApplication.Exit(1);
        }
    }

    private static void Run()
    {
        string source = Path.GetFullPath(Arg("-cgSource"));
        string outFile = Path.GetFullPath(Arg("-cgOut"));
        string bundleName = Arg("-cgBundle");
        var cars = new List<string>(Arg("-cgCars").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        cars.Sort(StringComparer.Ordinal);
        Settings();

        if (AssetDatabase.IsValidFolder(Root))
        {
            AssetDatabase.DeleteAsset(Root);
        }

        AssetDatabase.CreateFolder("Assets", "Cars");
        var models = new List<string>(cars) { WheelName, SteerName };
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
            File.WriteAllBytes(dst + "/" + name + "_rmo.png", PackRmo(src, name));
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            throw new InvalidOperationException("shader " + ShaderName + " not found");
        }

        var loaded = new Dictionary<string, Model>();
        foreach (string name in models)
        {
            loaded[name] = LoadModel(Path.Combine(source, name, name + ".cgm"), Root + "/" + name, name, shader);
        }

        var prefabs = new List<string>();
        foreach (string name in cars)
        {
            string json = File.ReadAllText(Path.Combine(source, name, name + ".car.json"));
            CarInfo info = ParseInfo(json);
            prefabs.Add(MakeBlock(info, loaded[name], loaded[WheelName], Root + "/" + name));
            prefabs.Add(MakeVehicle(info, loaded[name], loaded[WheelName], loaded[SteerName], Root + "/" + name));
        }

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
        Debug.Log("CAR_BUILD_OK " + prefabs.Count + " prefabs, " + new FileInfo(outFile).Length + " bytes -> " + outFile);
    }

    // JsonUtility can't read nested arrays, so the few fields are pulled out by hand.
    private static CarInfo ParseInfo(string json)
    {
        var info = new CarInfo
        {
            name = JsonString(json, "name"),
            length = JsonNumber(json, "length"),
            width = JsonNumber(json, "width"),
            wheel_r = JsonNumber(json, "wheel_r"),
            wheel_w = JsonNumber(json, "wheel_w"),
            wheels = JsonVectors(json, "wheels"),
            steer = JsonVectors(json, "steer", true)[0],
            steer_tilt = JsonNumber(json, "steer_tilt"),
            head = JsonVectors(json, "head"),
            tail = JsonVectors(json, "tail"),
            roof = JsonNumber(json, "roof"),
        };
        string mass = JsonMaybe(json, "mass");
        if (mass != null)
        {
            info.mass = float.Parse(mass, System.Globalization.CultureInfo.InvariantCulture);
        }

        if (info.wheels.Length != 4)
        {
            throw new InvalidDataException(info.name + ": expected 4 wheels, got " + info.wheels.Length);
        }

        return info;
    }

    private static int ValueStart(string json, string key)
    {
        int at = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
        if (at < 0)
        {
            return -1;
        }

        return json.IndexOf(':', at) + 1;
    }

    private static string JsonMaybe(string json, string key)
    {
        int at = ValueStart(json, key);
        if (at <= 0)
        {
            return null;
        }

        int end = at;
        while (end < json.Length && ",}\n".IndexOf(json[end]) < 0)
        {
            end++;
        }

        return json.Substring(at, end - at).Trim();
    }

    private static string JsonString(string json, string key)
    {
        string raw = JsonMaybe(json, key) ?? throw new InvalidDataException("missing " + key);
        return raw.Trim('"');
    }

    private static float JsonNumber(string json, string key)
    {
        string raw = JsonMaybe(json, key) ?? throw new InvalidDataException("missing " + key);
        return float.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static float[][] JsonVectors(string json, string key, bool single = false)
    {
        int at = ValueStart(json, key);
        if (at <= 0)
        {
            throw new InvalidDataException("missing " + key);
        }

        int open = json.IndexOf('[', at);
        int depth = 0;
        int end = open;
        for (; end < json.Length; end++)
        {
            if (json[end] == '[')
            {
                depth++;
            }
            else if (json[end] == ']' && --depth == 0)
            {
                break;
            }
        }

        string body = json.Substring(open, end - open + 1);
        var result = new List<float[]>();
        var nums = new List<float>();
        var token = new System.Text.StringBuilder();
        int level = 0;
        foreach (char ch in body)
        {
            if (ch == '[')
            {
                level++;
                nums.Clear();
            }
            else if (ch == ']' || ch == ',')
            {
                if (token.Length > 0)
                {
                    nums.Add(float.Parse(token.ToString(), System.Globalization.CultureInfo.InvariantCulture));
                    token.Clear();
                }

                if (ch == ']')
                {
                    if ((single && level == 1) || (!single && level == 2))
                    {
                        result.Add(nums.ToArray());
                    }

                    level--;
                }
            }
            else if (!char.IsWhiteSpace(ch))
            {
                token.Append(ch);
            }
        }

        return result.ToArray();
    }

    private static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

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

    private static string Arg(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, key);
        if (at < 0 || at + 1 >= args.Length)
        {
            throw new ArgumentException("missing " + key + " <value>");
        }

        return args[at + 1];
    }

    // Roughness, metallic, occlusion and (cars only) the paint mask into one RGBA image.
    private static byte[] PackRmo(string dir, string name)
    {
        Color32[] rough = Pixels(Path.Combine(dir, name + "_rough.png"), out int width, out int height);
        Color32[] metal = Pixels(Path.Combine(dir, name + "_metal.png"), out _, out _);
        Color32[] ao = Pixels(Path.Combine(dir, name + "_ao.png"), out _, out _);
        string paintPath = Path.Combine(dir, name + "_paint.png");
        Color32[] paint = File.Exists(paintPath) ? Pixels(paintPath, out _, out _) : null;
        if (metal.Length != rough.Length || ao.Length != rough.Length || (paint != null && paint.Length != rough.Length))
        {
            throw new InvalidDataException(name + ": the roughness, metallic, occlusion and paint bakes differ in size");
        }

        var packed = new Color32[rough.Length];
        for (int i = 0; i < packed.Length; i++)
        {
            packed[i] = new Color32(rough[i].r, metal[i].r, ao[i].r, paint != null ? paint[i].r : (byte)0);
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        texture.SetPixels32(packed);
        byte[] png = texture.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(texture);
        return png;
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

    private static Model LoadModel(string cgmPath, string folder, string name, Shader shader)
    {
        var model = new Model();
        using (var reader = new BinaryReader(File.OpenRead(cgmPath)))
        {
            if (new string(reader.ReadChars(4)) != "CGM1")
            {
                throw new InvalidDataException(cgmPath + " is not a CGM1 file");
            }

            int vertexCount = reader.ReadInt32();
            int indexCount = reader.ReadInt32();
            int boxCount = reader.ReadInt32();
            var positions = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            var tangents = new Vector4[vertexCount];
            var uvs = new Vector2[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                tangents[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uvs[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }

            var indices = new int[indexCount];
            for (int i = 0; i < indexCount; i++)
            {
                indices[i] = reader.ReadInt32();
            }

            var mesh = new Mesh { name = name };
            if (vertexCount > 65535)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;
            mesh.triangles = indices;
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

        var material = new Material(shader) { name = name };
        material.SetTexture("_MainTex", Texture(folder + "/" + name + "_d.png"));
        material.SetTexture("_Normal", Texture(folder + "/" + name + "_n.png"));
        material.SetTexture("_RMOM", Texture(folder + "/" + name + "_rmo.png"));
        AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
        model.Material = material;
        return model;
    }

    private static GameObject Renderer(string name, Model model, Transform parent, int layer, string tag = null)
    {
        var go = new GameObject(name) { layer = layer };
        if (tag != null)
        {
            go.tag = tag;
        }

        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = model.Mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = model.Material;
        return go;
    }

    // A wheel model at a wheel position: scaled to the car's tyre, mirrored on the right (+x).
    private static GameObject Wheel(string name, CarInfo info, int i, Model wheel, Transform parent, int layer, string tag, bool flat)
    {
        var holder = new GameObject(name) { layer = layer };
        holder.transform.SetParent(parent, false);
        Vector3 pos = V(info.wheels[i]);
        float s = info.wheel_r / WheelModelRadius;
        float sx = info.wheel_w / WheelModelWidth * (pos.x > 0 ? -1 : 1);
        if (flat)
        {
            // a flat tyre: the rim sits low and the tyre spreads where it meets the ground
            holder.transform.localPosition = new Vector3(pos.x, pos.y - info.wheel_r * 0.3f, pos.z);
            holder.transform.localScale = new Vector3(sx * 1.1f, s * 0.7f, s * 1.08f);
        }
        else
        {
            holder.transform.localPosition = pos;
            holder.transform.localScale = new Vector3(sx, s, s);
        }

        Renderer("mesh", wheel, holder.transform, layer, tag);
        return holder;
    }

    private static string MakeBlock(CarInfo info, Model body, Model wheel, string folder)
    {
        string name = info.name + "Block";
        var go = new GameObject(name) { layer = BlockLayer, tag = "T_Block" };
        var renderers = new List<Renderer>();
        renderers.Add(Renderer("body", body, go.transform, BlockLayer, "T_Block").GetComponent<Renderer>());
        for (int i = 0; i < 4; i++)
        {
            renderers.Add(Wheel("Wheel" + i, info, i, wheel, go.transform, BlockLayer, "T_Block", false).GetComponentInChildren<Renderer>());
            GameObject flat = Wheel("Wheel" + i + "Flat", info, i, wheel, go.transform, BlockLayer, "T_Block", true);
            renderers.Add(flat.GetComponentInChildren<Renderer>());
            flat.SetActive(false);
        }

        // Colliders: the body's boxes, each on a child that points back at the root so a hit
        // reaches the block.
        for (int i = 0; i < body.Boxes.Count; i++)
        {
            var owner = new GameObject("collider" + i) { layer = BlockLayer, tag = "T_Block" };
            owner.transform.SetParent(go.transform, false);
            owner.AddComponent<RootTransformRefParent>().RootTransform = go.transform;
            BoxCollider box = owner.AddComponent<BoxCollider>();
            box.center = body.Boxes[i].center;
            box.size = body.Boxes[i].size;
        }

        LODGroup lods = go.AddComponent<LODGroup>();
        lods.SetLODs(new[] { new LOD(0.02f, renderers.ToArray()) });
        lods.RecalculateBounds();
        go.AddComponent<UpdateLightOnAllMaterials>();
        return Save(go, folder + "/" + name + ".prefab");
    }

    private static string MakeVehicle(CarInfo info, Model body, Model wheel, Model steer, string folder)
    {
        var root = new GameObject(info.name);

        // ---- physics -------------------------------------------------------------------
        var physics = new GameObject("Physics") { layer = PhysicsLayer };
        physics.transform.SetParent(root.transform, false);
        Rigidbody rb = physics.AddComponent<Rigidbody>();
        rb.mass = info.mass;
        rb.drag = 0.05f;
        rb.angularDrag = 0.05f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        float springPerKg = 15000f / 2400f;
        float damperPerKg = 2000f / 2400f;
        float travel = Mathf.Clamp(info.wheel_r * 0.85f, 0.25f, 0.4f);
        for (int i = 0; i < 4; i++)
        {
            Vector3 pos = V(info.wheels[i]);
            var w = new GameObject("Wheel" + i) { layer = PhysicsLayer };
            w.transform.SetParent(physics.transform, false);
            // The collider hangs from above the wheel; at rest, loaded, the tyre is about where the
            // model has it (the game's 4x4: 0.14 m above, 0.43 m of travel).
            w.transform.localPosition = new Vector3(pos.x, pos.y + travel * 0.36f, pos.z);
            WheelCollider wc = w.AddComponent<WheelCollider>();
            wc.radius = info.wheel_r;
            wc.suspensionDistance = travel;
            wc.mass = 30f + info.wheel_r * 40f;
            wc.wheelDampingRate = 0.7f;
            wc.suspensionSpring = new JointSpring { spring = springPerKg * info.mass, damper = damperPerKg * info.mass, targetPosition = 0.5f };
            wc.forwardFriction = new WheelFrictionCurve { extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.5f, stiffness = 1.8f };
            wc.sidewaysFriction = new WheelFrictionCurve { extremumSlip = 0.2f, extremumValue = 1f, asymptoteSlip = 0.75f, asymptoteValue = 0.75f, stiffness = i < 2 ? 1.8f : 1.7f };
        }

        for (int i = 0; i < body.Boxes.Count; i++)
        {
            var c = new GameObject("Box" + i) { layer = PhysicsLayer };
            c.transform.SetParent(physics.transform, false);
            BoxCollider box = c.AddComponent<BoxCollider>();
            Bounds b = body.Boxes[i];
            if (i == 0)
            {
                // keep the body box off the ground so it never drags: start it at half the tyre
                float bottom = Mathf.Max(b.min.y, info.wheel_r * 0.9f);
                b.SetMinMax(new Vector3(b.min.x, bottom, b.min.z), b.max);
            }

            box.center = b.center;
            box.size = b.size;
        }

        // ---- model ---------------------------------------------------------------------
        var model = new GameObject("GameObject") { tag = "E_Car" };
        model.transform.SetParent(root.transform, false);
        model.AddComponent<UpdateLightOnAllMaterials>();
        var m = new GameObject("M");
        m.transform.SetParent(model.transform, false);
        Renderer("body", body, m.transform, 0, "LOD");

        var steering = new GameObject("SteeringWheel");
        steering.transform.SetParent(m.transform, false);
        steering.transform.localPosition = V(info.steer);
        // the wheel's face leans back toward the driver; the game turns it about its local z
        steering.transform.localRotation = Quaternion.Euler(90f - info.steer_tilt, 0f, 0f);
        Renderer("mesh", steer, steering.transform, 0);

        var headlights = new GameObject("HeadLights");
        headlights.transform.SetParent(m.transform, false);
        var lights = new GameObject("Lights");
        lights.transform.SetParent(headlights.transform, false);
        foreach (float[] p in info.head)
        {
            var spot = new GameObject("Spot") { layer = 0 };
            spot.transform.SetParent(lights.transform, false);
            spot.transform.localPosition = V(p);
            spot.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            Light light = spot.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 40f;
            light.spotAngle = 70f;
            light.intensity = 0.45f;
            light.shadows = LightShadows.None;
        }

        lights.SetActive(false);
        for (int i = 0; i < 4; i++)
        {
            Wheel("Wheel" + i, info, i, wheel, model.transform, 0, "LOD", false);
        }

        return Save(root, folder + "/" + info.name + ".prefab");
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

/// <summary>How the car textures are compressed, picked by the end of the file name.</summary>
public class CarTextures : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Cars/", StringComparison.Ordinal))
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
        else if (name.EndsWith("_rmo", StringComparison.Ordinal))
        {
            // the alpha is the paint mask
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
