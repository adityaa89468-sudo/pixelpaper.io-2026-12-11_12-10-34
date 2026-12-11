using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;

namespace PaperIO
{
    /// <summary>
    /// Pooled VFX and world-space floating text system.
    /// Every particle uses Palette colors, Sprites/Default, short lifetimes (0.35-0.8s),
    /// shrink-to-zero curves, and explicit 2D sorting order.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        private ParticleSystem _captureBurstPs;
        private ParticleSystem _killBurstPs;
        private ParticleSystem _ambientMotesPs;
        private ParticleSystem _confettiPs;

        private ObjectPool<TextMeshPro> _floatingTextPool;
        private readonly List<TextMeshPro> _activeFloatingTexts = new List<TextMeshPro>();
        private Material _particleMat;

        public int ActiveParticleCount
        {
            get
            {
                int total = 0;
                if (_captureBurstPs != null) total += _captureBurstPs.particleCount;
                if (_killBurstPs != null) total += _killBurstPs.particleCount;
                if (_ambientMotesPs != null) total += _ambientMotesPs.particleCount;
                if (_confettiPs != null) total += _confettiPs.particleCount;
                return total;
            }
        }

        public int ActiveFloatingTextCount => _activeFloatingTexts.Count;

        public void Initialize()
        {
            Shader spriteShader = Shader.Find("Sprites/Default");
            _particleMat = new Material(spriteShader != null ? spriteShader : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            _particleMat.mainTexture = ProceduralSprites.Circle.texture;

            _captureBurstPs = CreateBurstSystem("CaptureBurstPS", 0.45f, 0.24f, 4.5f, 18);
            _killBurstPs = CreateBurstSystem("KillBurstPS", 0.65f, 0.36f, 7.5f, 18);
            _ambientMotesPs = CreateAmbientMotesSystem();
            _confettiPs = CreateConfettiSystem();

            _floatingTextPool = new ObjectPool<TextMeshPro>(
                createFunc: CreateFloatingTextItem,
                actionOnGet: t => { t.gameObject.SetActive(true); _activeFloatingTexts.Add(t); },
                actionOnRelease: t => { t.gameObject.SetActive(false); _activeFloatingTexts.Remove(t); },
                actionOnDestroy: t => { if (t != null) Destroy(t.gameObject); },
                collectionCheck: false,
                defaultCapacity: 12,
                maxSize: 32);
        }

        public void SpawnCaptureBurst(Vector2 worldPos, Color color, int count = 12)
        {
            if (_captureBurstPs == null) return;
            var emitParams = new ParticleSystem.EmitParams
            {
                position = new Vector3(worldPos.x, worldPos.y, 0f),
                startColor = color,
                applyShapeToPosition = true
            };
            _captureBurstPs.Emit(emitParams, Mathf.Clamp(count, 6, 28));
        }

        public void SpawnKillBurst(Vector2 worldPos, Color color, IReadOnlyList<Vector2> trailPoints = null)
        {
            if (_killBurstPs == null) return;

            var headParams = new ParticleSystem.EmitParams
            {
                position = new Vector3(worldPos.x, worldPos.y, 0f),
                startColor = color,
                startSize = 0.42f,
                applyShapeToPosition = true
            };
            _killBurstPs.Emit(headParams, 22);

            if (trailPoints != null && trailPoints.Count > 0)
            {
                int step = Mathf.Max(1, trailPoints.Count / 14);
                for (int i = 0; i < trailPoints.Count; i += step)
                {
                    Vector2 p = trailPoints[i];
                    var tp = new ParticleSystem.EmitParams
                    {
                        position = new Vector3(p.x, p.y, 0f),
                        startColor = Palette.WithAlpha(color, 0.9f),
                        startSize = 0.25f,
                        applyShapeToPosition = true
                    };
                    _killBurstPs.Emit(tp, 3);
                }
            }
        }

        public void SpawnConfettiBurst(Vector2 worldPos)
        {
            if (_confettiPs == null) return;
            Color[] colors = { Palette.AccentGold, Palette.AccentCyan, Palette.BotPalettes[0].Body, Palette.BotPalettes[2].Body };
            for (int i = 0; i < 40; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(worldPos.x + Random.Range(-3.5f, 3.5f), worldPos.y + Random.Range(-2f, 2f), 0f),
                    startColor = colors[i % colors.Length],
                    applyShapeToPosition = true
                };
                _confettiPs.Emit(ep, 1);
            }
        }

        public void SpawnFloatingText(Vector2 worldPos, string text, Color color, float scale = 1f)
        {
            if (_floatingTextPool == null) return;
            var label = _floatingTextPool.Get();
            label.text = text;
            label.color = color;
            label.transform.position = new Vector3(worldPos.x, worldPos.y + 0.65f, 0f);
            label.transform.localScale = Vector3.one * scale;
            StartCoroutine(AnimateFloatingText(label, worldPos));
        }

        private IEnumerator AnimateFloatingText(TextMeshPro label, Vector2 startPos)
        {
            Color baseColor = label.color;
            Vector3 start = new Vector3(startPos.x, startPos.y + 0.65f, 0f);
            Vector3 end = start + new Vector3(0f, 1.35f, 0f);

            yield return Ease.Tween(0.68f, p =>
            {
                if (label == null) return;
                label.transform.position = Vector3.LerpUnclamped(start, end, Ease.OutCubic(p));
                float alpha = p < 0.55f ? 1f : 1f - ((p - 0.55f) / 0.45f);
                label.color = Palette.WithAlpha(baseColor, Mathf.Clamp01(alpha));
            }, Ease.Linear, unscaled: true);

            if (label != null)
                _floatingTextPool.Release(label);
        }

        private TextMeshPro CreateFloatingTextItem()
        {
            var go = new GameObject("FloatingText");
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 5.4f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = Palette.PanelDark;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 30;
            return tmp;
        }

        private ParticleSystem CreateBurstSystem(string name, float lifetime, float size, float speed, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = Palette.AccentCyan;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.7f, 0.7f),
                new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = _particleMat;
            renderer.sortingOrder = sortingOrder;

            return ps;
        }

        private ParticleSystem CreateAmbientMotesSystem()
        {
            var go = new GameObject("AmbientMotesPS");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.35f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.startColor = Palette.WithAlpha(Palette.NeutralLight, 0.16f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.rateOverTime = 6f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 40f, 0.1f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.25f, 1f),
                new Keyframe(0.75f, 1f),
                new Keyframe(1f, 0f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = _particleMat;
            renderer.sortingOrder = -22;

            ps.Play();
            return ps;
        }

        private ParticleSystem CreateConfettiSystem()
        {
            var go = new GameObject("ConfettiPS");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 9.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startColor = Palette.AccentGold;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            main.gravityModifier = 0.6f;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.6f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.75f, 0.8f),
                new Keyframe(1f, 0f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = _particleMat;
            renderer.sortingOrder = 25;

            return ps;
        }
    }
}
