using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera), typeof(CinemachineDeoccluder))]
public sealed class CameraObstructionFade : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float obstructionFadeDistance = 1.5f;
    [SerializeField, Min(0.1f)] private float koiFadeDistance = 1.15f;
    [SerializeField, Min(0f)] private float koiHideDistance = 0.22f;
    [SerializeField, Range(0f, 1f)] private float minimumObstructionOpacity = 0.16f;

    private const float MinimumOpacityDistance = 0.35f;
    private const float CastRadius = 0.16f;
    private const float WalkableNormalY = 0.5f;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Cutoff = Shader.PropertyToID("_Cutoff");
    private static readonly int Surface = Shader.PropertyToID("_Surface");
    private static readonly int SourceBlend = Shader.PropertyToID("_SrcBlend");
    private static readonly int DestinationBlend = Shader.PropertyToID("_DstBlend");
    private static readonly int SourceAlphaBlend = Shader.PropertyToID("_SrcBlendAlpha");
    private static readonly int DestinationAlphaBlend = Shader.PropertyToID("_DstBlendAlpha");
    private static readonly int DepthWrite = Shader.PropertyToID("_ZWrite");
    private static readonly int PreserveSpecular = Shader.PropertyToID("_BlendModePreserveSpecular");

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly Collider[] overlaps = new Collider[16];
    private readonly Dictionary<Collider, Renderer[]> colliderRenderers = new();
    private readonly Dictionary<Renderer, float> requestedOpacity = new();
    private readonly Dictionary<Renderer, FadeState> fadingRenderers = new();
    private readonly List<Renderer> restoredRenderers = new();

    private CinemachineCamera virtualCamera;
    private CinemachineDeoccluder deoccluder;
    private CinemachineBrain activeBrain;
    private Transform followTarget;
    private PlayerMovementController koiMovement;
    private Transform supportingSurface;
    private Renderer[] koiRenderers = System.Array.Empty<Renderer>();
    private Renderer[] groundRenderers = System.Array.Empty<Renderer>();

    private void OnEnable()
    {
        virtualCamera = GetComponent<CinemachineCamera>();
        deoccluder = GetComponent<CinemachineDeoccluder>();
        CinemachineCore.CameraUpdatedEvent.AddListener(UpdateVisibility);
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(UpdateVisibility);
        RestoreMaterials();
        colliderRenderers.Clear();
        activeBrain = null;
        followTarget = null;
        supportingSurface = null;
        groundRenderers = System.Array.Empty<Renderer>();
    }

    private void LateUpdate()
    {
        if (fadingRenderers.Count != 0 && (!activeBrain || !activeBrain.isActiveAndEnabled))
            RestoreMaterials();
    }

    private void UpdateVisibility(CinemachineBrain brain)
    {
        if (!Application.isPlaying)
            return;

        if (!ReferenceEquals(brain.ActiveVirtualCamera, virtualCamera) || !brain.OutputCamera || !virtualCamera.Follow)
        {
            if (brain == activeBrain)
            {
                RestoreMaterials();
                activeBrain = null;
            }
            return;
        }

        activeBrain = brain;
        if (followTarget != virtualCamera.Follow)
        {
            followTarget = virtualCamera.Follow;
            // Gameplay tracks a pivot under the Koi's Rigidbody.
            var koiBody = followTarget.GetComponentInParent<Rigidbody>();
            koiRenderers = (koiBody ? koiBody.transform : followTarget).GetComponentsInChildren<Renderer>(true);
            koiMovement = followTarget.GetComponentInParent<PlayerMovementController>();
        }

        requestedOpacity.Clear();
        Vector3 cameraPosition = brain.OutputCamera.transform.position;
        var state = virtualCamera.State;
        if (!state.HasLookAt())
        {
            RestoreMaterials();
            return;
        }
        Vector3 targetPosition = state.ReferenceLookAt;
        UpdateSupportingSurface();
        RequestKoiFade(cameraPosition);

        int layers = deoccluder.CollideAgainst.value & ~deoccluder.TransparentLayers.value;
        RequestObstructions(targetPosition, cameraPosition, cameraPosition, layers);
        // After Cinemachine pulls in, an obstruction may be just behind the rendered camera.
        if ((state.RawPosition - cameraPosition).sqrMagnitude > CastRadius * CastRadius)
            RequestObstructions(targetPosition, state.RawPosition, cameraPosition, layers);

        int nearCount = Physics.OverlapSphereNonAlloc(cameraPosition, CastRadius, overlaps, layers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < nearCount; i++)
        {
            var collider = overlaps[i];
            // An overlap has no face normal to distinguish a tagged wall from a floor.
            if (!HasGroundTag(collider))
                RequestColliderFade(collider, cameraPosition, minimumObstructionOpacity);
        }

        UpdateMaterials();
    }

    private void UpdateSupportingSurface()
    {
        var support = koiMovement ? koiMovement.SupportingSurface : null;
        if (!support)
            support = null;
        if (ReferenceEquals(support, supportingSurface))
            return;
        supportingSurface = support;
        groundRenderers = support && support.TryGetComponent<Collider>(out var collider)
            ? GetColliderRenderers(collider)
            : System.Array.Empty<Renderer>();
    }

    private void RequestKoiFade(Vector3 cameraPosition)
    {
        float nearestDistanceSquared = float.PositiveInfinity;
        foreach (var renderer in koiRenderers)
            if (IsVisibleMesh(renderer))
                nearestDistanceSquared = Mathf.Min(nearestDistanceSquared, renderer.bounds.SqrDistance(cameraPosition));

        float distance = Mathf.Sqrt(nearestDistanceSquared);
        float fadeStart = Mathf.Max(koiFadeDistance, koiHideDistance + 0.01f);
        if (distance >= fadeStart)
            return;
        float opacity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(koiHideDistance, fadeStart, distance));
        foreach (var renderer in koiRenderers)
            RequestFade(renderer, opacity);
    }

    private void RequestObstructions(Vector3 target, Vector3 endpoint, Vector3 cameraPosition, int layers)
    {
        Vector3 offset = endpoint - target;
        float length = offset.magnitude;
        if (length <= CastRadius)
            return;

        int count = Physics.SphereCastNonAlloc(target, CastRadius, offset / length, hits, length, layers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.normal.y > WalkableNormalY && HasGroundTag(hit.collider))
                continue;
            float distance = Vector3.Distance(cameraPosition, hit.point);
            float opacity = DistanceOpacity(distance, obstructionFadeDistance, minimumObstructionOpacity);
            if (opacity < 1f)
                RequestColliderFade(hit.collider, hit.point, opacity);
        }
    }

    private static float DistanceOpacity(float distance, float endDistance, float minimumOpacity)
    {
        float startDistance = Mathf.Min(MinimumOpacityDistance, endDistance * 0.5f);
        return Mathf.SmoothStep(minimumOpacity, 1f, Mathf.InverseLerp(startDistance, endDistance, distance));
    }

    private void RequestColliderFade(Collider collider, Vector3 hitPoint, float opacity)
    {
        if (!collider || collider is TerrainCollider || collider.transform == supportingSurface)
            return;

        foreach (var renderer in GetColliderRenderers(collider))
            if (renderer && renderer.bounds.SqrDistance(hitPoint) < 0.49f
                && System.Array.IndexOf(groundRenderers, renderer) < 0)
                RequestFade(renderer, opacity);
    }

    private Renderer[] GetColliderRenderers(Collider collider)
    {
        if (!colliderRenderers.TryGetValue(collider, out var renderers))
        {
            // Level walls often put a collider on a sibling of the rendered mesh.
            renderers = collider.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0 && collider.transform.parent)
                renderers = collider.transform.parent.GetComponentsInChildren<Renderer>();
            colliderRenderers.Add(collider, renderers);
        }

        return renderers;
    }

    private static bool HasGroundTag(Collider collider) =>
        collider && (collider.CompareTag("Ground") || collider.CompareTag("Platform") || collider.CompareTag("WATAAAAAAA"));

    private static bool IsVisibleMesh(Renderer renderer) =>
        renderer && renderer.enabled && renderer.gameObject.activeInHierarchy
        && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer);

    private void RequestFade(Renderer renderer, float opacity)
    {
        if (opacity >= 0.999f || !IsVisibleMesh(renderer))
            return;

        if (!requestedOpacity.TryGetValue(renderer, out float current) || opacity < current)
            requestedOpacity[renderer] = opacity;
    }

    private void UpdateMaterials()
    {
        foreach (var request in requestedOpacity)
            if (!fadingRenderers.ContainsKey(request.Key))
                fadingRenderers.Add(request.Key, new FadeState(request.Key));

        foreach (var entry in fadingRenderers)
        {
            var renderer = entry.Key;
            var fade = entry.Value;
            if (!renderer || System.Array.IndexOf(groundRenderers, renderer) >= 0)
            {
                fade.Restore(renderer);
                restoredRenderers.Add(renderer);
                continue;
            }
            float target = requestedOpacity.TryGetValue(renderer, out float opacity) ? opacity : 1f;
            float speed = target < fade.Opacity ? 12f : 5f;
            float previous = fade.Opacity;
            bool isKoi = System.Array.IndexOf(koiRenderers, renderer) >= 0;
            fade.Opacity = isKoi && target < previous
                ? target
                : Mathf.MoveTowards(previous, target, speed * Time.unscaledDeltaTime);

            if (fade.Opacity >= 1f && target >= 1f)
            {
                fade.Restore(renderer);
                restoredRenderers.Add(renderer);
            }
            else
            {
                if (fade.Opacity != previous)
                    fade.Apply();
                if (isKoi)
                    fade.SetHidden(renderer, fade.Opacity <= 0.001f);
            }
        }

        foreach (var renderer in restoredRenderers)
            fadingRenderers.Remove(renderer);
        restoredRenderers.Clear();
    }

    private void RestoreMaterials()
    {
        foreach (var entry in fadingRenderers)
            entry.Value.Restore(entry.Key);
        fadingRenderers.Clear();
    }

    private sealed class FadeState
    {
        private readonly Material[] originals;
        private readonly Material[] instances;
        private readonly bool hasFadeMaterial;
        private readonly bool wasHidden;
        public float Opacity = 1f;

        public FadeState(Renderer renderer)
        {
            wasHidden = renderer.forceRenderingOff;
            originals = renderer.sharedMaterials;
            instances = new Material[originals.Length];
            var materials = (Material[])originals.Clone();
            for (int i = 0; i < materials.Length; i++)
            {
                var source = materials[i];
                if (!source || !source.HasProperty(BaseColor) || !source.HasProperty(Surface)
                    || !source.HasProperty(SourceBlend) || !source.HasProperty(DestinationBlend)
                    || !source.HasProperty(DepthWrite))
                    continue;

                var instance = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
                instance.SetOverrideTag("RenderType", "Transparent");
                instance.renderQueue = (int)RenderQueue.Transparent;

                instance.SetFloat(Surface, 1f);
                instance.SetFloat(SourceBlend, (float)BlendMode.SrcAlpha);
                instance.SetFloat(DestinationBlend, (float)BlendMode.OneMinusSrcAlpha);
                SetIfPresent(instance, SourceAlphaBlend, (float)BlendMode.One);
                SetIfPresent(instance, DestinationAlphaBlend, (float)BlendMode.OneMinusSrcAlpha);
                SetIfPresent(instance, PreserveSpecular, 0f);
                instance.SetFloat(DepthWrite, 0f);

                instance.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                instance.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                instance.DisableKeyword("_ALPHAMODULATE_ON");

                instances[i] = instance;
                materials[i] = instance;
                hasFadeMaterial = true;
            }
            if (hasFadeMaterial)
                renderer.sharedMaterials = materials;
        }

        public void Apply()
        {
            for (int i = 0; i < instances.Length; i++)
            {
                var instance = instances[i];
                if (!instance)
                    continue;

                Color color = originals[i].GetColor(BaseColor);
                color.a *= Opacity;
                instance.SetColor(BaseColor, color);
                if (instance.HasProperty(Cutoff))
                    instance.SetFloat(Cutoff, originals[i].GetFloat(Cutoff) * Opacity);
            }
        }

        public void Restore(Renderer renderer)
        {
            if (renderer)
            {
                if (hasFadeMaterial)
                    renderer.sharedMaterials = originals;
                SetHidden(renderer, false);
            }
            foreach (var instance in instances)
                if (instance)
                    Object.Destroy(instance);
        }

        public void SetHidden(Renderer renderer, bool hidden)
        {
            bool forceOff = wasHidden || hidden;
            if (renderer.forceRenderingOff != forceOff)
                renderer.forceRenderingOff = forceOff;
        }

        private static void SetIfPresent(Material material, int property, float value)
        {
            if (material.HasProperty(property))
                material.SetFloat(property, value);
        }
    }
}
