using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Gives ANY first-person player in the game (Aisha's ForestEscape.FirstPersonController in Level 1 and
// the rest areas, and Mariam's FirstPersonController in Level 2) the team character model and a
// third-person camera, WITHOUT editing any scene or anyone's scripts:
//  - added automatically to the player every time a scene loads (like Level2Bridge does);
//  - the player's own movement, hearts, interaction, lantern, wake-up, etc. keep working unchanged:
//    the camera is pulled back behind the character only while it renders (URP beginCameraRendering)
//    and put straight back at the eyes afterwards, so every script still sees the normal first-person camera.
//  - turn it off with Assets/IslandUI/Resources/CharacterSkinSettings.asset > Use Character.
public class CharacterSkin : MonoBehaviour
{
    // ---------- automatic install ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var settings = Resources.Load<CharacterSkinSettings>("CharacterSkinSettings");
        if (!settings || !settings.useCharacter || !settings.modelPrefab) return;

        foreach (var root in FindPlayers())
            if (root && !root.GetComponent<CharacterSkin>())
                root.gameObject.AddComponent<CharacterSkin>().settings = settings;
    }

    static System.Collections.Generic.IEnumerable<Transform> FindPlayers()
    {
        foreach (var p in FindObjectsByType<ForestEscape.FirstPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            yield return p.transform;
        foreach (var p in FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            yield return p.transform;
    }

    // ---------- per player ----------
    public CharacterSkinSettings settings;

    Camera cam;
    Transform model;
    Animator animator;
    Renderer[] renderers;
    CharacterController cc;

    Vector3 fpLocalPos;
    bool cameraPulledBack;
    Vector3 lastPos;
    bool wasGrounded = true;
    Quaternion facing;

    void Start()
    {
        cam = GetComponentInChildren<Camera>(true);
        cc = GetComponent<CharacterController>();
        SpawnModel();
        lastPos = transform.position;
        facing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
    }

    void SpawnModel()
    {
        // Instantiate under an inactive holder so the prefab's own scripts never run (no Awake/Start).
        var holder = new GameObject("CharacterSkin_Holder");
        holder.SetActive(false);
        var go = Instantiate(settings.modelPrefab, holder.transform);
        go.name = "Character Model";

        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (var j in go.GetComponentsInChildren<Joint>(true)) DestroyImmediate(j);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);

        model = go.transform;
        model.SetParent(transform, false);
        model.localPosition = settings.modelOffset;
        model.localRotation = Quaternion.identity;
        Destroy(holder);

        animator = go.GetComponentInChildren<Animator>(true);
        if (animator)
        {
            animator.applyRootMotion = false;
            // Keep animating while a level intro / dialogue pauses time, so she never shows a T-pose.
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.Update(0f);
        }
        renderers = go.GetComponentsInChildren<Renderer>(true);
        foreach (var r in renderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    void LateUpdate()
    {
        if (model) AnimateModel();
    }

    // Right before this player's camera draws: pull it back behind the character.
    void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam || !model) return;
        PlaceCamera();
    }

    // Right after it drew: put it back at the eyes for all gameplay scripts.
    void OnEndCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam || !cameraPulledBack) return;
        cam.transform.localPosition = fpLocalPos;
        cameraPulledBack = false;
    }

    void AnimateModel()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 v = (transform.position - lastPos) / dt;
        lastPos = transform.position;
        float vy = v.y; v.y = 0f;
        float speed = v.magnitude;
        if (speed > 20f) speed = 0f; // teleport

        bool grounded = cc ? cc.isGrounded : true;

        if (speed > 0.3f) facing = Quaternion.LookRotation(v.normalized, Vector3.up);
        model.rotation = Quaternion.Slerp(model.rotation, facing, 1f - Mathf.Exp(-settings.turnSpeed * dt));

        if (!animator || !animator.runtimeAnimatorController) return;
        bool moving = speed > 0.3f;
        bool sprinting = moving && speed > settings.sprintSpeedThreshold;
        Set("Speed", speed);
        Set("IsMoving", moving);
        Set("IsWalking", moving && !sprinting);
        Set("IsSprinting", sprinting);
        Set("IsGrounded", grounded);
        Set("VerticalSpeed", vy);
        Set("IsJumping", !grounded && vy > 0.5f);
        if (wasGrounded && !grounded && vy > 1f) Trigger("Jump");
        if (!wasGrounded && grounded) Trigger("Land");
        wasGrounded = grounded;
    }

    void PlaceCamera()
    {
        if (!cam || !cam.gameObject.activeInHierarchy) { SetModelVisible(true); return; }
        Transform t = cam.transform;
        fpLocalPos = t.localPosition;          // where the player's own scripts put the camera (with bob/shake)
        Vector3 eye = t.position;
        Vector3 desired = eye - t.forward * settings.cameraDistance + t.right * settings.shoulderOffset + Vector3.up * settings.cameraHeight;

        Vector3 dir = desired - eye;
        float dist = dir.magnitude;
        if (dist > 0.001f)
        {
            dir /= dist;
            float allowed = dist;
            foreach (var hit in Physics.SphereCastAll(eye, settings.collisionRadius, dir, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < allowed) allowed = Mathf.Max(0f, hit.distance - 0.05f);
            }
            desired = eye + dir * allowed;
            SetModelVisible(allowed >= settings.hideModelBelow);
        }
        t.position = desired;
        cameraPulledBack = true;
    }

    void SetModelVisible(bool on)
    {
        if (renderers == null) return;
        foreach (var r in renderers) if (r) r.enabled = on;
    }

    void Set(string name, float v) { if (Has(name, AnimatorControllerParameterType.Float)) animator.SetFloat(name, v); }
    void Set(string name, bool v) { if (Has(name, AnimatorControllerParameterType.Bool)) animator.SetBool(name, v); }
    void Trigger(string name) { if (Has(name, AnimatorControllerParameterType.Trigger)) animator.SetTrigger(name); }

    System.Collections.Generic.Dictionary<string, AnimatorControllerParameterType> paramCache;
    bool Has(string name, AnimatorControllerParameterType type)
    {
        if (paramCache == null)
        {
            paramCache = new System.Collections.Generic.Dictionary<string, AnimatorControllerParameterType>();
            foreach (var p in animator.parameters) paramCache[p.name] = p.type;
        }
        return paramCache.TryGetValue(name, out var t) && t == type;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;
        if (cam && cameraPulledBack) { cam.transform.localPosition = fpLocalPos; cameraPulledBack = false; }
    }
}
