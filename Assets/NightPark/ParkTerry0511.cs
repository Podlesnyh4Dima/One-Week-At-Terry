using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal sealed class ParkTerry0511
{
    private const float WatchSeconds = 2f;
    private const float PortraitSeconds = 2f;
    private const double AppearanceChance = .0015;
    private const int Geometry = Physics.DefaultRaycastLayers;
    private static readonly float[] ViewportColumns = { .64f, .32f, .50f, .74f, .24f, .84f, .16f };
    private static readonly float[] ViewportRows = { .29f, .34f, .24f, .39f, .19f, .44f, .14f, .49f, .54f, .09f, .05f };

    private readonly ParkRunController park;
    private readonly Texture2D portrait;
    private readonly System.Random random = new();
    private Transform model;
    private int channel = -1, forcedChannel = -1;
    private bool appeared, exitRequested;
    private double observedSince, revealStarted;

    internal bool Visible => channel >= 0;
    internal bool Revealing { get; private set; }

    internal ParkTerry0511(ParkRunController park, Texture2D portrait)
    {
        this.park = park;
        this.portrait = portrait;
    }

    internal bool TryAppear(int index, double now)
    {
        if (appeared || Revealing || forcedChannel >= 0 || random.NextDouble() >= AppearanceChance) return false;
        return Spawn(index, now);
    }

    internal bool TryShowForced(int index, double now)
    {
        if (index < 0 || index != forcedChannel || Revealing) return false;
        forcedChannel = -1;
        return Spawn(index, now);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void ForceRandomCamera(ParkNightShift night)
    {
        int selected = -1;
        int count = 0;
        for (int i = 0; i < park.CameraCount; i++)
        {
            if (!night.IsChannelAvailable(i) || night.IsBroken(i) || !park.PostCamera(i)) continue;
            if (random.Next(++count) == 0) selected = i;
        }
        if (selected < 0) return;
        Hide();
        forcedChannel = selected;
    }
#endif

    private bool Spawn(int index, double now)
    {
        if (!TryFindPosition(park.PostCamera(index), out Vector3 feet, out Quaternion facing)) return false;

        model = new ParkTerry0511Model(park.MascotMaterial).Root;
        model.SetPositionAndRotation(feet, facing);
        appeared = true;
        channel = index;
        observedSince = now;
        return true;
    }

    internal bool Observe(int viewedChannel, double now)
    {
        if (!Visible) return false;
        if (viewedChannel != channel)
        {
            Hide();
            return false;
        }
        if (now - observedSince < WatchSeconds) return false;

        Hide();
        Revealing = true;
        revealStarted = now;
        return true;
    }

    internal void Hide()
    {
        channel = -1;
        if (!model) return;
        model.gameObject.SetActive(false);
        Object.Destroy(model.gameObject);
        model = null;
    }

    internal void Dispose() => Hide();

    internal void DrawReveal()
    {
        int depth = GUI.depth;
        Color color = GUI.color;
        Matrix4x4 matrix = GUI.matrix;
        GUI.depth = -1000;
        GUI.matrix = Matrix4x4.identity;
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        GUI.color = Color.black;
        GUI.DrawTexture(screen, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(screen, portrait, ScaleMode.ScaleToFit, false);
        GUI.color = color;
        GUI.matrix = matrix;
        GUI.depth = depth;
    }

    internal void TickReveal(double now)
    {
        if (exitRequested || now - revealStarted < PortraitSeconds) return;
        exitRequested = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static bool TryFindPosition(Camera camera, out Vector3 feet, out Quaternion facing)
    {
        return FindClearSpot(camera, true, out feet, out facing) ||
            FindClearSpot(camera, false, out feet, out facing);
    }

    private static bool FindClearSpot(Camera camera, bool insideFence, out Vector3 feet, out Quaternion facing)
    {
        Vector3 eye = camera.transform.position;
        foreach (float row in ViewportRows)
        foreach (float column in ViewportColumns)
        {
            Ray ray = camera.ViewportPointToRay(new Vector2(column, row));
            if (ray.direction.y >= -.08f) continue;
            Vector3 plane = ray.GetPoint((.16f - ray.origin.y) / ray.direction.y);
            if (insideFence && (Mathf.Abs(plane.x) > 44.5f || Mathf.Abs(plane.z) > 43.5f)) continue;
            if (!Physics.Raycast(plane + Vector3.up * 1.15f, Vector3.down, out RaycastHit floor, 2.4f,
                    Geometry, QueryTriggerInteraction.Ignore) || floor.normal.y < .8f) continue;
            Vector3 head = floor.point + Vector3.up * ParkTerry0511Model.EyeHeight;
            Vector3 headInFrame = camera.WorldToViewportPoint(head);
            if (headInFrame.x < .1f || headInFrame.x > .9f || headInFrame.y < .12f || headInFrame.y > .87f ||
                headInFrame.z < 5f || headInFrame.z > 28f) continue;
            if (Physics.CheckCapsule(floor.point + Vector3.up * .39f, floor.point + Vector3.up * 3.35f,
                    .32f, Geometry, QueryTriggerInteraction.Ignore) ||
                Physics.Linecast(eye, head, Geometry, QueryTriggerInteraction.Ignore)) continue;

            feet = floor.point;
            facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(eye - feet, Vector3.up));
            return true;
        }
        feet = default;
        facing = default;
        return false;
    }
}
