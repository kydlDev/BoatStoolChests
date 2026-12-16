// ModelViewerRig.cs - the 3D viewer scene: own camera, lights and layer, rendered into a texture.

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BoatStoolChests.Ui;

/// <summary>
///     The 3D viewer's scene (IModelScene; from WhipItUp's WeaponViewerRig, shared through the mod template): one
///     camera that only sees its own layer, two lights that only light that layer (switched on for each render only),
///     and the model, parked straight below the world origin (float precision: never far sideways). The camera renders
///     on demand into a RenderTexture the viewport shows. The model comes from `makeModel(modelId)`. Its longest side
///     is laid across the view, then the whole model is fitted (ViewerMath.FitDistance). Unity types only, no Valheim
///     types (compiled into the mod and used by the Unity preview).
/// </summary>
internal sealed class ModelViewerRig : IModelScene
{
    internal const float FieldOfView = 30f;
    private const float LogEverySeconds = 0.5f;
    private const float LightLogEverySeconds = 2f;

    // Unity has 32 layers (0..31).
    private const int MaxLayer = 31;

    // Camera: clip planes for a model of about 1 m, the render texture's depth bits and MSAA samples.
    private const float NearClip = 0.02f;
    private const float FarClip = 200f;
    private const float NearClipMin = 0.01f;
    private const float NearClipMax = 0.5f;
    private const float NearClipRadii = 1.2f; // the near plane stays this many model radii in front of the model
    private const int DepthBits = 24;
    private const int MsaaSamples = 4;

    // A model is turned a quarter turn to lay its longest side across the view.
    private const float QuarterTurn = 90f;

    // The ambient light is a slightly warm grey: green and blue are this share of red.
    private const float AmbientGreen = 0.95f;
    private const float AmbientBlue = 0.9f;

    private static readonly Vector3 KeyLightAngles = new(25f, 30f, 0f); // from up-left behind the camera
    private static readonly Vector3 FillLightAngles = new(-10f, -45f, 0f); // softer from the right

    /// Where the rig stands: straight BELOW the world origin, under the sea floor (D-079). It used to stand 21 km away
    /// (-15000, 300, -15000); a float32 position that far from the origin is only exact to ~1 mm (2 mm at 20 km), the
    /// grip wrap lies only 1.6 mm over the wood core, so the two surfaces z-fought and the wood showed through the
    /// black wrap (user test 2026-10-24, F-3). At |y| = 1500 m the step is 0.12 mm. The game's main camera (deferred,
    /// far clip 20000 m) can see the layer, but a 1 m model 1500 m under the sea floor is hidden by the terrain and
    /// smaller than a pixel.
    internal static readonly Vector3 Park = new(0f, -1500f, 0f);

    private readonly int _layer;

    // switched on only while the viewer camera renders (F-1 / F-2, D-077)
    private readonly List<Light> _lights = new();
    private readonly Action<string> _log;

    private readonly Func<string, GameObject> _makeModel;
    private readonly GameObject _pivot;
    private readonly string _rigName;
    private readonly ViewerSettings _settings;

    private Camera _camera;
    private float _halfWidth, _halfHeight, _radius;
    private float _lastLog = -100f, _lastLightLog = -100f;
    private GameObject _model;
    private string _modelId;
    private int _renders;
    private GameObject _root;
    private RenderTexture _texture;

    /// `layer` 0..31: the layer only this rig uses (the game's cameras must not draw it, S5). `background` = the clear
    /// colour of the view.
    internal ModelViewerRig(Func<string, GameObject> makeModel, int layer, ViewerSettings settings, Color background,
        Action<string> log, string rigName = "Kydl_ViewerRig")
    {
        _makeModel = makeModel;
        _settings = settings ?? new ViewerSettings();
        _log = log;
        _layer = Mathf.Clamp(layer, 0, MaxLayer);
        _rigName = string.IsNullOrEmpty(rigName) ? "Kydl_ViewerRig" : rigName;
        if (_layer != layer)
        {
            Log("ModelViewerRig: layer " + layer + " is outside 0..31, using " + _layer);
        }

        _root = new GameObject(_rigName);
        _root.transform.position = Park;
        _pivot = new GameObject("Pivot");
        _pivot.transform.SetParent(_root.transform, false);

        var camGo = new GameObject("Camera");
        camGo.transform.SetParent(_root.transform, false);
        _camera = camGo.AddComponent<Camera>();
        _camera.enabled = false; // rendered on demand (Render)
        _camera.cullingMask = 1 << _layer;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = background;
        _camera.fieldOfView = FieldOfView;
        _camera.nearClipPlane = NearClip;
        _camera.farClipPlane = FarClip;
        _camera.allowHDR = false;
        _camera.useOcclusionCulling = false;
        // light culling masks + MSAA only work in forward (the game may run deferred)
        _camera.renderingPath = RenderingPath.Forward;

        AddLight(camGo.transform, "KeyLight", KeyLightAngles, _settings.KeyLight);
        AddLight(camGo.transform, "FillLight", FillLightAngles, _settings.FillLight);
        Log("ModelViewerRig: made at " + V(Park) + ", layer " + _layer + ", fov " + FieldOfView + " deg, " +
            "background " + background + ", " + _settings);
    }

    public Texture Texture => _texture;

    public bool Show(string modelId)
    {
        if (_root == null)
        {
            Log("ModelViewerRig: Show(" + modelId + ") after Dispose - ignored");
            return false;
        }

        DropModel();
        _modelId = modelId;
        if (string.IsNullOrEmpty(modelId))
        {
            Log("ModelViewerRig: no model to show");
            return false;
        }

        GameObject model = MakeModel(modelId);
        if (model == null)
        {
            Log("ModelViewerRig: no model for '" + modelId + "' (model maker gave null)");
            return false;
        }

        _model = model;
        _pivot.transform.localRotation = Quaternion.identity;
        _model.transform.SetParent(_pivot.transform, false);
        _model.transform.localPosition = Vector3.zero;
        _model.transform.localRotation = Quaternion.identity;
        int renderers = Prepare(_model);
        if (renderers == 0)
        {
            Log("ModelViewerRig: model '" + modelId + "' has no renderers - nothing to see");
            return false;
        }

        Bounds raw = WorldBounds(_model);
        Vector3 local = raw.size;
        // the longest side across the view (world X): Y-long models turn -90 deg around Z (top to the right), Z-long
        // ones 90 deg around Y
        Quaternion lay = Quaternion.identity;
        string axis = "X";
        if (local.y >= local.x && local.y >= local.z)
        {
            lay = Quaternion.Euler(0f, 0f, -QuarterTurn);
            axis = "Y";
        }
        else if (local.z >= local.x && local.z >= local.y)
        {
            lay = Quaternion.Euler(0f, QuarterTurn, 0f);
            axis = "Z";
        }
        else
        {
            // X is the longest axis: the model already lies along it
        }

        _model.transform.localRotation = lay;
        Bounds laid = WorldBounds(_model);
        // the model's centre on the pivot (the orbit's centre)
        _model.transform.position -= laid.center - _pivot.transform.position;
        Bounds placed = WorldBounds(_model);
        _halfWidth = placed.extents.x;
        // y or z can face the camera after turning: keep the bigger
        _halfHeight = Mathf.Max(placed.extents.y, placed.extents.z);
        _radius = placed.extents.magnitude;
        Log("ModelViewerRig: showing '" + modelId + "': " + renderers + " renderer(s), size " + V(raw.size) + " m" +
            ", longest axis " + axis
            + " laid across, centre offset " + V(placed.center - _pivot.transform.position) + " m, half width " +
            F(_halfWidth) + " / height " + F(_halfHeight)
            + " / radius " + F(_radius) + " m");
        return true;
    }

    public bool Resize(int widthPx, int heightPx)
    {
        if (_root == null)
        {
            Log("ModelViewerRig: Resize after Dispose - ignored");
            return false;
        }

        int w = Mathf.Clamp(widthPx, 16, 4096), h = Mathf.Clamp(heightPx, 16, 4096);
        if (_texture != null && _texture.width == w && _texture.height == h)
        {
            return true;
        }

        if (_texture != null)
        {
            _camera.targetTexture = null;
            _texture.Release();
            Object.Destroy(_texture);
        }

        _texture = new RenderTexture(w, h, DepthBits, RenderTextureFormat.ARGB32)
        {
            name = _rigName + "_Texture",
            antiAliasing = MsaaSamples
        };
        _texture.Create();
        _camera.targetTexture = _texture;
        Log("ModelViewerRig: texture " + w + "x" + h + " px (asked " + widthPx + "x" + heightPx + ")");
        return true;
    }

    public bool Render(float yawDeg, float pitchDeg, float zoom, float panX, float panY, float panZ)
    {
        if (_root == null || _texture == null)
        {
            Log("ModelViewerRig: Render skipped (" + (_root == null
                ? "dispo" +
                  "sed"
                : "no texture yet") + ")");
            return false;
        }

        float aspect = (float)_texture.width / _texture.height;
        float fit = ViewerMath.FitDistance(_halfWidth, _halfHeight, _radius, FieldOfView, aspect, _settings.Margin);
        float distance = fit / Mathf.Max(0.01f, zoom);
        // pan is in view heights at zoom 1: one of them = the height the camera sees at the model's centre when it
        // stands `fit` metres away
        float viewHeight = 2f * fit * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 pan = new Vector3(panX, panY, panZ) * viewHeight;
        float x, y, z;
        ViewerMath.Orbit(yawDeg, pitchDeg, distance, out x, out y, out z);
        // the point the camera looks at (the model's centre when not panned)
        Vector3 target = _pivot.transform.position + pan;
        _camera.transform.position = target + new Vector3(x, y, z);
        _camera.transform.LookAt(target, Vector3.up);
        // the nearest model point is at least this far from the camera; the near plane stays just in front of it
        _camera.nearClipPlane =
            Mathf.Clamp(distance - pan.magnitude - _radius * NearClipRadii, NearClipMin, NearClipMax);
        RenderLit();
        _renders++;
        float now = Time.realtimeSinceStartup;
        if (now - _lastLog >= LogEverySeconds)
        {
            _lastLog = now;
            Log("ModelViewerRig: render #" + _renders + " of " + (_modelId ?? "nothing") + ": yaw " + F(yawDeg) +
                " / pitch " + F(pitchDeg)
                + " deg, zoom x" + F(zoom) + ", fit " + F(fit) + " m, distance " + F(distance) + " m, aspect " +
                F(aspect) + ", pan " + V(pan) + " m (" + V(new Vector3(panX, panY, panZ))
                + " view heights of " + F(viewHeight) + " m), near " + F(_camera.nearClipPlane) + " m, model " +
                (_model != null ? "shown" : "none"));
        }

        return true;
    }

    public void Dispose()
    {
        if (_root == null)
        {
            return;
        }

        if (_camera != null)
        {
            _camera.targetTexture = null;
        }

        if (_texture != null)
        {
            _texture.Release();
            Object.Destroy(_texture);
            _texture = null;
        }

        Object.Destroy(_root); // camera, lights and model are its children
        _root = null;
        _model = null;
        _camera = null;
        Log("ModelViewerRig: disposed after " + _renders + " render(s)");
    }

    /// The shown model goes away (inactive now: Destroy only happens at the frame's end).
    private void DropModel()
    {
        if (_model != null)
        {
            _model.SetActive(false);
            Object.Destroy(_model);
            _model = null;
        }
    }

    /// Expected outcome: the model the maker built for `modelId`, null when there is no maker or it failed.
    private GameObject MakeModel(string modelId)
    {
        GameObject model = null;
        Log("ModelViewerRig: making the model '" + modelId + "'");
        try
        {
            model = _makeModel != null ? _makeModel(modelId) : null;
        }
        catch (Exception e)
        {
            Log("ModelViewerRig: making the model '" + modelId + "' failed: " + e.GetType().Name + ": " + e.Message);
        }

        return model;
    }

    private void AddLight(Transform parent, string name, Vector3 euler, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localRotation = Quaternion.Euler(euler);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = new Color(1f, 0.96f, 0.9f);
        light.shadows = LightShadows.None;
        light.cullingMask = 1 << _layer; // lights the model only, never the world
        light.renderMode = LightRenderMode.ForcePixel;
        // D-077 F-1 / F-2: a light that stays on can light the WORLD (the game's main camera does not honour the mask);
        // RenderLit switches it on for one render only
        light.enabled = false;
        _lights.Add(light);
    }

    // Puts every part on the viewer layer, without shadows; physics and scripts of a game copy must not run (S5 makes
    // the copy inert too).
    private int Prepare(GameObject model)
    {
        int renderers = 0, colliders = 0;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = _layer;
        }

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var skinned = r as SkinnedMeshRenderer;
            // bounds follow the bones, the rig is never on the game's screen
            if (skinned != null)
            {
                skinned.updateWhenOffscreen = true;
            }

            renderers++;
        }

        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
        {
            c.enabled = false;
            colliders++;
        }

        Log("ModelViewerRig: prepared model '" + model.name + "': " + renderers + " renderer(s) on layer " + _layer +
            ", " + colliders + " collider(s) off");
        return renderers;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0)
        {
            return new Bounds(go.transform.position, Vector3.zero);
        }

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++)
        {
            b.Encapsulate(rs[i].bounds);
        }

        return b;
    }

    // The scene's ambient light and fog belong to the world (night = dark, mist = grey): for this one render they are
    // set to a fixed studio look and put back right after, so the model looks the same at any time of day.
    private void RenderLit()
    {
        AmbientMode mode = RenderSettings.ambientMode;
        Color ambient = RenderSettings.ambientLight;
        float intensity = RenderSettings.ambientIntensity;
        bool fog = RenderSettings.fog;
        try
        {
            // intensities read every render: ViewerSettings can change while the view is open (Tunables in game)
            SetIntensity(0, _settings.KeyLight);
            SetIntensity(1, _settings.FillLight);
            SwitchLights(true);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight =
                new Color(_settings.Ambient, _settings.Ambient * AmbientGreen, _settings.Ambient * AmbientBlue);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            _camera.Render();
        }
        finally
        {
            int stillOn = SwitchLights(false);

            float now = Time.realtimeSinceStartup;
            if (now - _lastLightLog >= LightLogEverySeconds)
            {
                _lastLightLog = now;
                Log("ModelViewerRig: lights " + _lights.Count + " switched on for this render only, " + stillOn +
                    " still on after it (expect 0); ambient put back to " + mode + " / " + ambient + " x" + intensity +
                    ", fog " + fog);
            }

            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.ambientIntensity = intensity;
            RenderSettings.fog = fog;
        }
    }

    private void SetIntensity(int index, float intensity)
    {
        if (index < _lights.Count && _lights[index] != null)
        {
            _lights[index].intensity = intensity;
        }
    }

    /// Switches every light on or off. Expected outcome: how many lights are on afterwards.
    private int SwitchLights(bool on)
    {
        int lit = 0;
        foreach (Light light in _lights)
        {
            if (light != null)
            {
                light.enabled = on;
                lit += light.enabled ? 1 : 0;
            }
        }

        return lit;
    }

    private static string F(float v)
    {
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string V(Vector3 v)
    {
        return "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
    }

    private void Log(string s)
    {
        if (_log != null)
        {
            _log(s);
        }
    }
}
