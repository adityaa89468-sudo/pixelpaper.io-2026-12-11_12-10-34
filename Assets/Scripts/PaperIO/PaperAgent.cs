using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PaperIO
{
    /// <summary>
    /// Represents a Paper.io 2 contender (either the human player or an AI bot).
    /// Handles smooth steering, rounded-paper visuals + expressive eyes + crown,
    /// ribbon trail recording, loop-closure capture, and pop animations.
    /// </summary>
    public class PaperAgent : MonoBehaviour
    {
        public const float BodySize = 0.92f;
        public const float MoveSpeed = 7.4f;
        public const float TurnSpeedDeg = 520f;
        public const float TrailStepDistance = 0.18f;
        public const float TrailHitRadius = 0.42f;
        public const float BodyCollisionRadius = 0.44f;
        public const float HomeSpawnRadius = 2.35f;

        public int EntityId { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsHuman { get; private set; }
        public bool IsAlive { get; private set; }
        public bool IsOutsideTerritory { get; private set; }
        public bool HasCrown { get; private set; }
        public int Kills { get; set; }
        public AgentColorSet ColorSet { get; private set; }

        public Vector2 Position => transform.position;
        public Vector2 ForwardDir { get; private set; }
        public Vector2 DesiredDir { get; private set; }
        public IReadOnlyList<Vector2> TrailPoints => _trailPoints;
        public float TrailLength { get; private set; }
        public float SpawnGraceTimer { get; private set; }
        public float TrailCutGraceTimer { get; private set; }
        public Vector3 BaselineBodyScale => Vector3.one;

        public string LastDeathReason { get; private set; } = "ELIMINATED";

        private TerritoryGrid _grid;
        private VfxManager _vfx;
        private AudioSynth _audio;
        private System.Action<PaperAgent> _onBeforeCapture;
        private System.Action<PaperAgent, int, Vector2> _onCaptured;

        private Transform _bodyRoot;
        private Transform _eyesRoot;
        private Transform _crownTransform;
        private SpriteRenderer _emblemRenderer;
        private TextMeshPro _nameLabel;
        private LineRenderer _trailLine;
        private SkinEmblem _activeEmblem;

        private readonly List<Vector2> _trailPoints = new List<Vector2>(256);
        private Coroutine _popCoroutine;
        private bool _initializedVisuals;

        public void Initialize(
            int entityId,
            string displayName,
            bool isHuman,
            AgentColorSet colorSet,
            TerritoryGrid grid,
            VfxManager vfx,
            AudioSynth audio,
            System.Action<PaperAgent> onBeforeCapture,
            System.Action<PaperAgent, int, Vector2> onCaptured)
        {
            EntityId = entityId;
            DisplayName = displayName;
            IsHuman = isHuman;
            ColorSet = colorSet;
            _grid = grid;
            _vfx = vfx;
            _audio = audio;
            _onBeforeCapture = onBeforeCapture;
            _onCaptured = onCaptured;

            _grid.RegisterEntityColor(entityId, colorSet.Territory);

            if (!_initializedVisuals)
                BuildVisuals();

            ApplyColors();
        }

        private void BuildVisuals()
        {
            _initializedVisuals = true;

            _bodyRoot = new GameObject("BodyRoot").transform;
            _bodyRoot.SetParent(transform, false);
            _bodyRoot.localScale = BaselineBodyScale;

            // Drop shadow under character block
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(_bodyRoot, false);
            shadowGo.transform.localPosition = new Vector3(0.09f, -0.14f, 0f);
            shadowGo.transform.localScale = Vector3.one * (BodySize * 1.05f);
            var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = ProceduralSprites.RoundedSquare;
            shadowSr.color = Palette.Shadow;
            shadowSr.sortingOrder = 6;

            // Bright rim / bevel outline
            var rimGo = new GameObject("Rim");
            rimGo.transform.SetParent(_bodyRoot, false);
            rimGo.transform.localScale = Vector3.one * (BodySize * 1.06f);
            var rimSr = rimGo.AddComponent<SpriteRenderer>();
            rimSr.sprite = ProceduralSprites.RoundedSquare;
            rimSr.sortingOrder = 8;

            // Main colored body
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(_bodyRoot, false);
            bodyGo.transform.localScale = Vector3.one * (BodySize * 0.92f);
            var bodySr = bodyGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = ProceduralSprites.RoundedSquare;
            bodySr.sortingOrder = 9;

            // Skin emblem overlay
            var emblemGo = new GameObject("Emblem");
            emblemGo.transform.SetParent(_bodyRoot, false);
            emblemGo.transform.localPosition = new Vector3(0f, -0.10f, 0f);
            emblemGo.transform.localScale = Vector3.one * (BodySize * 0.48f);
            _emblemRenderer = emblemGo.AddComponent<SpriteRenderer>();
            _emblemRenderer.sortingOrder = 10;
            emblemGo.SetActive(false);

            // Cute arcade eyes for silhouette & directional read
            _eyesRoot = new GameObject("Eyes").transform;
            _eyesRoot.SetParent(_bodyRoot, false);
            CreateEye("EyeL", new Vector3(-0.15f, 0.14f, 0f));
            CreateEye("EyeR", new Vector3(0.15f, 0.14f, 0f));

            // Floating crown for #1 territory holder
            var crownGo = new GameObject("Crown");
            crownGo.transform.SetParent(transform, false);
            crownGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            crownGo.transform.localScale = Vector3.one * 0.52f;
            var crownSr = crownGo.AddComponent<SpriteRenderer>();
            crownSr.sprite = ProceduralSprites.Crown;
            crownSr.color = Palette.AccentGold;
            crownSr.sortingOrder = 16;
            _crownTransform = crownGo.transform;
            _crownTransform.gameObject.SetActive(false);

            // World-space name label
            var labelGo = new GameObject("NameLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, -0.78f, 0f);
            _nameLabel = labelGo.AddComponent<TextMeshPro>();
            _nameLabel.alignment = TextAlignmentOptions.Center;
            _nameLabel.fontSize = 3.2f;
            _nameLabel.fontStyle = FontStyles.Bold;
            _nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _nameLabel.outlineWidth = 0.22f;
            _nameLabel.outlineColor = Palette.PanelDark;
            var labelMr = labelGo.GetComponent<MeshRenderer>();
            if (labelMr != null) labelMr.sortingOrder = 18;

            // Smooth ribbon trail LineRenderer
            var trailGo = new GameObject("TrailLine");
            trailGo.transform.SetParent(transform, false);
            _trailLine = trailGo.AddComponent<LineRenderer>();
            _trailLine.useWorldSpace = true;
            _trailLine.alignment = LineAlignment.TransformZ;
            _trailLine.numCapVertices = 4;
            _trailLine.numCornerVertices = 4;
            _trailLine.startWidth = 0.64f;
            _trailLine.endWidth = 0.64f;
            _trailLine.sortingOrder = -9; // Draw above territory shadow (-12) and cleanly emerge from under territory fill (-8)
            Shader spriteShader = Shader.Find("Sprites/Default");
            _trailLine.material = new Material(spriteShader != null ? spriteShader : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            _trailLine.positionCount = 0;
        }

        private void CreateEye(string name, Vector3 localPos)
        {
            var eyeGo = new GameObject(name);
            eyeGo.transform.SetParent(_eyesRoot, false);
            eyeGo.transform.localPosition = localPos;
            eyeGo.transform.localScale = Vector3.one * 0.22f;
            var eyeSr = eyeGo.AddComponent<SpriteRenderer>();
            eyeSr.sprite = ProceduralSprites.Circle;
            eyeSr.color = Palette.EyeWhite;
            eyeSr.sortingOrder = 11;

            var pupilGo = new GameObject("Pupil");
            pupilGo.transform.SetParent(eyeGo.transform, false);
            pupilGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            pupilGo.transform.localScale = Vector3.one * 0.56f;
            var pupilSr = pupilGo.AddComponent<SpriteRenderer>();
            pupilSr.sprite = ProceduralSprites.Circle;
            pupilSr.color = Palette.EyePupil;
            pupilSr.sortingOrder = 12;
        }

        public void ApplySkin(SkinDefinition skin)
        {
            ColorSet = skin.Colors;
            _activeEmblem = skin.Emblem;
            _grid?.RegisterEntityColor(EntityId, ColorSet.Territory);
            ApplyColors();
        }

        public void SetDisplayName(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return;
            DisplayName = displayName.Trim();
            if (_nameLabel != null)
                _nameLabel.text = DisplayName;
        }

        private void ApplyColors()
        {
            if (_bodyRoot == null) return;
            var rimSr = _bodyRoot.Find("Rim")?.GetComponent<SpriteRenderer>();
            if (rimSr != null) rimSr.color = ColorSet.Rim;
            var bodySr = _bodyRoot.Find("Body")?.GetComponent<SpriteRenderer>();
            if (bodySr != null) bodySr.color = ColorSet.Body;

            if (_emblemRenderer != null)
            {
                Sprite emb = SkinCatalog.GetEmblemSprite(_activeEmblem);
                if (emb != null)
                {
                    _emblemRenderer.sprite = emb;
                    _emblemRenderer.color = Palette.WithAlpha(ColorSet.Rim, 0.92f);
                    _emblemRenderer.transform.localPosition = _activeEmblem == SkinEmblem.Visor
                        ? new Vector3(0f, 0.05f, 0f)
                        : new Vector3(0f, -0.11f, 0f);
                    _emblemRenderer.gameObject.SetActive(true);
                }
                else
                {
                    _emblemRenderer.gameObject.SetActive(false);
                }
            }

            if (_trailLine != null)
            {
                _trailLine.startColor = ColorSet.Trail;
                _trailLine.endColor = ColorSet.Trail;
            }

            if (_nameLabel != null)
            {
                _nameLabel.text = DisplayName;
                _nameLabel.color = IsHuman ? ColorSet.Body : Palette.NeutralLight;
            }
        }

        public void SpawnAt(Vector2 spawnPos, Vector2 initialDir)
        {
            transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
            ForwardDir = initialDir.sqrMagnitude > 0.01f ? initialDir.normalized : Vector2.up;
            DesiredDir = ForwardDir;

            IsAlive = true;
            IsOutsideTerritory = false;
            HasCrown = false;
            Kills = 0;
            SpawnGraceTimer = 1.0f;
            TrailCutGraceTimer = 0f;
            TrailLength = 0f;
            _trailPoints.Clear();
            if (_trailLine != null) _trailLine.positionCount = 0;

            _grid.StampCircle(EntityId, spawnPos, HomeSpawnRadius);
            gameObject.SetActive(true);
            UpdateBodyRotation(0f);
            TriggerPop();
        }

        public void SetDesiredDirection(Vector2 dir)
        {
            if (dir.sqrMagnitude > 0.001f)
                DesiredDir = dir.normalized;
        }

        public void SetCrown(bool hasCrown)
        {
            HasCrown = hasCrown;
            if (_crownTransform != null)
                _crownTransform.gameObject.SetActive(hasCrown && IsAlive);
        }

        public void TickMovement(float dt)
        {
            if (!IsAlive) return;

            if (SpawnGraceTimer > 0f)
                SpawnGraceTimer = Mathf.Max(0f, SpawnGraceTimer - dt);
            if (TrailCutGraceTimer > 0f)
                TrailCutGraceTimer = Mathf.Max(0f, TrailCutGraceTimer - dt);

            // Smooth 360-degree turn toward DesiredDir
            float curAngle = Mathf.Atan2(ForwardDir.y, ForwardDir.x) * Mathf.Rad2Deg;
            float targetAngle = Mathf.Atan2(DesiredDir.y, DesiredDir.x) * Mathf.Rad2Deg;
            float newAngle = Mathf.MoveTowardsAngle(curAngle, targetAngle, TurnSpeedDeg * dt);
            float rad = newAngle * Mathf.Deg2Rad;
            ForwardDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

            Vector2 prevPos = Position;
            Vector2 nextPos = prevPos + ForwardDir * (MoveSpeed * dt);
            transform.position = new Vector3(nextPos.x, nextPos.y, 0f);

            UpdateBodyRotation(dt);
            UpdateCrownBob();

            // Check arena border
            if (!_grid.IsInsideArena(nextPos, BodySize * 0.25f))
            {
                Die(null, "HIT THE ARENA BORDER");
                return;
            }

            bool nowInside = _grid.IsInsideOwnTerritory(EntityId, nextPos);
            if (!nowInside)
            {
                if (TrailCutGraceTimer > 0f)
                {
                    if (_trailLine != null) _trailLine.positionCount = 0;
                    return;
                }

                if (!IsOutsideTerritory || _trailPoints.Count == 0)
                {
                    IsOutsideTerritory = true;
                    _trailPoints.Clear();
                    _trailPoints.Add(prevPos);
                    _trailPoints.Add(nextPos);
                    TrailLength = Vector2.Distance(prevPos, nextPos);
                }
                else
                {
                    Vector2 lastPt = _trailPoints[_trailPoints.Count - 1];
                    float segDist = Vector2.Distance(lastPt, nextPos);
                    if (segDist >= TrailStepDistance)
                    {
                        _trailPoints.Add(nextPos);
                        TrailLength += segDist;
                    }
                }
                UpdateTrailRenderer(nextPos);
            }
            else
            {
                TrailCutGraceTimer = 0f;
                if (IsOutsideTerritory)
                {
                    // Returned to own territory -> Close Loop!
                    _trailPoints.Add(nextPos);
                    _onBeforeCapture?.Invoke(this);
                    _grid.CaptureLoop(EntityId, _trailPoints, out int newlyCaptured, out Vector2 centroid);

                    IsOutsideTerritory = false;
                    TrailLength = 0f;
                    _trailPoints.Clear();
                    if (_trailLine != null) _trailLine.positionCount = 0;

                    if (newlyCaptured > 0)
                    {
                        float pctGained = 100f * newlyCaptured / _grid.TotalArenaCells;
                        TriggerPop();
                        Vector2 fxPos = centroid.sqrMagnitude > 0.01f ? centroid : nextPos;

                        if (IsHuman)
                        {
                            _vfx?.SpawnCaptureBurst(nextPos, ColorSet.Body, Mathf.Clamp(8 + newlyCaptured / 40, 10, 26));
                            _vfx?.SpawnFloatingText(nextPos, $"+{pctGained:0.0}%", Palette.AccentGold, pctGained >= 3f ? 1.25f : 1.0f);
                            _audio?.PlayCapture(Mathf.Clamp01(pctGained / 5f));
                        }
                        else
                        {
                            _vfx?.SpawnCaptureBurst(fxPos, ColorSet.Body, 8);
                        }

                        _onCaptured?.Invoke(this, newlyCaptured, fxPos);
                    }
                }
            }
        }

        private void UpdateBodyRotation(float dt)
        {
            if (_bodyRoot == null) return;
            float angleDeg = Mathf.Atan2(ForwardDir.y, ForwardDir.x) * Mathf.Rad2Deg - 90f;
            _bodyRoot.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

            if (_eyesRoot != null)
            {
                float turnDelta = Vector2.SignedAngle(ForwardDir, DesiredDir);
                float lookShift = Mathf.Clamp(turnDelta / 45f, -1f, 1f) * 0.05f;
                _eyesRoot.localPosition = new Vector3(-lookShift, 0.06f, 0f);
            }
        }

        private void UpdateCrownBob()
        {
            if (_crownTransform != null && _crownTransform.gameObject.activeSelf)
            {
                float bob = Mathf.Sin(Time.time * 4.5f) * 0.08f;
                _crownTransform.localPosition = new Vector3(0f, 0.85f + bob, 0f);
                _crownTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 3f) * 6f);
            }
        }

        private void UpdateTrailRenderer(Vector2 liveHead)
        {
            if (_trailLine == null) return;
            int count = _trailPoints.Count;
            if (count == 0)
            {
                _trailLine.positionCount = 0;
                return;
            }

            _trailLine.positionCount = count + 1;
            for (int i = 0; i < count; i++)
                _trailLine.SetPosition(i, new Vector3(_trailPoints[i].x, _trailPoints[i].y, 0f));
            _trailLine.SetPosition(count, new Vector3(liveHead.x, liveHead.y, 0f));
        }

        public bool CheckTrailHit(Vector2 probePos, bool isSelfCheck)
        {
            if (!IsAlive || !IsOutsideTerritory || _trailPoints.Count < 2)
                return false;

            float hitSq = TrailHitRadius * TrailHitRadius;

            // For self-collision, skip the newest ~1.15 units of trail immediately behind our head
            int maxSegIndex = _trailPoints.Count - 2;
            if (isSelfCheck)
            {
                float skipArc = 0f;
                while (maxSegIndex >= 0 && skipArc < 1.15f)
                {
                    skipArc += Vector2.Distance(_trailPoints[maxSegIndex], _trailPoints[maxSegIndex + 1]);
                    maxSegIndex--;
                }
                if (maxSegIndex < 0) return false;
            }

            for (int i = 0; i <= maxSegIndex; i++)
            {
                if (DistSqToSegment(probePos, _trailPoints[i], _trailPoints[i + 1]) <= hitSq)
                    return true;
            }

            if (!isSelfCheck && _trailPoints.Count >= 1)
            {
                if (DistSqToSegment(probePos, _trailPoints[_trailPoints.Count - 1], Position) <= hitSq)
                    return true;
            }

            return false;
        }

        public void TriggerPop()
        {
            if (!gameObject.activeInHierarchy) return;
            if (_popCoroutine != null) StopCoroutine(_popCoroutine);
            _popCoroutine = StartCoroutine(PopRoutine());
        }

        private IEnumerator PopRoutine()
        {
            if (_bodyRoot == null) yield break;
            Vector3 peak = BaselineBodyScale * 1.25f;

            yield return Ease.Tween(0.08f, p =>
            {
                if (_bodyRoot != null)
                    _bodyRoot.localScale = Vector3.LerpUnclamped(BaselineBodyScale, peak, Ease.OutQuad(p));
            }, Ease.Linear, unscaled: false);

            yield return Ease.Tween(0.12f, p =>
            {
                if (_bodyRoot != null)
                    _bodyRoot.localScale = Vector3.LerpUnclamped(peak, BaselineBodyScale, Ease.OutBack(p));
            }, Ease.Linear, unscaled: false);

            if (_bodyRoot != null)
                _bodyRoot.localScale = BaselineBodyScale;
            _popCoroutine = null;
        }

        /// <summary>
        /// Breaks the exposed trail without eliminating the player.
        /// </summary>
        public void SeverTrail(PaperAgent attacker)
        {
            if (!IsAlive || !IsOutsideTerritory) return;

            _vfx?.SpawnKillBurst(Position, ColorSet.Trail, _trailPoints);
            if (IsHuman)
            {
                _vfx?.SpawnFloatingText(Position, "TRAIL CUT!", Palette.DangerRed, 1.15f);
                _audio?.PlayDeath();
            }

            IsOutsideTerritory = false;
            TrailCutGraceTimer = 0.85f;
            TrailLength = 0f;
            _trailPoints.Clear();
            if (_trailLine != null) _trailLine.positionCount = 0;
            TriggerPop();
        }

        public void Die(PaperAgent killer, string reason = null)
        {
            if (!IsAlive) return;
            IsAlive = false;
            IsOutsideTerritory = false;
            LastDeathReason = !string.IsNullOrEmpty(reason)
                ? reason
                : (killer != null && killer != this ? $"CUT BY {killer.DisplayName}" : "CROSSED YOUR OWN TRAIL");

            _vfx?.SpawnKillBurst(Position, ColorSet.Body, _trailPoints);

            if (killer != null && killer != this)
            {
                killer.Kills++;
                if (killer.IsHuman)
                {
                    _vfx?.SpawnFloatingText(Position, "ELIMINATED!", Palette.AccentGold, 1.3f);
                    _audio?.PlayKill();
                }
            }
            else if (IsHuman)
            {
                _audio?.PlayDeath();
            }

            _trailPoints.Clear();
            TrailLength = 0f;
            if (_trailLine != null) _trailLine.positionCount = 0;
            _grid.ClearEntity(EntityId);
            SetCrown(false);
            gameObject.SetActive(false);
        }

        private static float DistSqToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.00001f) return (p - a).sqrMagnitude;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + ab * t;
            return (p - proj).sqrMagnitude;
        }
    }
}
