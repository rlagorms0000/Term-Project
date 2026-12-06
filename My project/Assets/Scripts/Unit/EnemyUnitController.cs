using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(UnitStats))]
public class EnemyUnitController : MonoBehaviour
{
    private const int MaxFollowersPerLeader = 4;
    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };
    private static readonly Vector2Int[] FormationOffsets =
    {
        new Vector2Int(-1, -1),
        new Vector2Int(1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(1, 1),
        Vector2Int.left,
        Vector2Int.right,
        Vector2Int.up,
        Vector2Int.down
    };

    private GridManager gridManager;
    private UnitStats unitStats;
    private EnemyUnitController squadLeader;
    private readonly List<EnemyUnitController> squadMembers = new List<EnemyUnitController>();
    private int directionOffset;

    private void Awake()
    {
        unitStats = GetComponent<UnitStats>();
        gridManager = FindFirstObjectByType<GridManager>();
        directionOffset = Random.Range(0, Directions.Length);
        if (gridManager == null)
            Debug.LogError("EnemyUnitController requires a GridManager.", this);
    }

    private void OnDestroy()
    {
        if (gridManager == null)
            return;

        if (squadLeader != this)
        {
            if (squadLeader != null)
                squadLeader.squadMembers.Remove(this);
            return;
        }

        // 리더가 쓰러지면 거점에 가장 가까운 추종자가 분대를 이어받습니다.
        EnemyUnitController successor = null;
        int closestDistance = int.MaxValue;
        foreach (EnemyUnitController member in squadMembers)
        {
            if (member == null)
                continue;

            int distance = ManhattanDistance(member.GetGridPosition(), gridManager.objectivePosition);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                successor = member;
            }
        }

        if (successor == null)
            return;

        successor.squadLeader = successor;
        successor.squadMembers.Clear();
        foreach (EnemyUnitController member in squadMembers)
        {
            if (member == null || member == successor)
                continue;

            member.squadLeader = successor;
            successor.squadMembers.Add(member);
        }
    }

    // 한 적 턴에 분대를 정리하고, 각 리더와 추종자들을 대형에 맞춰 이동시킵니다.
    public static void ProcessEnemyTurn()
    {
        EnemyUnitController[] foundEnemies = FindObjectsByType<EnemyUnitController>(FindObjectsSortMode.None);
        List<EnemyUnitController> enemies = new List<EnemyUnitController>();
        foreach (EnemyUnitController enemy in foundEnemies)
        {
            if (enemy != null && enemy.gridManager != null && enemy.unitStats != null &&
                enemy.unitStats.team == Team.Enemy && enemy.unitStats.currentHealth > 0)
                enemies.Add(enemy);
        }

        if (enemies.Count == 0)
            return;

        HashSet<EnemyUnitController> squadCandidates = FindSquadCandidates(enemies);
        List<EnemyUnitController> soloRunners = new List<EnemyUnitController>();
        foreach (EnemyUnitController enemy in enemies)
        {
            if (!squadCandidates.Contains(enemy))
                soloRunners.Add(enemy);
        }

        // 정원이 찰 만큼 모이지 않은 적은 대형을 기다리지 않고 바로 거점으로 향합니다.
        foreach (EnemyUnitController enemy in soloRunners)
        {
            enemy.MoveOneStepToward(enemy.gridManager.objectivePosition, enemy, enemies, false);
            if (TurnManager.Instance != null && TurnManager.Instance.GameOver)
                return;
        }

        if (squadCandidates.Count == 0)
            return;

        List<EnemyUnitController> groupedEnemies = new List<EnemyUnitController>(squadCandidates);
        AssignSquads(groupedEnemies);
        List<EnemyUnitController> leaders = new List<EnemyUnitController>();
        foreach (EnemyUnitController enemy in groupedEnemies)
        {
            if (enemy.squadLeader == enemy)
                leaders.Add(enemy);
        }

        // 거점에 가까운 분대부터 움직여 뒤쪽 분대가 혼잡을 우회할 수 있게 합니다.
        leaders.Sort((left, right) => ManhattanDistance(
            left.GetGridPosition(), left.gridManager.objectivePosition).CompareTo(
            ManhattanDistance(right.GetGridPosition(), right.gridManager.objectivePosition)));

        foreach (EnemyUnitController leader in leaders)
        {
            if (TurnManager.Instance != null && TurnManager.Instance.GameOver)
                return;

            leader.MoveOneStepToward(leader.gridManager.objectivePosition, leader, enemies);
            if (TurnManager.Instance != null && TurnManager.Instance.GameOver)
                return;

            leader.MoveFollowers(enemies);
            if (TurnManager.Instance != null && TurnManager.Instance.GameOver)
                return;
        }
    }

    // 각 맵 변에서 10칸 이내에 리더 포함 5명이 모여야 해당 변에서 분대를 만듭니다.
    private static HashSet<EnemyUnitController> FindSquadCandidates(List<EnemyUnitController> enemies)
    {
        const int edgeFormationDistance = 10;
        const int squadSize = MaxFollowersPerLeader + 1;
        List<EnemyUnitController>[] edgeGroups =
        {
            new List<EnemyUnitController>(),
            new List<EnemyUnitController>(),
            new List<EnemyUnitController>(),
            new List<EnemyUnitController>()
        };

        foreach (EnemyUnitController enemy in enemies)
        {
            Vector2Int position = enemy.GetGridPosition();
            int nearestEdge = GetNearestEdgeIndex(position, enemy.gridManager);
            int edgeDistance = nearestEdge == 0 ? position.x :
                nearestEdge == 1 ? enemy.gridManager.width - 1 - position.x :
                nearestEdge == 2 ? position.y : enemy.gridManager.height - 1 - position.y;

            if (edgeDistance <= edgeFormationDistance)
                edgeGroups[nearestEdge].Add(enemy);
        }

        HashSet<EnemyUnitController> candidates = new HashSet<EnemyUnitController>();
        foreach (List<EnemyUnitController> edgeGroup in edgeGroups)
        {
            HashSet<EnemyUnitController> unvisited = new HashSet<EnemyUnitController>(edgeGroup);
            while (unvisited.Count > 0)
            {
                EnemyUnitController seed = null;
                foreach (EnemyUnitController enemy in unvisited)
                {
                    seed = enemy;
                    break;
                }

                List<EnemyUnitController> nearbyGroup = new List<EnemyUnitController> { seed };
                unvisited.Remove(seed);
                for (int i = 0; i < nearbyGroup.Count; i++)
                {
                    EnemyUnitController current = nearbyGroup[i];
                    List<EnemyUnitController> connected = new List<EnemyUnitController>();
                    foreach (EnemyUnitController candidate in unvisited)
                    {
                        if (ManhattanDistance(current.GetGridPosition(), candidate.GetGridPosition()) <= edgeFormationDistance)
                            connected.Add(candidate);
                    }

                    foreach (EnemyUnitController candidate in connected)
                    {
                        unvisited.Remove(candidate);
                        nearbyGroup.Add(candidate);
                    }
                }

                if (nearbyGroup.Count >= squadSize)
                    candidates.UnionWith(nearbyGroup);
            }
        }

        // 이미 출발한 분대는 가장자리 구역을 벗어나도 대형을 유지합니다.
        foreach (EnemyUnitController enemy in enemies)
        {
            if (enemy.squadLeader != null)
                candidates.Add(enemy);
        }

        return candidates;
    }

    private static void AssignSquads(List<EnemyUnitController> enemies)
    {
        HashSet<EnemyUnitController> livingEnemies = new HashSet<EnemyUnitController>(enemies);
        foreach (EnemyUnitController enemy in enemies)
        {
            if (enemy.squadLeader == null || !livingEnemies.Contains(enemy.squadLeader))
                enemy.squadLeader = null;

            if (enemy.squadLeader == enemy)
                enemy.squadMembers.Clear();
        }

        // 기존 소속은 유지하고, 새로 생성된 적이나 정원 초과 인원만 다시 배정합니다.
        foreach (EnemyUnitController enemy in enemies)
        {
            EnemyUnitController leader = enemy.squadLeader;
            if (leader == null || leader == enemy)
                continue;

            if (leader.squadMembers.Count < MaxFollowersPerLeader)
                leader.squadMembers.Add(enemy);
            else
                enemy.squadLeader = null;
        }

        List<EnemyUnitController> unassigned = new List<EnemyUnitController>();
        foreach (EnemyUnitController enemy in enemies)
        {
            if (enemy.squadLeader == null)
                unassigned.Add(enemy);
        }

        unassigned.Sort((left, right) => ManhattanDistance(
            left.GetGridPosition(), left.gridManager.objectivePosition).CompareTo(
            ManhattanDistance(right.GetGridPosition(), right.gridManager.objectivePosition)));

        foreach (EnemyUnitController enemy in unassigned)
        {
            EnemyUnitController closestLeader = null;
            int closestDistance = int.MaxValue;
            foreach (EnemyUnitController candidate in enemies)
            {
                if (candidate.squadLeader != candidate || candidate.squadMembers.Count >= MaxFollowersPerLeader)
                    continue;

                int distance = ManhattanDistance(enemy.GetGridPosition(), candidate.GetGridPosition());
                if (GetNearestEdgeIndex(enemy.GetGridPosition(), enemy.gridManager) !=
                    GetNearestEdgeIndex(candidate.GetGridPosition(), candidate.gridManager) || distance > 10)
                    continue;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestLeader = candidate;
                }
            }

            if (closestLeader == null)
            {
                enemy.squadLeader = enemy;
                enemy.squadMembers.Clear();
            }
            else
            {
                enemy.squadLeader = closestLeader;
                closestLeader.squadMembers.Add(enemy);
            }
        }

        // 추종자가 리더 주변 3x3 대형의 어느 칸보다도 거점에 가까워지면 새 리더가 됩니다.
        foreach (EnemyUnitController enemy in enemies)
        {
            EnemyUnitController leader = enemy.squadLeader;
            if (leader == null || leader == enemy)
                continue;

            int distanceToObjective = ManhattanDistance(enemy.GetGridPosition(), enemy.gridManager.objectivePosition);
            int formationDistanceToObjective = DistanceFromObjectiveToFormationArea(
                enemy.gridManager.objectivePosition, leader.GetGridPosition());
            if (distanceToObjective < formationDistanceToObjective)
            {
                leader.squadMembers.Remove(enemy);
                enemy.squadLeader = enemy;
                enemy.squadMembers.Clear();
            }
        }
    }

    private void MoveFollowers(List<EnemyUnitController> enemies)
    {
        HashSet<Vector2Int> reservedPositions = new HashSet<Vector2Int>();
        List<EnemyUnitController> members = new List<EnemyUnitController>(squadMembers);
        foreach (EnemyUnitController member in members)
        {
            if (member == null)
                continue;

            Vector2Int targetPosition = member.GetGridPosition();
            int bestScore = int.MaxValue;
            foreach (Vector2Int offset in FormationOffsets)
            {
                Vector2Int candidate = GetGridPosition() + offset;
                if (!gridManager.IsInsideGrid(candidate) || reservedPositions.Contains(candidate))
                    continue;

                if (gridManager.TryGetOccupant(candidate, out GameObject occupant) && occupant != member.gameObject)
                    continue;

                int score = ManhattanDistance(member.GetGridPosition(), candidate) * 10 +
                            CountNearbyOtherSquadUnits(candidate, this, enemies);
                if (score < bestScore)
                {
                    bestScore = score;
                    targetPosition = candidate;
                }
            }

            reservedPositions.Add(targetPosition);
            member.MoveOneStepToward(targetPosition, this, enemies);
        }
    }

    // 이동력을 모두 사용해 목적지로 전진하고, 길이 막히면 수비 유닛을 공격하거나 사거리 위치로 우회합니다.
    private bool MoveOneStepToward(
        Vector2Int destination,
        EnemyUnitController leader,
        List<EnemyUnitController> enemies,
        bool avoidCongestion = true)
    {
        bool moved = false;
        int movementBudget = unitStats.EffectiveMoveRange;
        TryAttackBestPlayerInRange();

        for (int step = 0; step < movementBudget; step++)
        {
            if (TurnManager.Instance != null && TurnManager.Instance.GameOver)
                break;

            Vector2Int currentPosition = GetGridPosition();
            if (currentPosition == destination)
                break;

            bool hasPath = TryFindNextStep(
                currentPosition, destination, leader, enemies, avoidCongestion, out Vector2Int nextPosition);
            bool reachedNextCell = hasPath && TryMoveTo(nextPosition);
            if (reachedNextCell)
            {
                moved = true;
                TryAttackBestPlayerInRange();
                continue;
            }

            // 점유된 목적지나 방어선에서 공격하고, 격파하면 남은 이동력을 계속 사용합니다.
            bool attacked = TryAttackBestPlayerInRange();
            if (attacked && (!hasPath || IsCellAvailable(nextPosition)))
                continue;

            if (!TryFindApproachStep(leader, enemies, avoidCongestion, out Vector2Int approachStep) ||
                approachStep == currentPosition || !TryMoveTo(approachStep))
                break;

            moved = true;
            TryAttackBestPlayerInRange();
        }

        if (moved)
            unitStats.hasMove = true;

        TryAttackBestPlayerInRange();
        return moved;
    }

    private bool TryMoveTo(Vector2Int nextPosition)
    {
        Vector2Int currentPosition = GetGridPosition();
        if (nextPosition == currentPosition || !gridManager.TryMoveOccupant(currentPosition, nextPosition, gameObject))
            return false;

        transform.position = gridManager.GetWorldPosition(nextPosition);
        return true;
    }

    private bool TryAttackBestPlayerInRange()
    {
        if (unitStats.hasActed || CombetSystem.Instance == null)
            return false;

        UnitStats bestTarget = null;
        int bestScore = int.MaxValue;
        Vector2Int currentPosition = GetGridPosition();
        foreach (UnitStats candidate in FindObjectsByType<UnitStats>(FindObjectsSortMode.None))
        {
            if (candidate == null || candidate.team != Team.Player || candidate.currentHealth <= 0)
                continue;

            Vector2Int targetPosition = new Vector2Int(
                Mathf.RoundToInt(candidate.transform.position.x / gridManager.cellSize),
                Mathf.RoundToInt(candidate.transform.position.y / gridManager.cellSize));
            int distance = ManhattanDistance(currentPosition, targetPosition);
            if (distance == 0 || distance > unitStats.attackRange)
                continue;

            int score = (gridManager.IsObjectiveCell(targetPosition) ? -10000 : 0) +
                        ManhattanDistance(targetPosition, gridManager.objectivePosition) * 100 + distance;
            if (score < bestScore)
            {
                bestScore = score;
                bestTarget = candidate;
            }
        }

        if (bestTarget == null)
            return false;

        if (!CombetSystem.Instance.ResolveCombat(unitStats, bestTarget))
            return false;

        unitStats.hasActed = true;
        return true;
    }

    private bool TryFindApproachStep(
        EnemyUnitController leader,
        List<EnemyUnitController> enemies,
        bool avoidCongestion,
        out Vector2Int nextStep)
    {
        nextStep = GetGridPosition();
        UnitStats blockingUnit = FindBestPlayerTarget();
        if (blockingUnit == null)
            return false;

        Vector2Int currentPosition = GetGridPosition();
        Vector2Int targetPosition = new Vector2Int(
            Mathf.RoundToInt(blockingUnit.transform.position.x / gridManager.cellSize),
            Mathf.RoundToInt(blockingUnit.transform.position.y / gridManager.cellSize));
        int bestScore = int.MaxValue;
        bool foundApproach = false;

        for (int x = targetPosition.x - unitStats.attackRange; x <= targetPosition.x + unitStats.attackRange; x++)
        {
            for (int y = targetPosition.y - unitStats.attackRange; y <= targetPosition.y + unitStats.attackRange; y++)
            {
                Vector2Int candidate = new Vector2Int(x, y);
                int attackDistance = ManhattanDistance(candidate, targetPosition);
                if (candidate == currentPosition || !gridManager.IsInsideGrid(candidate) || attackDistance == 0 ||
                    attackDistance > unitStats.attackRange || gridManager.IsCellOccupied(candidate))
                    continue;

                if (!TryFindNextStep(currentPosition, candidate, leader, enemies, avoidCongestion, out Vector2Int candidateStep))
                    continue;

                int score = ManhattanDistance(candidate, gridManager.objectivePosition) * 100 +
                            ManhattanDistance(currentPosition, candidate) * 10 +
                            CountNearbyOtherSquadUnits(candidate, leader, enemies);
                if (score >= bestScore)
                    continue;

                bestScore = score;
                nextStep = candidateStep;
                foundApproach = true;
            }
        }

        return foundApproach;
    }

    private UnitStats FindBestPlayerTarget()
    {
        UnitStats bestTarget = null;
        int bestScore = int.MaxValue;
        Vector2Int currentPosition = GetGridPosition();
        foreach (UnitStats candidate in FindObjectsByType<UnitStats>(FindObjectsSortMode.None))
        {
            if (candidate == null || candidate.team != Team.Player || candidate.currentHealth <= 0)
                continue;

            Vector2Int targetPosition = new Vector2Int(
                Mathf.RoundToInt(candidate.transform.position.x / gridManager.cellSize),
                Mathf.RoundToInt(candidate.transform.position.y / gridManager.cellSize));
            int score = (gridManager.IsObjectiveCell(targetPosition) ? -10000 : 0) +
                        ManhattanDistance(targetPosition, gridManager.objectivePosition) * 100 +
                        ManhattanDistance(currentPosition, targetPosition);
            if (score < bestScore)
            {
                bestScore = score;
                bestTarget = candidate;
            }
        }

        return bestTarget;
    }

    private bool IsCellAvailable(Vector2Int position)
    {
        return !gridManager.TryGetOccupant(position, out GameObject occupant) || occupant == gameObject;
    }

    private Vector2Int GetGridPosition()
    {
        return new Vector2Int(
            Mathf.RoundToInt(transform.position.x / gridManager.cellSize),
            Mathf.RoundToInt(transform.position.y / gridManager.cellSize));
    }

    private bool TryFindNextStep(
        Vector2Int start,
        Vector2Int destination,
        EnemyUnitController leader,
        List<EnemyUnitController> enemies,
        bool avoidCongestion,
        out Vector2Int nextStep)
    {
        nextStep = start;
        List<Vector2Int> frontier = new List<Vector2Int> { start };
        Dictionary<Vector2Int, int> pathCosts = new Dictionary<Vector2Int, int> { [start] = 0 };
        Dictionary<Vector2Int, Vector2Int> previousCell = new Dictionary<Vector2Int, Vector2Int>();
        HashSet<Vector2Int> visited = new HashSet<Vector2Int>();

        // 혼잡한 분대 주변의 이동 비용을 높이고, A* 거리 추정으로 목표 방향 탐색을 빠르게 합니다.
        while (frontier.Count > 0)
        {
            int bestIndex = 0;
            for (int i = 1; i < frontier.Count; i++)
            {
                int candidateCost = pathCosts[frontier[i]] + ManhattanDistance(frontier[i], destination) * 10;
                int bestCost = pathCosts[frontier[bestIndex]] + ManhattanDistance(frontier[bestIndex], destination) * 10;
                if (candidateCost < bestCost)
                    bestIndex = i;
            }

            Vector2Int current = frontier[bestIndex];
            frontier.RemoveAt(bestIndex);
            if (!visited.Add(current))
                continue;
            if (current == destination)
                break;

            for (int i = 0; i < Directions.Length; i++)
            {
                Vector2Int next = current + Directions[(i + directionOffset) % Directions.Length];
                if (!gridManager.IsInsideGrid(next) || visited.Contains(next))
                    continue;
                if (next != destination && gridManager.IsCellOccupied(next))
                    continue;

                int congestionCost = avoidCongestion ? CountNearbyOtherSquadUnits(next, leader, enemies) * 6 : 0;
                int newCost = pathCosts[current] + 10 + congestionCost;
                if (pathCosts.TryGetValue(next, out int oldCost) && oldCost <= newCost)
                    continue;

                pathCosts[next] = newCost;
                previousCell[next] = current;
                frontier.Add(next);
            }
        }

        if (!visited.Contains(destination))
            return false;

        nextStep = destination;
        while (previousCell[nextStep] != start)
            nextStep = previousCell[nextStep];
        return true;
    }

    private static int CountNearbyOtherSquadUnits(
        Vector2Int position,
        EnemyUnitController leader,
        List<EnemyUnitController> enemies)
    {
        int nearbyUnits = 0;
        foreach (EnemyUnitController enemy in enemies)
        {
            if (enemy == null || enemy.squadLeader == leader)
                continue;

            Vector2Int enemyPosition = enemy.GetGridPosition();
            if (Mathf.Abs(enemyPosition.x - position.x) <= 1 && Mathf.Abs(enemyPosition.y - position.y) <= 1)
                nearbyUnits++;
        }

        return nearbyUnits;
    }

    private static int GetNearestEdgeIndex(Vector2Int position, GridManager gridManager)
    {
        int[] edgeDistances =
        {
            position.x,
            gridManager.width - 1 - position.x,
            position.y,
            gridManager.height - 1 - position.y
        };

        int nearestEdge = 0;
        for (int i = 1; i < edgeDistances.Length; i++)
        {
            if (edgeDistances[i] < edgeDistances[nearestEdge])
                nearestEdge = i;
        }

        return nearestEdge;
    }

    private static int DistanceFromObjectiveToFormationArea(Vector2Int objective, Vector2Int leaderPosition)
    {
        int distanceX = Mathf.Max(Mathf.Abs(objective.x - leaderPosition.x) - 1, 0);
        int distanceY = Mathf.Max(Mathf.Abs(objective.y - leaderPosition.y) - 1, 0);
        return distanceX + distanceY;
    }

    private static int ManhattanDistance(Vector2Int first, Vector2Int second)
    {
        return Mathf.Abs(first.x - second.x) + Mathf.Abs(first.y - second.y);
    }

    // 범위 미리보기용으로 이동 가능 칸과 그 칸들에서의 공격 범위를 계산합니다.
    public void GetReachableRanges(out HashSet<Vector2Int> movementCells, out HashSet<Vector2Int> attackCells)
    {
        movementCells = new HashSet<Vector2Int>();
        attackCells = new HashSet<Vector2Int>();
        if (gridManager == null || unitStats == null || unitStats.currentHealth <= 0)
            return;

        Vector2Int currentPosition = new Vector2Int(
            Mathf.RoundToInt(transform.position.x / gridManager.cellSize),
            Mathf.RoundToInt(transform.position.y / gridManager.cellSize));
        // BFS로 이동 거리 안의 빈 칸을 찾고, 큐의 distance로 이동 한계를 지킵니다.
        Queue<(Vector2Int position, int distance)> queue = new Queue<(Vector2Int, int)>();
        Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        queue.Enqueue((currentPosition, 0));
        movementCells.Add(currentPosition);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current.distance >= unitStats.EffectiveMoveRange)
                continue;

            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current.position + direction;
                if (!gridManager.IsInsideGrid(next) || movementCells.Contains(next) ||
                    (gridManager.IsCellOccupied(next) && next != currentPosition))
                    continue;

                movementCells.Add(next);
                queue.Enqueue((next, current.distance + 1));
            }
        }

        // 이동 가능 칸을 모두 공격 시작점으로 삼아 공격 범위를 합칩니다.
        HashSet<Vector2Int> attackOrigins = new HashSet<Vector2Int>(movementCells);
        foreach (Vector2Int origin in attackOrigins)
        {
            for (int x = origin.x - unitStats.attackRange; x <= origin.x + unitStats.attackRange; x++)
            {
                for (int y = origin.y - unitStats.attackRange; y <= origin.y + unitStats.attackRange; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    int distance = Mathf.Abs(x - origin.x) + Mathf.Abs(y - origin.y);
                    if (distance > 0 && distance <= unitStats.attackRange && gridManager.IsInsideGrid(cell))
                        attackCells.Add(cell);
                }
            }
        }

        attackCells.ExceptWith(movementCells);
        movementCells.Remove(currentPosition);
    }

}
