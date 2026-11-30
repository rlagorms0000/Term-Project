using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(UnitStats))]
public class EnemyUnitController : MonoBehaviour
{
    private GridManager gridManager;
    private UnitStats unitStats;

    private void Awake()
    {
        unitStats = GetComponent<UnitStats>();
        gridManager = FindFirstObjectByType<GridManager>();
        if (gridManager == null)
            Debug.LogError("EnemyUnitController requires a GridManager.", this);
    }

    // 적 턴에 거점 방향으로 최단 경로의 다음 한 칸을 이동합니다.
    public bool MoveTowardObjective()
    {
        if (gridManager == null || unitStats == null || unitStats.team != Team.Enemy)
            return false;

        Vector2Int currentPosition = new Vector2Int(
            Mathf.RoundToInt(transform.position.x / gridManager.cellSize),
            Mathf.RoundToInt(transform.position.y / gridManager.cellSize));
        Vector2Int objective = gridManager.objectivePosition;

        if (currentPosition == objective)
        {
            if (TurnManager.Instance != null)
                TurnManager.Instance.TriggerGameOver();
            return false;
        }

        if (!TryFindNextStep(currentPosition, objective, out Vector2Int nextPosition))
            return false;

        if (!gridManager.TryMoveOccupant(currentPosition, nextPosition, gameObject))
            return false;

        transform.position = gridManager.GetWorldPosition(nextPosition);
        unitStats.hasMove = true;
        return true;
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

    // BFS로 목표까지의 경로를 찾고, 그 경로에서 첫 이동 칸만 반환합니다.
    private bool TryFindNextStep(Vector2Int start, Vector2Int destination, out Vector2Int nextStep)
    {
        nextStep = start;
        Queue<Vector2Int> frontier = new Queue<Vector2Int>();
        Dictionary<Vector2Int, Vector2Int> previousCell = new Dictionary<Vector2Int, Vector2Int>();
        HashSet<Vector2Int> visited = new HashSet<Vector2Int> { start };
        Vector2Int[] directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        frontier.Enqueue(start);
        while (frontier.Count > 0)
        {
            Vector2Int current = frontier.Dequeue();
            if (current == destination)
                break;

            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current + direction;
                if (!gridManager.IsInsideGrid(next) || visited.Contains(next))
                    continue;

                if (next != destination && gridManager.IsCellOccupied(next))
                    continue;

                visited.Add(next);
                previousCell[next] = current;
                frontier.Enqueue(next);
            }
        }

        if (!visited.Contains(destination))
            return false;

        nextStep = destination;
        while (previousCell[nextStep] != start)
            nextStep = previousCell[nextStep];

        return true;
    }
}
