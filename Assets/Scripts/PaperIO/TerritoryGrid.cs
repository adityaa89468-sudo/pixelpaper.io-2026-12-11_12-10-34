using System.Collections.Generic;
using UnityEngine;

namespace PaperIO
{
    /// <summary>
    /// Grid-backed Paper.io 2 territory & flood-fill capture engine.
    /// Maintains a 320x320 arena grid with preallocated BFS buffers (zero GC per capture)
    /// and renders both an anti-aliased territory texture and a matched cutout drop-shadow.
    /// </summary>
    public class TerritoryGrid : MonoBehaviour
    {
        public const int GridSize = 448;
        public const float WorldHalfExtent = 32.0f;
        public const float ArenaRadius = 30.0f;
        public const int MaxEntities = 16;

        private const float WorldSize = WorldHalfExtent * 2f;
        private const float CellSize = WorldSize / GridSize;
        private const float InvCellSize = GridSize / WorldSize;

        private byte[] _owner;
        private byte[] _visited;
        private bool[] _insideArena;
        private int[] _bfsQueue;
        private int[] _cellCounts;
        private Color32[] _fillPixels;
        private Color32[] _shadowPixels;
        private Color32[] _entityColors;

        private Texture2D _fillTexture;
        private Texture2D _shadowTexture;
        private SpriteRenderer _fillRenderer;
        private SpriteRenderer _shadowRenderer;
        private bool _textureDirty;
        private float _lastTextureApplyTime;

        public int TotalArenaCells { get; private set; }

        public void Initialize()
        {
            int total = GridSize * GridSize;
            _owner = new byte[total];
            _visited = new byte[total];
            _insideArena = new bool[total];
            _bfsQueue = new int[total];
            _cellCounts = new int[MaxEntities];
            _fillPixels = new Color32[total];
            _shadowPixels = new Color32[total];
            _entityColors = new Color32[MaxEntities];

            float rSq = ArenaRadius * ArenaRadius;
            int arenaCount = 0;
            for (int y = 0; y < GridSize; y++)
            {
                float wy = CellToWorldCenter(y);
                for (int x = 0; x < GridSize; x++)
                {
                    float wx = CellToWorldCenter(x);
                    bool inside = (wx * wx + wy * wy) <= rSq;
                    _insideArena[y * GridSize + x] = inside;
                    if (inside) arenaCount++;
                }
            }
            TotalArenaCells = Mathf.Max(1, arenaCount);

            _fillTexture = new Texture2D(GridSize, GridSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _shadowTexture = new Texture2D(GridSize, GridSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            BuildArenaVisuals();
            ResetGrid();
        }

        private void BuildArenaVisuals()
        {
            // Arena base disc + SpriteMask so the tiled grid stays strictly circular
            var floorGo = new GameObject("ArenaFloor");
            floorGo.transform.SetParent(transform, false);
            var floorSr = floorGo.AddComponent<SpriteRenderer>();
            floorSr.sprite = ProceduralSprites.Circle;
            floorSr.color = Palette.ArenaFloor;
            floorSr.sortingOrder = -30;
            floorGo.transform.localScale = Vector3.one * (ArenaRadius * 2f);

            var maskGo = new GameObject("ArenaMask");
            maskGo.transform.SetParent(transform, false);
            var mask = maskGo.AddComponent<SpriteMask>();
            mask.sprite = ProceduralSprites.Circle;
            maskGo.transform.localScale = Vector3.one * (ArenaRadius * 2f);

            var gridGo = new GameObject("ArenaGrid");
            gridGo.transform.SetParent(transform, false);
            var gridSr = gridGo.AddComponent<SpriteRenderer>();
            gridSr.sprite = ProceduralSprites.GridTile;
            gridSr.drawMode = SpriteDrawMode.Tiled;
            gridSr.size = new Vector2(ArenaRadius * 2.1f, ArenaRadius * 2.1f);
            gridSr.color = Palette.White;
            gridSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            gridSr.sortingOrder = -25;

            // Danger border ring
            var rimGo = new GameObject("ArenaDangerBorder");
            rimGo.transform.SetParent(transform, false);
            var rimSr = rimGo.AddComponent<SpriteRenderer>();
            rimSr.sprite = ProceduralSprites.Ring;
            rimSr.color = Palette.DangerBorder;
            rimSr.sortingOrder = 4;
            rimGo.transform.localScale = Vector3.one * (ArenaRadius * 2.02f);

            // Outer frame ring
            var outerRimGo = new GameObject("ArenaOuterRim");
            outerRimGo.transform.SetParent(transform, false);
            var outerRimSr = outerRimGo.AddComponent<SpriteRenderer>();
            outerRimSr.sprite = ProceduralSprites.Ring;
            outerRimSr.color = Palette.ArenaRim;
            outerRimSr.sortingOrder = -28;
            outerRimGo.transform.localScale = Vector3.one * (ArenaRadius * 2.06f);

            // Territory Shadow Layer
            var shadowGo = new GameObject("TerritoryShadow");
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = new Vector3(0.18f, -0.24f, 0f);
            _shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
            _shadowRenderer.sprite = Sprite.Create(
                _shadowTexture,
                new Rect(0, 0, GridSize, GridSize),
                new Vector2(0.5f, 0.5f),
                GridSize / WorldSize);
            _shadowRenderer.color = Palette.White;
            _shadowRenderer.sortingOrder = -12;

            // Territory Fill Layer
            var fillGo = new GameObject("TerritoryFill");
            fillGo.transform.SetParent(transform, false);
            _fillRenderer = fillGo.AddComponent<SpriteRenderer>();
            _fillRenderer.sprite = Sprite.Create(
                _fillTexture,
                new Rect(0, 0, GridSize, GridSize),
                new Vector2(0.5f, 0.5f),
                GridSize / WorldSize);
            _fillRenderer.color = Palette.White;
            _fillRenderer.sortingOrder = -8;
        }

        public void RegisterEntityColor(int entityId, Color territoryColor)
        {
            if (entityId > 0 && entityId < MaxEntities)
                _entityColors[entityId] = territoryColor;
        }

        public void ResetGrid()
        {
            System.Array.Clear(_owner, 0, _owner.Length);
            System.Array.Clear(_cellCounts, 0, _cellCounts.Length);
            _textureDirty = true;
            FlushTexture(force: true);
        }

        public void LateUpdate()
        {
            if (_textureDirty && Time.unscaledTime - _lastTextureApplyTime >= 0.016f)
            {
                FlushTexture(force: false);
            }
        }

        public bool IsInsideArena(Vector2 worldPos, float margin = 0f)
        {
            float r = ArenaRadius - margin;
            return worldPos.sqrMagnitude <= r * r;
        }

        public bool IsInsideOwnTerritory(int entityId, Vector2 worldPos)
        {
            if (!WorldToCell(worldPos, out int cx, out int cy)) return false;
            return _owner[cy * GridSize + cx] == entityId;
        }

        public int GetCellOwner(Vector2 worldPos)
        {
            if (!WorldToCell(worldPos, out int cx, out int cy)) return 0;
            return _owner[cy * GridSize + cx];
        }

        public float GetPercentage(int entityId)
        {
            if (entityId <= 0 || entityId >= MaxEntities) return 0f;
            return 100f * _cellCounts[entityId] / TotalArenaCells;
        }

        public int GetCellCount(int entityId)
        {
            if (entityId <= 0 || entityId >= MaxEntities) return 0;
            return _cellCounts[entityId];
        }

        public float GetTotalClaimedPercentage()
        {
            int sum = 0;
            for (int i = 1; i < MaxEntities; i++) sum += _cellCounts[i];
            return 100f * sum / TotalArenaCells;
        }

        public int StampCircle(int entityId, Vector2 worldPos, float radius)
        {
            int gained = 0;
            int minX = Mathf.Max(1, WorldToCellCoord(worldPos.x - radius));
            int maxX = Mathf.Min(GridSize - 2, WorldToCellCoord(worldPos.x + radius));
            int minY = Mathf.Max(1, WorldToCellCoord(worldPos.y - radius));
            int maxY = Mathf.Min(GridSize - 2, WorldToCellCoord(worldPos.y + radius));
            float rSq = radius * radius;

            for (int y = minY; y <= maxY; y++)
            {
                float dy = CellToWorldCenter(y) - worldPos.y;
                for (int x = minX; x <= maxX; x++)
                {
                    int idx = y * GridSize + x;
                    if (!_insideArena[idx]) continue;
                    float dx = CellToWorldCenter(x) - worldPos.x;
                    if (dx * dx + dy * dy <= rSq)
                    {
                        byte prev = _owner[idx];
                        if (prev != entityId)
                        {
                            if (prev != 0) _cellCounts[prev]--;
                            _owner[idx] = (byte)entityId;
                            _cellCounts[entityId]++;
                            gained++;
                        }
                    }
                }
            }

            if (gained > 0) _textureDirty = true;
            return gained;
        }

        public void ClearEntity(int entityId)
        {
            if (entityId <= 0 || entityId >= MaxEntities) return;
            if (_cellCounts[entityId] == 0) return;

            for (int i = 0; i < _owner.Length; i++)
            {
                if (_owner[i] == entityId)
                    _owner[i] = 0;
            }
            _cellCounts[entityId] = 0;
            _textureDirty = true;
        }

        /// <summary>
        /// Rasterizes a closed trail polyline and runs a zero-GC exterior BFS flood-fill
        /// so all enclosed pockets (neutral or enemy) are captured by entityId.
        /// </summary>
        public void CaptureLoop(int entityId, IReadOnlyList<Vector2> trailPoints, out int newlyCapturedCells, out Vector2 captureCentroid)
        {
            newlyCapturedCells = 0;
            captureCentroid = Vector2.zero;
            if (entityId <= 0 || entityId >= MaxEntities || trailPoints == null || trailPoints.Count == 0)
                return;

            Vector2 sumPos = Vector2.zero;

            // 1. Rasterize trail segments with a 2-cell brush so no diagonal holes exist
            for (int i = 0; i < trailPoints.Count; i++)
            {
                Vector2 a = trailPoints[i];
                Vector2 b = i + 1 < trailPoints.Count ? trailPoints[i + 1] : a;
                float dist = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(dist / (CellSize * 0.45f)));

                for (int s = 0; s <= steps; s++)
                {
                    Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                    if (!WorldToCell(p, out int cx, out int cy)) continue;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        int ny = cy + oy;
                        if (ny <= 0 || ny >= GridSize - 1) continue;
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int nx = cx + ox;
                            if (nx <= 0 || nx >= GridSize - 1) continue;
                            int idx = ny * GridSize + nx;
                            if (!_insideArena[idx]) continue;

                            byte prev = _owner[idx];
                            if (prev != entityId)
                            {
                                if (prev != 0) _cellCounts[prev]--;
                                _owner[idx] = (byte)entityId;
                                _cellCounts[entityId]++;
                                newlyCapturedCells++;
                                sumPos += new Vector2(CellToWorldCenter(nx), CellToWorldCenter(ny));
                            }
                        }
                    }
                }
            }

            // 2. Exterior BFS flood-fill from the grid boundary
            System.Array.Clear(_visited, 0, _visited.Length);
            int head = 0;
            int tail = 0;

            for (int x = 0; x < GridSize; x++)
            {
                EnqueueIfOpen(x, 0, entityId, ref tail);
                EnqueueIfOpen(x, GridSize - 1, entityId, ref tail);
            }
            for (int y = 1; y < GridSize - 1; y++)
            {
                EnqueueIfOpen(0, y, entityId, ref tail);
                EnqueueIfOpen(GridSize - 1, y, entityId, ref tail);
            }

            while (head < tail)
            {
                int idx = _bfsQueue[head++];
                int x = idx % GridSize;
                int y = idx / GridSize;

                if (x > 0)            EnqueueIfOpen(x - 1, y, entityId, ref tail);
                if (x < GridSize - 1) EnqueueIfOpen(x + 1, y, entityId, ref tail);
                if (y > 0)            EnqueueIfOpen(x, y - 1, entityId, ref tail);
                if (y < GridSize - 1) EnqueueIfOpen(x, y + 1, entityId, ref tail);
            }

            // 3. Any unvisited cell inside the arena belongs to the closed loop
            for (int y = 1; y < GridSize - 1; y++)
            {
                int row = y * GridSize;
                float wy = CellToWorldCenter(y);
                for (int x = 1; x < GridSize - 1; x++)
                {
                    int idx = row + x;
                    if (_visited[idx] == 0 && _insideArena[idx])
                    {
                        byte prev = _owner[idx];
                        if (prev != entityId)
                        {
                            if (prev != 0) _cellCounts[prev]--;
                            _owner[idx] = (byte)entityId;
                            _cellCounts[entityId]++;
                            newlyCapturedCells++;
                            sumPos += new Vector2(CellToWorldCenter(x), wy);
                        }
                    }
                }
            }

            if (newlyCapturedCells > 0)
            {
                captureCentroid = sumPos / newlyCapturedCells;
                _textureDirty = true;
            }
        }

        private void EnqueueIfOpen(int x, int y, int entityId, ref int tail)
        {
            int idx = y * GridSize + x;
            if (_visited[idx] != 0 || _owner[idx] == entityId) return;
            _visited[idx] = 1;
            _bfsQueue[tail++] = idx;
        }

        public Vector2 FindNearestOwnTerritoryPoint(int entityId, Vector2 fromWorld, Vector2 fallback)
        {
            if (entityId <= 0 || _cellCounts[entityId] == 0) return fallback;

            if (!WorldToCell(fromWorld, out int startX, out int startY))
                return fallback;

            // Expanding coarse stride search for fast AI homing
            float bestDistSq = float.MaxValue;
            Vector2 best = fallback;
            const int stride = 4;

            for (int y = 2; y < GridSize - 2; y += stride)
            {
                int row = y * GridSize;
                float wy = CellToWorldCenter(y);
                float dy = wy - fromWorld.y;
                for (int x = 2; x < GridSize - 2; x += stride)
                {
                    if (_owner[row + x] != entityId) continue;
                    float wx = CellToWorldCenter(x);
                    float dx = wx - fromWorld.x;
                    float dSq = dx * dx + dy * dy;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = new Vector2(wx, wy);
                    }
                }
            }

            return best;
        }

        public bool TryFindSafeSpawnPoint(IReadOnlyList<Vector2> avoidPositions, float minClearance, out Vector2 spawnPos)
        {
            float maxR = ArenaRadius - 4.2f;
            float minClearSq = minClearance * minClearance;
            Vector2 bestCandidate = Vector2.zero;
            float bestScore = -1f;

            for (int attempt = 0; attempt < 48; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float r = Mathf.Sqrt(Random.value) * maxR;
                Vector2 candidate = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);

                float nearestSq = float.MaxValue;
                if (avoidPositions != null)
                {
                    for (int i = 0; i < avoidPositions.Count; i++)
                    {
                        float dSq = (candidate - avoidPositions[i]).sqrMagnitude;
                        if (dSq < nearestSq) nearestSq = dSq;
                    }
                }

                bool neutralBonus = GetCellOwner(candidate) == 0;
                float score = nearestSq + (neutralBonus ? 16f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCandidate = candidate;
                }

                if (nearestSq >= minClearSq && neutralBonus)
                {
                    spawnPos = candidate;
                    return true;
                }
            }

            spawnPos = bestCandidate;
            return bestScore > 4f;
        }

        public void FlushTexture(bool force)
        {
            if (!_textureDirty && !force) return;
            _textureDirty = false;
            _lastTextureApplyTime = Time.unscaledTime;

            Color32 shadowCol = Palette.TerritoryShadow;
            Color32 shadowTransparent = new Color32(shadowCol.r, shadowCol.g, shadowCol.b, 0);

            for (int y = 0; y < GridSize; y++)
            {
                int row = y * GridSize;
                for (int x = 0; x < GridSize; x++)
                {
                    int idx = row + x;
                    byte id = _owner[idx];
                    if (id != 0)
                    {
                        _fillPixels[idx] = _entityColors[id];
                        _shadowPixels[idx] = shadowCol;
                    }
                    else
                    {
                        // Match neighbor RGB on transparent edge cells to prevent bilinear dark fringing
                        byte neighbor = 0;
                        if (x > 0 && _owner[idx - 1] != 0) neighbor = _owner[idx - 1];
                        else if (x < GridSize - 1 && _owner[idx + 1] != 0) neighbor = _owner[idx + 1];
                        else if (y > 0 && _owner[idx - GridSize] != 0) neighbor = _owner[idx - GridSize];
                        else if (y < GridSize - 1 && _owner[idx + GridSize] != 0) neighbor = _owner[idx + GridSize];

                        if (neighbor != 0)
                        {
                            Color32 nc = _entityColors[neighbor];
                            _fillPixels[idx] = new Color32(nc.r, nc.g, nc.b, 0);
                        }
                        else
                        {
                            _fillPixels[idx] = new Color32(0, 0, 0, 0);
                        }

                        _shadowPixels[idx] = shadowTransparent;
                    }
                }
            }

            _fillTexture.SetPixels32(_fillPixels);
            _fillTexture.Apply(false);

            _shadowTexture.SetPixels32(_shadowPixels);
            _shadowTexture.Apply(false);
        }

        private bool WorldToCell(Vector2 worldPos, out int cx, out int cy)
        {
            cx = WorldToCellCoord(worldPos.x);
            cy = WorldToCellCoord(worldPos.y);
            return cx >= 0 && cx < GridSize && cy >= 0 && cy < GridSize;
        }

        private int WorldToCellCoord(float w)
        {
            return Mathf.FloorToInt((w + WorldHalfExtent) * InvCellSize);
        }

        private float CellToWorldCenter(int c)
        {
            return -WorldHalfExtent + (c + 0.5f) * CellSize;
        }
    }
}
