using System.Collections.Generic;
using UnityEngine;

namespace PaperIO
{
    /// <summary>
    /// Spawns and manages the strictly capped set of collectible coins inside each match (4 per game).
    /// A coin is captured either when the player's block moves over it or encloses it inside captured territory.
    /// </summary>
    public class ArenaCoinManager : MonoBehaviour
    {
        public const int CoinsPerMatch = 4;
        private const float CapturePickupRadius = 1.35f;
        private const float MinPlayerClearance = 7.0f;
        private const float MinCoinSpacing = 7.5f;

        private sealed class CoinSlot
        {
            public GameObject Root;
            public Transform BodyTransform;
            public SpriteRenderer HaloRenderer;
            public Vector2 Position;
            public bool Collected;
            public float PhaseOffset;
        }

        private readonly List<CoinSlot> _slots = new List<CoinSlot>(CoinsPerMatch);
        private float _animTime;

        public int CoinsCapturedThisMatch { get; private set; }
        public int CoinsEarnedThisMatch { get; private set; }
        public int RemainingCoins => CoinsPerMatch - CoinsCapturedThisMatch;

        public void ClearCoins()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Root != null)
                    Destroy(_slots[i].Root);
            }
            _slots.Clear();
            CoinsCapturedThisMatch = 0;
            CoinsEarnedThisMatch = 0;
        }

        public void SpawnMatchCoins(Vector2 playerStart)
        {
            ClearCoins();
            _animTime = 0f;

            float maxR = TerritoryGrid.ArenaRadius - 3.2f;
            float baseAngle = Random.Range(0f, Mathf.PI * 2f);

            for (int i = 0; i < CoinsPerMatch; i++)
            {
                Vector2 pos = PickCoinPosition(i, baseAngle, maxR, playerStart);
                CreateCoinVisual(i, pos);
            }
        }

        public bool Tick(float dt, PaperAgent player, TerritoryGrid grid, VfxManager vfx, AudioSynth audio)
        {
            if (_slots.Count == 0) return false;
            _animTime += dt;

            bool capturedAny = false;
            float radiusSq = CapturePickupRadius * CapturePickupRadius;

            for (int i = 0; i < _slots.Count; i++)
            {
                CoinSlot slot = _slots[i];
                if (slot.Collected || slot.Root == null) continue;

                // Subtle arcade hover & halo pulse
                float wave = Mathf.Sin(_animTime * 3.6f + slot.PhaseOffset);
                if (slot.BodyTransform != null)
                {
                    slot.BodyTransform.localPosition = new Vector3(0f, wave * 0.09f, 0f);
                    float scale = 1f + 0.08f * Mathf.Sin(_animTime * 4.8f + slot.PhaseOffset);
                    slot.BodyTransform.localScale = new Vector3(scale, scale, 1f);
                }
                if (slot.HaloRenderer != null)
                {
                    float haloPulse = 0.28f + 0.20f * (0.5f + 0.5f * Mathf.Sin(_animTime * 3.2f + slot.PhaseOffset));
                    slot.HaloRenderer.color = Palette.WithAlpha(Palette.AccentGold, haloPulse);
                }

                if (player == null || !player.IsAlive) continue;

                // Capture by direct block overlap OR enclosing the coin inside player's territory
                bool hitByBlock = (player.Position - slot.Position).sqrMagnitude <= radiusSq;
                bool enclosedByTerritory = grid != null && grid.GetCellOwner(slot.Position) == player.EntityId;

                if (hitByBlock || enclosedByTerritory)
                {
                    slot.Collected = true;
                    slot.Root.SetActive(false);

                    int earned = PlayerEconomy.AwardArenaCoin();
                    CoinsCapturedThisMatch++;
                    CoinsEarnedThisMatch += earned;
                    capturedAny = true;

                    vfx?.SpawnCaptureBurst(slot.Position, Palette.AccentGold, 16);
                    string label = earned > 1 ? $"+{earned} COINS (VIP)" : "+1 COIN";
                    vfx?.SpawnFloatingText(slot.Position + Vector2.up * 0.45f, label, Palette.AccentGold, 1.15f);
                    audio?.PlayCoinPickup();
                }
            }

            return capturedAny;
        }

        public bool TryGetFirstActiveCoinPosition(out Vector2 pos)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (!_slots[i].Collected)
                {
                    pos = _slots[i].Position;
                    return true;
                }
            }
            pos = Vector2.zero;
            return false;
        }

        private Vector2 PickCoinPosition(int quadrantIndex, float baseAngle, float maxR, Vector2 playerStart)
        {
            float sectorCenter = baseAngle + quadrantIndex * (Mathf.PI * 0.5f);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float angle = sectorCenter + Random.Range(-0.48f, 0.48f);
                float radius = Random.Range(7.2f, maxR);
                Vector2 candidate = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                if ((candidate - playerStart).sqrMagnitude < MinPlayerClearance * MinPlayerClearance)
                    continue;

                bool tooClose = false;
                for (int j = 0; j < _slots.Count; j++)
                {
                    if ((candidate - _slots[j].Position).sqrMagnitude < MinCoinSpacing * MinCoinSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (!tooClose) return candidate;
            }

            // Deterministic quadrant fallback inside arena bounds
            return new Vector2(Mathf.Cos(sectorCenter), Mathf.Sin(sectorCenter)) * Mathf.Min(maxR - 1f, 12.5f);
        }

        private void CreateCoinVisual(int index, Vector2 pos)
        {
            var root = new GameObject($"ArenaCoin_{index}");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(pos.x, pos.y, 0f);

            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(root.transform, false);
            shadowGo.transform.localPosition = new Vector3(0.08f, -0.14f, 0f);
            shadowGo.transform.localScale = Vector3.one * 1.05f;
            var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = ProceduralSprites.Circle;
            shadowSr.color = Palette.Shadow;
            shadowSr.sortingOrder = -2;

            var haloGo = new GameObject("Halo");
            haloGo.transform.SetParent(root.transform, false);
            haloGo.transform.localScale = Vector3.one * 1.65f;
            var haloSr = haloGo.AddComponent<SpriteRenderer>();
            haloSr.sprite = ProceduralSprites.Ring;
            haloSr.color = Palette.WithAlpha(Palette.AccentGold, 0.40f);
            haloSr.sortingOrder = -1;

            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(root.transform, false);
            var bodySr = bodyGo.AddComponent<SpriteRenderer>();
            bodySr.sprite = ProceduralSprites.Coin;
            bodySr.color = Palette.AccentGold;
            bodySr.sortingOrder = 5;

            var rimGo = new GameObject("InnerSpark");
            rimGo.transform.SetParent(bodyGo.transform, false);
            rimGo.transform.localScale = Vector3.one * 0.48f;
            var rimSr = rimGo.AddComponent<SpriteRenderer>();
            rimSr.sprite = ProceduralSprites.EmblemStar;
            rimSr.color = Palette.NeutralLight;
            rimSr.sortingOrder = 6;

            _slots.Add(new CoinSlot
            {
                Root = root,
                BodyTransform = bodyGo.transform,
                HaloRenderer = haloSr,
                Position = pos,
                Collected = false,
                PhaseOffset = index * 1.4f
            });
        }
    }
}
