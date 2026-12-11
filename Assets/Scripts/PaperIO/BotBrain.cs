using System.Collections.Generic;
using UnityEngine;

namespace PaperIO
{
    /// <summary>
    /// AI difficulty tiers for Paper.io 2 rivals.
    /// </summary>
    public enum BotDifficulty
    {
        Easy,    // Timid, shorter trails, less aggressive, poor threat awareness
        Medium,  // Balanced, moderate trail lengths, opportunistic, decent awareness
        Hard     // Aggressive, long trails, active hunting, excellent threat detection, tactical
    }

    /// <summary>
    /// AI personality archetype that modifies base difficulty behavior.
    /// </summary>
    public enum BotArchetype
    {
        Balanced,   // Standard behavior for difficulty
        Aggressive, // Favors hunting, longer trails, more attacks
        Defensive,  // Favors territory safety, shorter trails, retreats early
        Expansive,  // Prioritizes claiming empty space, loops wide
        Hunter      // Specializes in cutting enemy trails, pursues aggressively
    }

    /// <summary>
    /// Enhanced AI brain for Paper.io 2 rivals with difficulty tiers and archetypes.
    /// Features: independent movement, territory expansion, enemy detection, attack/defense behavior,
    /// tactical decision-making, threat assessment, and strategic loop carving.
    /// </summary>
    public class BotBrain : MonoBehaviour
    {
        private PaperAgent _agent;
        private TerritoryGrid _grid;
        private IReadOnlyList<PaperAgent> _allAgents;

        // Difficulty & Personality
        private BotDifficulty _difficulty = BotDifficulty.Medium;
        private BotArchetype _archetype = BotArchetype.Balanced;

        // Runtime state
        private float _targetMaxTrail;
        private float _decisionTimer;
        private float _wanderAngleOffset;
        private float _wanderSpeed;
        private bool _returningHome;
        private float _huntCooldown;
        private float _expansionCooldown;
        private Vector2 _lastKnownPreyPos;
        private float _preyTrackingTimer;
        private int _stuckCounter;
        private Vector2 _lastPos;
        private float _stuckTimer;

        // Strategic state
        private BotStrategy _currentStrategy = BotStrategy.Idle;
        private float _strategyTimer;
        private Vector2 _strategicTarget;

        // Difficulty-tuned parameters (set in ApplyDifficultyParams)
        private float _baseMaxTrail;
        private float _maxTrailVariance;
        private float _decisionInterval;
        private float _borderAvoidanceDist;
        private float _threatDetectionRadius;
        private float _huntRange;
        private float _huntChance;
        private float _expansionChance;
        private float _returnHomeTrailThreshold;
        private float _aggressionBias;
        private float _cautionBias;
        private float _lookaheadTime;
        private float _wallAvoidanceStrength;
        private int _trailSampleStride;

        public BotDifficulty Difficulty => _difficulty;
        public BotArchetype Archetype => _archetype;
        public BotStrategy CurrentStrategy => _currentStrategy;

        public void Initialize(PaperAgent agent, TerritoryGrid grid, IReadOnlyList<PaperAgent> allAgents, BotDifficulty difficulty = BotDifficulty.Medium, BotArchetype archetype = BotArchetype.Balanced)
        {
            _agent = agent;
            _grid = grid;
            _allAgents = allAgents;
            _difficulty = difficulty;
            _archetype = archetype;
            ApplyDifficultyParams();
            RollPersonality();
        }

        public void SetDifficulty(BotDifficulty difficulty, BotArchetype archetype = BotArchetype.Balanced)
        {
            _difficulty = difficulty;
            _archetype = archetype;
            ApplyDifficultyParams();
            RollPersonality();
        }

        private void ApplyDifficultyParams()
        {
            switch (_difficulty)
            {
                case BotDifficulty.Easy:
                    _baseMaxTrail = 3.5f;
                    _maxTrailVariance = 1.5f;
                    _decisionInterval = 0.18f;
                    _borderAvoidanceDist = 3.5f;
                    _threatDetectionRadius = 3.0f;
                    _huntRange = 4.0f;
                    _huntChance = 0.15f;
                    _expansionChance = 0.25f;
                    _returnHomeTrailThreshold = 0.55f;
                    _aggressionBias = 0.2f;
                    _cautionBias = 0.8f;
                    _lookaheadTime = 0.4f;
                    _wallAvoidanceStrength = 1.2f;
                    _trailSampleStride = 4;
                    break;

                case BotDifficulty.Medium:
                    _baseMaxTrail = 5.5f;
                    _maxTrailVariance = 2.5f;
                    _decisionInterval = 0.12f;
                    _borderAvoidanceDist = 2.8f;
                    _threatDetectionRadius = 4.5f;
                    _huntRange = 6.5f;
                    _huntChance = 0.35f;
                    _expansionChance = 0.4f;
                    _returnHomeTrailThreshold = 0.65f;
                    _aggressionBias = 0.5f;
                    _cautionBias = 0.5f;
                    _lookaheadTime = 0.55f;
                    _wallAvoidanceStrength = 1.0f;
                    _trailSampleStride = 3;
                    break;

                case BotDifficulty.Hard:
                    _baseMaxTrail = 8.5f;
                    _maxTrailVariance = 3.5f;
                    _decisionInterval = 0.08f;
                    _borderAvoidanceDist = 2.2f;
                    _threatDetectionRadius = 6.0f;
                    _huntRange = 9.0f;
                    _huntChance = 0.6f;
                    _expansionChance = 0.55f;
                    _returnHomeTrailThreshold = 0.75f;
                    _aggressionBias = 0.75f;
                    _cautionBias = 0.25f;
                    _lookaheadTime = 0.7f;
                    _wallAvoidanceStrength = 0.8f;
                    _trailSampleStride = 2;
                    break;
            }

            // Archetype modifiers
            switch (_archetype)
            {
                case BotArchetype.Aggressive:
                    _baseMaxTrail *= 1.25f;
                    _huntChance *= 1.5f;
                    _aggressionBias = Mathf.Min(1f, _aggressionBias * 1.4f);
                    _cautionBias *= 0.7f;
                    _returnHomeTrailThreshold *= 0.85f;
                    break;
                case BotArchetype.Defensive:
                    _baseMaxTrail *= 0.8f;
                    _huntChance *= 0.6f;
                    _aggressionBias *= 0.6f;
                    _cautionBias = Mathf.Min(1f, _cautionBias * 1.3f);
                    _returnHomeTrailThreshold *= 1.2f;
                    _borderAvoidanceDist *= 1.2f;
                    break;
                case BotArchetype.Expansive:
                    _baseMaxTrail *= 1.15f;
                    _expansionChance *= 1.4f;
                    _huntChance *= 0.8f;
                    _aggressionBias *= 0.8f;
                    break;
                case BotArchetype.Hunter:
                    _huntChance *= 1.8f;
                    _huntRange *= 1.2f;
                    _aggressionBias = Mathf.Min(1f, _aggressionBias * 1.5f);
                    _cautionBias *= 0.6f;
                    _baseMaxTrail *= 1.1f;
                    break;
            }
        }

        public void RollPersonality()
        {
            _targetMaxTrail = _baseMaxTrail + Random.Range(-_maxTrailVariance, _maxTrailVariance);
            _wanderAngleOffset = Random.Range(-45f, 45f);
            _wanderSpeed = Random.Range(1.2f, 3.0f) * (Random.value > 0.5f ? 1f : -1f);
            _returningHome = false;
            _decisionTimer = Random.Range(0f, _decisionInterval);
            _huntCooldown = Random.Range(0f, 1f);
            _expansionCooldown = Random.Range(0f, 1f);
            _preyTrackingTimer = 0f;
            _stuckCounter = 0;
            _lastPos = _agent != null ? _agent.Position : Vector2.zero;
            _stuckTimer = 0f;
            _currentStrategy = BotStrategy.Idle;
            _strategyTimer = 0f;
        }

        public void Tick(float dt)
        {
            if (_agent == null || !_agent.IsAlive) return;

            _decisionTimer -= dt;
            _huntCooldown -= dt;
            _expansionCooldown -= dt;
            _preyTrackingTimer -= dt;
            _stuckTimer += dt;
            _strategyTimer -= dt;

            Vector2 pos = _agent.Position;

            // Stuck detection
            if ((pos - _lastPos).sqrMagnitude < 0.01f)
            {
                _stuckCounter++;
                if (_stuckCounter > 15)
                {
                    _stuckCounter = 0;
                    _returningHome = true; // Force return if stuck
                }
            }
            else
            {
                _stuckCounter = 0;
            }
            _lastPos = pos;

            // 1. Urgent arena border avoidance (highest priority)
            float distFromCenter = pos.magnitude;
            float arenaRadius = TerritoryGrid.ArenaRadius;
            if (distFromCenter > arenaRadius - _borderAvoidanceDist)
            {
                Vector2 inward = (-pos).normalized;
                // Add slight curve to avoid oscillating
                float curve = Mathf.Sin(Time.time * 3f + _agent.EntityId * 13f) * 0.3f;
                Vector2 curved = (inward + new Vector2(-inward.y, inward.x) * curve).normalized;
                _agent.SetDesiredDirection(curved);
                return;
            }

            // 2. Wall collision prediction - look ahead and steer away
            if (PredictWallCollision(pos, _agent.ForwardDir, _lookaheadTime, out Vector2 avoidDir))
            {
                float strength = _wallAvoidanceStrength;
                Vector2 blended = Vector2.Lerp(_agent.ForwardDir, avoidDir, strength * 0.5f).normalized;
                _agent.SetDesiredDirection(blended);
                return;
            }

            // 3. Strategy update (periodic high-level decision)
            if (_strategyTimer <= 0f)
            {
                UpdateStrategy();
            }

            // 4. Execute current strategy
            ExecuteStrategy(dt);

            // 5. If no strategy gave a direction, fall back to default behavior
            if (_decisionTimer > 0f) return;
            _decisionTimer = _decisionInterval;

            DefaultBehavior();
        }

        private void UpdateStrategy()
        {
            // Choose strategy based on situation, difficulty, and archetype
            float myTerritoryPct = _grid.GetPercentage(_agent.EntityId);
            float totalClaimedPct = _grid.GetTotalClaimedPercentage();
            bool hasSpace = totalClaimedPct < 85f;
            int enemiesNearby = CountEnemiesInRadius(8f);
            bool threatened = IsEnemyNearTrail(_threatDetectionRadius);

            // Strategy weights
            float expandWeight = hasSpace ? _expansionChance : 0.1f;
            float huntWeight = _huntChance * (enemiesNearby > 0 ? 1.5f : 0.5f);
            float defendWeight = threatened ? _cautionBias : 0.2f;
            float patrolWeight = 0.3f;

            // Archetype boosts
            switch (_archetype)
            {
                case BotArchetype.Aggressive: huntWeight *= 1.5f; break;
                case BotArchetype.Defensive: defendWeight *= 1.8f; expandWeight *= 0.7f; break;
                case BotArchetype.Expansive: expandWeight *= 2f; huntWeight *= 0.6f; break;
                case BotArchetype.Hunter: huntWeight *= 2.5f; break;
            }

            // Difficulty scaling
            if (_difficulty == BotDifficulty.Easy) { expandWeight *= 1.2f; huntWeight *= 0.5f; defendWeight *= 1.3f; }
            else if (_difficulty == BotDifficulty.Hard) { huntWeight *= 1.3f; expandWeight *= 1.1f; }

            float total = expandWeight + huntWeight + defendWeight + patrolWeight;
            float roll = Random.value * total;

            if (roll < expandWeight)
            {
                _currentStrategy = BotStrategy.Expand;
                _strategicTarget = FindExpansionTarget();
            }
            else if (roll < expandWeight + huntWeight && enemiesNearby > 0)
            {
                _currentStrategy = BotStrategy.Hunt;
                _strategicTarget = FindHuntTarget();
            }
            else if (roll < expandWeight + huntWeight + defendWeight)
            {
                _currentStrategy = BotStrategy.Defend;
            }
            else
            {
                _currentStrategy = BotStrategy.Patrol;
            }

            _strategyTimer = Random.Range(2f, 5f);
        }

        private void ExecuteStrategy(float dt)
        {
            switch (_currentStrategy)
            {
                case BotStrategy.Expand:
                    ExecuteExpand();
                    break;
                case BotStrategy.Hunt:
                    ExecuteHunt();
                    break;
                case BotStrategy.Defend:
                    ExecuteDefend();
                    break;
                case BotStrategy.Patrol:
                    ExecutePatrol();
                    break;
            }
        }

        private void ExecuteExpand()
        {
            // Move toward unclaimed or weakly claimed territory
            if (_strategicTarget != Vector2.zero)
            {
                Vector2 toTarget = _strategicTarget - _agent.Position;
                if (toTarget.sqrMagnitude > 0.5f)
                {
                    // Arc toward target smoothly
                    Vector2 desired = toTarget.normalized;
                    Vector2 smoothed = Vector2.Lerp(_agent.ForwardDir, desired, 0.3f).normalized;
                    _agent.SetDesiredDirection(smoothed);
                    return;
                }
            }
            // Target reached or invalid - find new one next strategy tick
        }

        private void ExecuteHunt()
        {
            // Actively pursue enemy trail
            if (TryFindPreyTrailDirection(_huntRange, out Vector2 huntDir))
            {
                _lastKnownPreyPos = _agent.Position + huntDir * 5f;
                _preyTrackingTimer = 2f;
                _agent.SetDesiredDirection(huntDir);
                return;
            }

            // Lost prey - go to last known position
            if (_preyTrackingTimer > 0f && _lastKnownPreyPos != Vector2.zero)
            {
                Vector2 toLast = _lastKnownPreyPos - _agent.Position;
                if (toLast.sqrMagnitude > 1f)
                {
                    _agent.SetDesiredDirection(toLast.normalized);
                    return;
                }
                else
                {
                    _preyTrackingTimer = 0f;
                }
            }
        }

        private void ExecuteDefend()
        {
            // Return home aggressively, cut corners
            _returningHome = true;
            Vector2 homePt = _grid.FindNearestOwnTerritoryPoint(_agent.EntityId, _agent.Position, Vector2.zero);
            Vector2 toHome = homePt - _agent.Position;
            if (toHome.sqrMagnitude > 0.1f)
            {
                // Take more direct path when defending
                _agent.SetDesiredDirection(toHome.normalized);
            }
        }

        private void ExecutePatrol()
        {
            // Smooth arcing loop - naturally curves back toward owned territory
            float curAngle = Mathf.Atan2(_agent.ForwardDir.y, _agent.ForwardDir.x) * Mathf.Rad2Deg;
            float turnStep = _wanderSpeed * 18f;

            // Bias toward owned territory when outside
            if (_agent.IsOutsideTerritory)
            {
                Vector2 homeDir = (_grid.FindNearestOwnTerritoryPoint(_agent.EntityId, _agent.Position, Vector2.zero) - _agent.Position).normalized;
                float homeAngle = Mathf.Atan2(homeDir.y, homeDir.x) * Mathf.Rad2Deg;
                float diff = Mathf.DeltaAngle(curAngle, homeAngle);
                // Gradually turn toward home
                turnStep += Mathf.Clamp(diff * 0.15f, -25f, 25f);
            }

            float nextRad = (curAngle + turnStep) * Mathf.Deg2Rad;
            _agent.SetDesiredDirection(new Vector2(Mathf.Cos(nextRad), Mathf.Sin(nextRad)));
        }

        private void DefaultBehavior()
        {
            // 1. If inside own territory, reset return flag and pick fresh outward arc
            if (!_agent.IsOutsideTerritory)
            {
                _returningHome = false;
                if (Random.value < 0.08f)
                    _targetMaxTrail = _baseMaxTrail + Random.Range(-_maxTrailVariance, _maxTrailVariance);

                // Check for nearby prey even when safe
                if (_huntCooldown <= 0f && TryFindPreyTrailDirection(_huntRange * 0.7f, out Vector2 huntDir))
                {
                    _huntCooldown = Random.Range(1.5f, 3f);
                    _agent.SetDesiredDirection(huntDir);
                    return;
                }

                // Gentle outward curve with slight territory bias
                float angle = Mathf.Atan2(_agent.ForwardDir.y, _agent.ForwardDir.x) * Mathf.Rad2Deg;
                angle += Mathf.Sin(Time.time * _wanderSpeed + _agent.EntityId) * 28f;
                float rad = angle * Mathf.Deg2Rad;
                _agent.SetDesiredDirection(new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)));
                return;
            }

            // 2. Outside territory: check threat proximity to our exposed trail
            bool threatened = IsEnemyNearTrail(_threatDetectionRadius);
            if (threatened || _agent.TrailLength >= _targetMaxTrail * _returnHomeTrailThreshold)
                _returningHome = true;

            if (_returningHome)
            {
                Vector2 homePt = _grid.FindNearestOwnTerritoryPoint(_agent.EntityId, _agent.Position, Vector2.zero);
                Vector2 toHome = homePt - _agent.Position;
                if (toHome.sqrMagnitude > 0.05f)
                {
                    _agent.SetDesiredDirection(toHome.normalized);
                    return;
                }
            }

            // 3. Opportunistic kill if enemy trail is close and our trail is short
            if (_agent.TrailLength < _targetMaxTrail * 0.6f && _huntCooldown <= 0f && TryFindPreyTrailDirection(_huntRange, out Vector2 preyDir))
            {
                _huntCooldown = Random.Range(1f, 2.5f);
                _agent.SetDesiredDirection(preyDir);
                return;
            }

            // 4. Expansion: seek unclaimed space
            if (_expansionCooldown <= 0f && Random.value < _expansionChance)
            {
                Vector2 expandDir = FindExpansionDirection();
                if (expandDir != Vector2.zero)
                {
                    _expansionCooldown = Random.Range(2f, 4f);
                    _agent.SetDesiredDirection(expandDir);
                    return;
                }
            }

            // 5. Smooth arcing loop
            float curAngle = Mathf.Atan2(_agent.ForwardDir.y, _agent.ForwardDir.x) * Mathf.Rad2Deg;
            float turnStep = _wanderSpeed * 18f;
            float nextRad = (curAngle + turnStep) * Mathf.Deg2Rad;
            _agent.SetDesiredDirection(new Vector2(Mathf.Cos(nextRad), Mathf.Sin(nextRad)));
        }

        private Vector2 FindExpansionDirection()
        {
            // Sample directions and score by unclaimed territory ahead
            Vector2 pos = _agent.Position;
            Vector2 forward = _agent.ForwardDir;
            int samples = 8;
            Vector2 bestDir = Vector2.zero;
            float bestScore = -1f;

            for (int i = 0; i < samples; i++)
            {
                float angle = (i * 360f / samples) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                // Prefer directions roughly forward
                float forwardBias = Vector2.Dot(dir, forward);
                if (forwardBias < -0.3f) continue; // Don't go backward

                float score = ScoreDirectionForExpansion(pos, dir);
                score *= (0.5f + 0.5f * forwardBias); // Weight toward forward

                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = dir;
                }
            }

            return bestDir;
        }

        private float ScoreDirectionForExpansion(Vector2 origin, Vector2 dir)
        {
            float score = 0f;
            int steps = 10;
            float stepDist = 0.8f;

            for (int i = 1; i <= steps; i++)
            {
                Vector2 samplePos = origin + dir * (i * stepDist);
                if (samplePos.magnitude > TerritoryGrid.ArenaRadius - 1f) break;

                int owner = _grid.GetCellOwner(samplePos);
                if (owner == 0) score += 2f;           // Unclaimed
                else if (owner == _agent.EntityId) score += 0.5f; // Own (good to connect)
                else score -= 1f;                       // Enemy (bad)

                // Bonus for distance from enemies
                float minEnemyDist = float.MaxValue;
                for (int j = 0; j < _allAgents.Count; j++)
                {
                    var other = _allAgents[j];
                    if (other != null && other.IsAlive && other != _agent)
                    {
                        float d = (other.Position - samplePos).magnitude;
                        if (d < minEnemyDist) minEnemyDist = d;
                    }
                }
                score += Mathf.Min(minEnemyDist * 0.1f, 1f);
            }

            return score;
        }

        private Vector2 FindExpansionTarget()
        {
            // Find a specific coordinate to expand toward
            Vector2 pos = _agent.Position;
            float bestScore = -1f;
            Vector2 bestTarget = pos;

            // Sample in a circle around current position
            for (int ring = 1; ring <= 3; ring++)
            {
                int samples = ring * 8;
                float radius = ring * 3f;
                for (int i = 0; i < samples; i++)
                {
                    float angle = (i * 360f / samples) * Mathf.Deg2Rad;
                    Vector2 target = pos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    if (target.magnitude > TerritoryGrid.ArenaRadius - 1.5f) continue;

                    float score = 0f;
                    // Score area around target
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            Vector2 check = target + new Vector2(dx, dy) * 1.5f;
                            int owner = _grid.GetCellOwner(check);
                            if (owner == 0) score += 3f;
                            else if (owner == _agent.EntityId) score += 1f;
                            else score -= 2f;
                        }
                    }

                    // Avoid enemies
                    for (int j = 0; j < _allAgents.Count; j++)
                    {
                        var other = _allAgents[j];
                        if (other != null && other.IsAlive && other != _agent)
                        {
                            float d = (other.Position - target).magnitude;
                            if (d < 4f) score -= (4f - d) * 2f;
                        }
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestTarget = target;
                    }
                }
            }

            return bestTarget;
        }

        private Vector2 FindHuntTarget()
        {
            // Find the most vulnerable enemy trail
            Vector2 pos = _agent.Position;
            float bestScore = -1f;
            Vector2 bestTarget = Vector2.zero;

            for (int i = 0; i < _allAgents.Count; i++)
            {
                var other = _allAgents[i];
                if (other == null || !other.IsAlive || other == _agent || !other.IsOutsideTerritory)
                    continue;

                var pts = other.TrailPoints;
                for (int j = 0; j < pts.Count; j += _trailSampleStride)
                {
                    float d = (pts[j] - pos).magnitude;
                    if (d > _huntRange) continue;

                    // Score: closer = better, longer enemy trail = better target
                    float score = (1f - d / _huntRange) * 10f + other.TrailLength * 0.5f;

                    // Prefer trails that are far from their home
                    Vector2 theirHome = _grid.FindNearestOwnTerritoryPoint(other.EntityId, other.Position, Vector2.zero);
                    float trailToHome = (pts[j] - theirHome).magnitude;
                    score += trailToHome * 0.3f;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestTarget = pts[j];
                    }
                }
            }

            return bestTarget;
        }

        private int CountEnemiesInRadius(float radius)
        {
            int count = 0;
            float rSq = radius * radius;
            Vector2 pos = _agent.Position;

            for (int i = 0; i < _allAgents.Count; i++)
            {
                var other = _allAgents[i];
                if (other != null && other.IsAlive && other != _agent)
                {
                    if ((other.Position - pos).sqrMagnitude <= rSq)
                        count++;
                }
            }
            return count;
        }

        private bool PredictWallCollision(Vector2 pos, Vector2 dir, float lookahead, out Vector2 avoidDir)
        {
            avoidDir = Vector2.zero;
            float distToWall = TerritoryGrid.ArenaRadius - pos.magnitude;
            float travelDist = PaperAgent.MoveSpeed * lookahead;

            if (distToWall > travelDist) return false;

            // Predict future position
            Vector2 futurePos = pos + dir * travelDist;
            if (futurePos.magnitude >= TerritoryGrid.ArenaRadius - 0.5f)
            {
                // Steer along the wall tangent
                Vector2 radial = pos.normalized;
                Vector2 tangent = new Vector2(-radial.y, radial.x);
                // Choose tangent that points more forward
                if (Vector2.Dot(tangent, dir) < 0) tangent = -tangent;
                avoidDir = tangent;
                return true;
            }
            return false;
        }

        private bool TryFindPreyTrailDirection(float maxRange, out Vector2 dir)
        {
            dir = Vector2.zero;
            if (_allAgents == null) return false;

            float bestSq = maxRange * maxRange;
            Vector2 bestTarget = Vector2.zero;
            bool found = false;
            Vector2 pos = _agent.Position;

            for (int i = 0; i < _allAgents.Count; i++)
            {
                var other = _allAgents[i];
                if (other == null || !other.IsAlive || other == _agent || !other.IsOutsideTerritory)
                    continue;

                // Hard difficulty: also hunt agents who just entered our territory
                if (_difficulty == BotDifficulty.Hard && other.IsOutsideTerritory == false)
                {
                    // Check if they're near our border
                    float d = (other.Position - pos).magnitude;
                    if (d < maxRange * 0.6f && _agent.TrailLength < 3f)
                    {
                        // Intercept
                        dir = (other.Position - pos).normalized;
                        return true;
                    }
                }

                var pts = other.TrailPoints;
                for (int j = 0; j < pts.Count; j += _trailSampleStride)
                {
                    float dSq = (pts[j] - pos).sqrMagnitude;
                    if (dSq < bestSq)
                    {
                        bestSq = dSq;
                        bestTarget = pts[j];
                        found = true;
                    }
                }
            }

            if (found)
                dir = (bestTarget - pos).normalized;
            return found;
        }

        private bool IsEnemyNearTrail(float dangerRadius)
        {
            if (_allAgents == null || _agent.TrailPoints.Count == 0) return false;
            float rSq = dangerRadius * dangerRadius;

            for (int i = 0; i < _allAgents.Count; i++)
            {
                var other = _allAgents[i];
                if (other == null || !other.IsAlive || other == _agent) continue;

                Vector2 ePos = other.Position;
                var pts = _agent.TrailPoints;
                for (int j = 0; j < pts.Count; j += _trailSampleStride)
                {
                    if ((pts[j] - ePos).sqrMagnitude <= rSq)
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Get a debug string describing current AI state.
        /// </summary>
        public string GetDebugState()
        {
            return $"Difficulty: {_difficulty} | Archetype: {_archetype} | Strategy: {_currentStrategy} | Trail: {_agent.TrailLength:F1}/{_targetMaxTrail:F1} | Home: {_returningHome} | Threatened: {IsEnemyNearTrail(_threatDetectionRadius)}";
        }
    }

    /// <summary>
    /// High-level strategic behaviors for bots.
    /// </summary>
    public enum BotStrategy
    {
        Idle,
        Expand,   // Seek and claim unclaimed territory
        Hunt,     // Actively pursue and cut enemy trails
        Defend,   // Return to own territory urgently
        Patrol    // Standard arcing movement
    }
}