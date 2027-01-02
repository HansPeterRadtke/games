using System;
using System.IO;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

[StructLayout(LayoutKind.Sequential)]
public struct GameCorePlayerState
{
    public double x, y, z, yaw, velocity_x, velocity_y, velocity_z;
    public int grounded;
}

public sealed class SharedCoreNativeBridge : MonoBehaviour
{
    private const string Lib = "GameCore";
    [DllImport(Lib)] private static extern IntPtr gamecore_create();
    [DllImport(Lib)] private static extern int gamecore_world_box(int index, [Out] double[] sixValues, int capacity);
    [DllImport(Lib)] private static extern int gamecore_world_artifact([Out] double[] xyz, int capacity);
    [DllImport(Lib)] private static extern int gamecore_presentation_box_count();
    [DllImport(Lib, CharSet = CharSet.Ansi)] private static extern int gamecore_presentation_box(int index, StringBuilder name, int nameCapacity, [Out] double[] centerSize, int valuesCapacity);
    [DllImport(Lib)] private static extern void gamecore_destroy(IntPtr handle);
    [DllImport(Lib)] private static extern void gamecore_move(IntPtr handle, double x, double z, ulong sequence);
    [DllImport(Lib)] private static extern void gamecore_jump(IntPtr handle, ulong sequence);
    [DllImport(Lib)] private static extern int gamecore_interact(IntPtr handle, uint id);
    [DllImport(Lib)] private static extern int gamecore_interactable_activated(IntPtr handle, uint id);
    [DllImport(Lib)] private static extern double gamecore_artifact_interaction_radius(IntPtr handle);
    [DllImport(Lib)] private static extern void gamecore_step(IntPtr handle);
    [DllImport(Lib)] private static extern int gamecore_player_state(IntPtr handle, out GameCorePlayerState state);
    [DllImport(Lib)] private static extern int gamecore_snapshot_size(IntPtr handle);
    [DllImport(Lib)] private static extern int gamecore_snapshot_copy(IntPtr handle, byte[] destination, int capacity);
    [DllImport(Lib)] private static extern int gamecore_snapshot_load(IntPtr handle, byte[] source, int length);

    private IntPtr world;
    private ulong sequence;
    private float accumulator;
    private bool jumpQueued;
    private bool smokeMode;
    private const float Tick = 1f / 60f;
    private Transform playerVisual;
    private Transform cameraTransform;
    private Transform artifactVisual;
    private string message = "WASD move  Space jump  E interact  F5 save  F9 load";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<SharedCoreNativeBridge>() != null) return;
        new GameObject("SharedCoreGame").AddComponent<SharedCoreNativeBridge>();
    }

    public static bool RunContract()
    {
        // Match the native C ABI world-slice acceptance rather than assuming a
        // short jump clears the fence and reaches the distant artifact.
        var handle = gamecore_create();
        if (handle == IntPtr.Zero) throw new Exception("native core create failed");
        try
        {
            var start = ReadPlayerState(handle);
            ulong seq = 0;
            for (int tick = 0; tick < 720; tick++)
            {
                var z = (tick > 300 && tick < 480) ? 0.35 : 0.0;
                gamecore_move(handle, 1, z, ++seq);
                if (tick == 90 || tick == 330) gamecore_jump(handle, ++seq);
                gamecore_step(handle);
            }
            var reached = ReadPlayerState(handle);
            if (reached.x < 3.0 || reached.x <= start.x + 5.0)
                throw new Exception("native workshop traversal failed");
            if (gamecore_interact(handle, 42) != 1 || gamecore_interactable_activated(handle, 42) != 1)
                throw new Exception("native artifact interaction failed");
            var size = gamecore_snapshot_size(handle);
            if (size <= 0 || size > 16 * 1024 * 1024)
                throw new Exception("native snapshot size invalid");
            var bytes = new byte[size];
            if (gamecore_snapshot_copy(handle, bytes, size) != size)
                throw new Exception("native snapshot copy failed");
            for (int i = 0; i < 30; i++)
            {
                gamecore_move(handle, -1, 0, ++seq);
                gamecore_step(handle);
            }
            if (Math.Abs(ReadPlayerState(handle).x - reached.x) < 0.01)
                throw new Exception("native post-save movement failed");
            if (gamecore_snapshot_load(handle, bytes, size) != 1)
                throw new Exception("native snapshot restore failed");
            var restored = ReadPlayerState(handle);
            if (Math.Abs(restored.x - reached.x) > 0.000001 ||
                Math.Abs(restored.y - reached.y) > 0.000001 ||
                Math.Abs(restored.z - reached.z) > 0.000001 ||
                gamecore_interactable_activated(handle, 42) != 1)
                throw new Exception("native restored world state diverged");
            Debug.Log("PASS Unity shared native core: traversed=1 interacted=1 saved=1 loaded=1");
            return true;
        }
        finally { gamecore_destroy(handle); }
    }

    private void Start()
    {
        world = gamecore_create();
        if (world == IntPtr.Zero) throw new Exception("Could not create shared game world.");
        CreateEnvironment();
        SyncVisuals();
        smokeMode = Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "--world-slice-smoke");
        if (smokeMode) StartCoroutine(RunPlayerSmoke());
    }

    private IEnumerator RunPlayerSmoke()
    {
        yield return null;
        try
        {
            if (GameObject.Find("Ground") == null || GameObject.Find("Fence") == null ||
                GameObject.Find("Workshop") == null || GameObject.Find("Workbench") == null ||
                GameObject.Find("InteractableArtifact") == null || playerVisual == null ||
                cameraTransform == null || cameraTransform.GetComponent<Camera>() == null)
                throw new Exception("Required world-slice visuals or camera missing");
            // Exercise the same native world that drives the visible player, not a
            // separate throwaway contract world.
            var startState = ReadPlayerState(world);
            var startX = startState.x;
            for (int tick = 0; tick < 720; tick++)
            {
                var z = (tick > 300 && tick < 480) ? 0.35 : 0.0;
                gamecore_move(world, 1, z, ++sequence);
                if (tick == 90 || tick == 330) gamecore_jump(world, ++sequence);
                gamecore_step(world);
                if (tick % 60 == 0) SyncVisuals();
            }
            SyncVisuals();
            var reachedState = ReadPlayerState(world);
            var reachedX = reachedState.x;
            if (reachedX < 3.0 || reachedX <= startX + 5.0)
                throw new Exception("Visible player did not traverse the workshop");
            if (Math.Abs(playerVisual.position.x - reachedX) > 0.001f)
                throw new Exception("Visible player transform diverged from native world");
            if (gamecore_interact(world, 42) != 1)
                throw new Exception("Player failed to collect artifact");
            SyncArtifactVisual();
            if (artifactVisual.gameObject.activeSelf)
                throw new Exception("Collected artifact remains visible");
            if (!Save()) throw new Exception("World-slice save failed");
            var savedState = ReadPlayerState(world);
            for (int i = 0; i < 30; i++) { gamecore_move(world, -1, 0, ++sequence); gamecore_step(world); }
            if (Math.Abs(ReadPlayerState(world).x - savedState.x) < 0.01)
                throw new Exception("Post-save movement did not change state");
            if (!Load()) throw new Exception("World-slice load failed");
            var restoredState = ReadPlayerState(world);
            if (Math.Abs(restoredState.x - savedState.x) > 0.000001 ||
                Math.Abs(restoredState.y - savedState.y) > 0.000001 ||
                Math.Abs(restoredState.z - savedState.z) > 0.000001 ||
                Math.Abs(restoredState.yaw - savedState.yaw) > 0.000001 ||
                Math.Abs(restoredState.velocity_x - savedState.velocity_x) > 0.000001 ||
                Math.Abs(restoredState.velocity_y - savedState.velocity_y) > 0.000001 ||
                Math.Abs(restoredState.velocity_z - savedState.velocity_z) > 0.000001 ||
                restoredState.grounded != savedState.grounded)
                throw new Exception("Player position and motion not restored from file");
            if (gamecore_interactable_activated(world, 42) != 1)
                throw new Exception("Collected artifact not restored from file");
            if (artifactVisual.gameObject.activeSelf)
                throw new Exception("Restored artifact visibility diverged from native world");
            // The smoke traversal runs in one frame, so ordinary time-based camera
            // smoothing cannot catch up before the proof screenshot. Place the
            // camera deterministically at the restored player state first.
            SyncVisuals();
            SnapCameraToPlayer();
            if (Vector3.Distance(cameraTransform.position, playerVisual.position + new Vector3(-5, 3, -6)) > 0.001f)
                throw new Exception("Smoke camera did not follow restored player");
            var screenshot = Path.Combine(Application.persistentDataPath, "world-slice-proof.png");
            if (File.Exists(screenshot)) File.Delete(screenshot);
            ScreenCapture.CaptureScreenshot(screenshot);
            StartCoroutine(CompleteSmokeAfterScreenshot(screenshot));
        }
        catch (Exception ex)
        {
            Debug.LogError("WORLD_SLICE_PLAYER_FAIL " + ex);
            Application.Quit(1);
        }
    }

    private IEnumerator CompleteSmokeAfterScreenshot(string screenshot)
    {
        // ScreenCapture writes asynchronously; require actual image bytes before PASS.
        for (int i = 0; i < 120 && (!File.Exists(screenshot) || new FileInfo(screenshot).Length < 1024); i++)
            yield return null;
        if (!File.Exists(screenshot) || new FileInfo(screenshot).Length < 1024)
        {
            Debug.LogError("WORLD_SLICE_PLAYER_FAIL screenshot missing or empty: " + screenshot);
            Application.Quit(1);
            yield break;
        }
        // File existence alone is insufficient proof: require a PNG signature,
        // IHDR chunk and nonzero image dimensions before declaring PASS.
        byte[] header;
        try
        {
            using (var stream = File.OpenRead(screenshot))
            {
                header = new byte[24];
                if (stream.Read(header, 0, header.Length) != header.Length)
                    throw new IOException("PNG header truncated");
            }
        }
        catch (IOException ex)
        {
            Debug.LogError("WORLD_SLICE_PLAYER_FAIL screenshot unreadable: " + ex);
            Application.Quit(1);
            yield break;
        }
        byte[] pngMagic = { 137, 80, 78, 71, 13, 10, 26, 10 };
        bool png = true;
        for (int i = 0; i < pngMagic.Length; i++) png &= header[i] == pngMagic[i];
        png &= header[12] == (byte)'I' && header[13] == (byte)'H' &&
               header[14] == (byte)'D' && header[15] == (byte)'R';
        int width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
        int height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
        if (!png || width <= 0 || height <= 0)
        {
            Debug.LogError("WORLD_SLICE_PLAYER_FAIL screenshot invalid PNG header: " + screenshot);
            Application.Quit(1);
            yield break;
        }
        Debug.Log("WORLD_SLICE_PLAYER_PASS visuals=1 camera=1 traversed=1 interacted=1 saved=1 loaded=1 screenshot=" + screenshot);
        Application.Quit(0);
    }

    private static GameObject Primitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.position = position;
        go.transform.localScale = scale;
        var renderer = go.GetComponent<Renderer>();
        // An installed but unsupported URP shader must not shadow the built-in
        // pipeline. Select the first shader that this actual player can render.
        Shader shader = null;
        foreach (var candidate in new[] {
            "Universal Render Pipeline/Lit", "Standard", "Unlit/Color"
        })
        {
            var found = Shader.Find(candidate);
            if (found != null && found.isSupported) { shader = found; break; }
        }
        if (shader == null)
            throw new Exception("No supported shader for procedural workshop visuals");
        // Preserve simple first-party materials, but use the active pipeline's
        // physically based surface controls where the shader supports them.
        var material = new Material(shader);
        material.color = color;
        bool metal = name.StartsWith("NorthFrame_", StringComparison.Ordinal) ||
                     name.StartsWith("SouthFrame_", StringComparison.Ordinal) ||
                     name.StartsWith("ShelfUpright_", StringComparison.Ordinal) ||
                     name.StartsWith("SideRail", StringComparison.Ordinal) ||
                     name.StartsWith("EndRail", StringComparison.Ordinal);
        float metallic = metal ? .65f : 0f;
        float smoothness = metal ? .48f : .16f;
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        renderer.material = material;
        return go;
    }

    private static Vector3 CoreBoxCenter(int index)
    {
        var b = new double[6];
        if (gamecore_world_box(index, b, b.Length) != 1)
            throw new Exception("Shared core world box query failed: " + index);
        return new Vector3((float)((b[0]+b[3])*.5), (float)((b[1]+b[4])*.5), (float)((b[2]+b[5])*.5));
    }

    private static Vector3 CoreBoxSize(int index)
    {
        var b = new double[6];
        if (gamecore_world_box(index, b, b.Length) != 1)
            throw new Exception("Shared core world box query failed: " + index);
        return new Vector3((float)(b[3]-b[0]), (float)(b[4]-b[1]), (float)(b[5]-b[2]));
    }

    // First-party procedural presentation detail. These are deliberately visual-only:
    // the shared C++ world remains the sole authority for collisions and interaction.
    private static void Decoration(string name, Vector3 position, Vector3 scale, Color color)
    {
        var item = Primitive(PrimitiveType.Cube, name, position, scale, color);
        var collider = item.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
    }

    private static Color PresentationColor(string name)
    {
        if (name.StartsWith("FloorSlab_", StringComparison.Ordinal))
        {
            int index = int.Parse(name.Substring("FloorSlab_".Length));
            if (index % 3 == 0) return new Color(.31f, .34f, .32f);
            if (index % 3 == 1) return new Color(.35f, .37f, .34f);
            return new Color(.33f, .36f, .33f);
        }
        if (name == "SafetyStripe") return new Color(.83f, .55f, .08f);
        if (name == "WorkbenchTop" || name.StartsWith("WorkshopShelf_", StringComparison.Ordinal))
            return new Color(.30f, .24f, .19f);
        if (name.StartsWith("WorkbenchLeg_", StringComparison.Ordinal))
            return new Color(.20f, .16f, .12f);
        if (name.StartsWith("WorkbenchApron", StringComparison.Ordinal))
            return new Color(.22f, .17f, .13f);
        if (name.StartsWith("ShelfUpright_", StringComparison.Ordinal) || name == "ShelfBackBrace")
            return new Color(.17f, .21f, .24f);
        if (name.StartsWith("SideRail", StringComparison.Ordinal) ||
            name.StartsWith("EndRail", StringComparison.Ordinal))
            return name.EndsWith("Top", StringComparison.Ordinal)
                ? new Color(.18f, .22f, .25f) : new Color(.24f, .27f, .29f);
        return new Color(.16f, .20f, .23f); // vertical steel framing
    }

    private void CreateWorkshopDetail()
    {
        // Both engines consume the same neutral-space table from the portable
        // core. Only material presentation remains engine-specific.
        int count = gamecore_presentation_box_count();
        if (count <= 0 || count > 256)
            throw new Exception("Shared workshop presentation table count invalid: " + count);
        var values = new double[6];
        for (int i = 0; i < count; i++)
        {
            var name = new StringBuilder(64);
            if (gamecore_presentation_box(i, name, name.Capacity, values, values.Length) != 1)
                throw new Exception("Shared workshop presentation query failed: " + i);
            Decoration(name.ToString(),
                new Vector3((float)values[0], (float)values[1], (float)values[2]),
                new Vector3((float)values[3], (float)values[4], (float)values[5]),
                PresentationColor(name.ToString()));
        }
        var taskLight = new GameObject("WorkbenchTaskLight");
        taskLight.transform.position = new Vector3(3.5f, 2.7f, -.7f);
        var light = taskLight.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 5f;
        light.intensity = 2.1f;
        light.color = new Color(1f, .82f, .62f);
        light.shadows = LightShadows.Soft;
        light.shadowStrength = .75f;
    }

    private void CreateEnvironment()
    {
        Primitive(PrimitiveType.Cube, "Ground", CoreBoxCenter(0), CoreBoxSize(0), new Color(.28f,.32f,.27f));
        Primitive(PrimitiveType.Cube, "Fence", CoreBoxCenter(1), CoreBoxSize(1), new Color(.34f,.25f,.16f));
        // Preserve the authoritative core workshop proxy for smoke assertions,
        // but do not render a solid block that hides the player and artifact.
        var workshopProxy = Primitive(PrimitiveType.Cube, "Workshop", CoreBoxCenter(2), CoreBoxSize(2), new Color(.42f,.43f,.40f));
        workshopProxy.GetComponent<Renderer>().enabled = false;
        var workshopCollider = workshopProxy.GetComponent<Collider>();
        if (workshopCollider != null) Destroy(workshopCollider);
        // Keep a named scene proxy for inspection, but replace the opaque
        // solid block with a tabletop, apron and four visible support legs.
        var workbenchProxy = Primitive(PrimitiveType.Cube, "Workbench", new Vector3(3.5f,.45f,0), new Vector3(1.2f,.9f,1.1f), new Color(.24f,.20f,.16f));
        workbenchProxy.GetComponent<Renderer>().enabled = false;
        var workbenchCollider = workbenchProxy.GetComponent<Collider>();
        if (workbenchCollider != null) Destroy(workbenchCollider);
        CreateWorkshopDetail();
        var artifact = new double[3];
        if (gamecore_world_artifact(artifact,artifact.Length) != 1)
            throw new Exception("Shared core artifact query failed");
        artifactVisual = Primitive(PrimitiveType.Sphere, "InteractableArtifact",
            new Vector3((float)artifact[0],(float)artifact[1],(float)artifact[2]),
            new Vector3(.35f,.35f,.35f), new Color(.1f,.75f,.95f)).transform;
        var player = Primitive(PrimitiveType.Capsule, "Player", new Vector3(-3,.9f,0), new Vector3(.7f,1.8f,.7f), new Color(.75f,.72f,.62f));
        playerVisual = player.transform;
        var cam = new GameObject("FollowCamera");
        cameraTransform = cam.transform;
        cam.AddComponent<Camera>();
        cam.GetComponent<Camera>().fieldOfView = 65;
        cam.GetComponent<Camera>().allowHDR = true;
        cam.GetComponent<Camera>().allowMSAA = true;
        cameraTransform.position = new Vector3(-6,4,-7);
        cameraTransform.LookAt(playerVisual.position);
        var light = new GameObject("Sun");
        var directional = light.AddComponent<Light>();
        directional.type = LightType.Directional;
        directional.intensity = 1.1f;
        directional.shadows = LightShadows.Soft;
        directional.shadowStrength = .65f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.26f, .30f, .34f);
        light.transform.rotation = Quaternion.Euler(48,-32,0);
    }

    private void FixedUpdate()
    {
        if (world == IntPtr.Zero || smokeMode) return;
        // Match Unreal's bounded fixed-step catch-up after a stall. Without a
        // cap, a long pause can trigger an unbounded simulation loop in one
        // Unity FixedUpdate and make the game appear frozen.
        var frameTime = Time.fixedDeltaTime;
        if (float.IsNaN(frameTime) || float.IsInfinity(frameTime) || frameTime < 0f) return;
        accumulator = Mathf.Min(accumulator + frameTime, Tick * 5f);
        while (accumulator >= Tick)
        {
            // The fresh Unity project does not ship a tracked InputManager.asset.
            // Avoid relying on named axes that may not exist on a clean host.
            var move = new Vector2(
                (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) -
                (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f),
                (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) -
                (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f));
            if (move.sqrMagnitude > 1) move.Normalize();
            gamecore_move(world, move.x, move.y, ++sequence);
            if (jumpQueued) { gamecore_jump(world, ++sequence); jumpQueued = false; }
            gamecore_step(world);
            accumulator -= Tick;
        }
    }

    private void Update()
    {
        if (world == IntPtr.Zero || smokeMode) return;
        if (Input.GetKeyDown(KeyCode.Space)) jumpQueued = true;
        if (Input.GetKeyDown(KeyCode.E))
            message = gamecore_interact(world, 42) != 0 ? "Artifact collected." : "Move closer to the artifact.";
        if (Input.GetKeyDown(KeyCode.F5)) Save();
        if (Input.GetKeyDown(KeyCode.F9)) Load();
        SyncArtifactVisual();
        SyncVisuals();
    }

    private void SnapCameraToPlayer()
    {
        if (cameraTransform == null || playerVisual == null)
            throw new Exception("Cannot position camera without world visuals");
        cameraTransform.position = playerVisual.position + new Vector3(-5, 3, -6);
        cameraTransform.LookAt(playerVisual.position);
    }

    private void SyncVisuals()
    {
        if (playerVisual == null || world == IntPtr.Zero) return;
        var state = ReadPlayerState(world);
        playerVisual.position = new Vector3((float)state.x, (float)state.y+.9f, (float)state.z);
        if (cameraTransform != null)
        {
            var target = playerVisual.position + new Vector3(-5,3,-6);
            cameraTransform.position = Vector3.Lerp(cameraTransform.position,target,1f-Mathf.Exp(-5*Time.deltaTime));
            cameraTransform.LookAt(playerVisual.position);
        }
    }

    private static GameCorePlayerState ReadPlayerState(IntPtr handle)
    {
        GameCorePlayerState state;
        if (gamecore_player_state(handle, out state) == 0)
            throw new Exception("Shared core player state query failed");
        return state;
    }

    private string SavePath { get { return Path.Combine(Application.persistentDataPath,"shared-world.save"); } }

    private bool Save()
    {
        var size = gamecore_snapshot_size(world);
        if (size <= 0 || size > 16 * 1024 * 1024) { message = "Save failed."; return false; }
        var bytes = new byte[size];
        var copied = gamecore_snapshot_copy(world,bytes,bytes.Length);
        if (copied != size) { message = "Save failed."; return false; }
        // Preserve the last good save if writing the replacement fails.
        var pending = SavePath + ".pending";
        try
        {
            File.WriteAllBytes(pending, bytes);
            if (File.Exists(SavePath)) File.Replace(pending, SavePath, null);
            else File.Move(pending, SavePath);
        }
        catch (Exception ex)
        {
            Debug.LogError("WORLD_SLICE_SAVE_FAIL " + ex);
            message = "Save failed.";
            return false;
        }
        finally
        {
            try { if (File.Exists(pending)) File.Delete(pending); }
            catch (IOException cleanupError) { Debug.LogWarning("WORLD_SLICE_SAVE_CLEANUP " + cleanupError); }
        }
        message = "Saved world state.";
        return true;
    }

    private bool Load()
    {
        byte[] bytes;
        try
        {
            if (!File.Exists(SavePath)) { message = "No save exists yet."; return false; }
            var file = new FileInfo(SavePath);
            if (file.Length <= 0 || file.Length > 16 * 1024 * 1024)
            {
                message = "Save file size invalid.";
                return false;
            }
            bytes = File.ReadAllBytes(SavePath);
            // File size may change between metadata inspection and the read.
            if (bytes.Length <= 0 || bytes.Length > 16 * 1024 * 1024)
            {
                message = "Save file size invalid.";
                return false;
            }
        }
        catch (IOException ex)
        {
            Debug.LogError("WORLD_SLICE_LOAD_IO_FAIL " + ex);
            message = "Save could not be read.";
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            Debug.LogError("WORLD_SLICE_LOAD_ACCESS_FAIL " + ex);
            message = "Save access denied.";
            return false;
        }
        if (gamecore_snapshot_load(world,bytes,bytes.Length) == 0) { message = "Save could not be loaded."; return false; }
        message = "World state restored.";
        SyncVisuals();
        SyncArtifactVisual();
        return true;
    }

    private void SyncArtifactVisual()
    {
        if (artifactVisual == null || world == IntPtr.Zero) return;
        artifactVisual.gameObject.SetActive(gamecore_interactable_activated(world,42) == 0);
    }

    private void OnGUI()
    {
        bool collected = world != IntPtr.Zero && gamecore_interactable_activated(world, 42) != 0;
        string objective = "Objective: find the glowing artifact and press E";
        if (collected) objective = "Objective complete: artifact collected";
        else if (world != IntPtr.Zero)
        {
            var state = ReadPlayerState(world);
            var artifact = new double[3];
            if (gamecore_world_artifact(artifact, artifact.Length) == 1)
            {
                double dx = state.x - artifact[0];
                double dy = state.y + .9 - artifact[1];
                double dz = state.z - artifact[2];
                double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                string direction = "nearby";
                if (dx * dx + dz * dz >= .25)
                    direction = Math.Abs(dx) >= Math.Abs(dz)
                        ? (dx < 0 ? "east" : "west")
                        : (dz < 0 ? "north" : "south");
                double radius = gamecore_artifact_interaction_radius(world);
                objective = radius > 0 && distance <= radius
                    ? "Artifact within reach - press E to collect"
                    : "Objective: artifact " + distance.ToString("F1") + " m " + direction + " - move closer";
            }
        }
        GUI.Label(new Rect(12, 72, 500, 22), objective);
        GUI.Box(new Rect(12,12,370,54),message);
        GUI.Label(new Rect(22,42,350,20),"Move: WASD / arrows    Jump: Space    Interact: E    Save/Load: F5/F9");
    }

    private void OnDestroy()
    {
        if (world != IntPtr.Zero) { gamecore_destroy(world); world = IntPtr.Zero; }
    }
}
