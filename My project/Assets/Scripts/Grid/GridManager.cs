
using System.Collections.Generic;
using UnityEngine;

public class GridManager : MonoBehaviour
{
    public int width = 10;
    public int height = 10;
    public float cellSize = 1f;
    // 목표는 맵 크기의 중앙으로 계산하므로 맵 크기를 바꾸면 자동으로 이동합니다.
    public Vector2Int objectivePosition => new Vector2Int(width / 2, height / 2);

    // 좌표별 점유 유닛을 저장해 겹침과 이동 가능 여부를 관리합니다.
    private readonly Dictionary<Vector2Int, GameObject> occupiedCells =
        new Dictionary<Vector2Int, GameObject>();

    public Vector3 GetWorldPosition(Vector2Int gridPosition)
    {
        return new Vector3(
            gridPosition.x * cellSize,
            gridPosition.y * cellSize,
            0
        );
    }

    public bool IsInsideGrid(Vector2Int position)
    {
        return position.x >= 0 &&
               position.x < width &&
               position.y >= 0 &&
               position.y < height;
    }

    public bool IsObjectiveCell(Vector2Int position)
    {
        return position == objectivePosition;
    }

    public bool IsCellOccupied(Vector2Int position)
    {
        return TryGetOccupant(position, out _);
    }

    public bool TryGetOccupant(Vector2Int position, out GameObject occupant)
    {
        if (occupiedCells.TryGetValue(position, out occupant))
        {
            if (occupant != null)
                return true;

            occupiedCells.Remove(position);
        }

        occupant = null;
        return false;
    }

    public bool TryOccupyCell(Vector2Int position, GameObject occupant)
    {
        if (!IsInsideGrid(position) || occupant == null)
            return false;

        if (IsCellOccupied(position) && occupiedCells[position] != occupant)
            return false;

        occupiedCells[position] = occupant;
        CheckObjectiveEntry(position, occupant);
        return true;
    }

    // 목표 칸이 실제로 비어 있어 적이 진입할 수 있을 때만 게임 오버 처리합니다.
    public bool TryMoveOccupant(Vector2Int from, Vector2Int to, GameObject occupant)
    {
        if (occupant == null || !IsInsideGrid(to))
            return false;

        // 플레이어 등 다른 유닛이 막고 있으면 이동 실패이며, 목표 진입으로 보지 않습니다.
        if (IsCellOccupied(to) && occupiedCells[to] != occupant)
            return false;

        CheckObjectiveEntry(to, occupant);
        occupiedCells[to] = occupant;
        if (from != to && occupiedCells.TryGetValue(from, out GameObject currentOccupant) && currentOccupant == occupant)
            occupiedCells.Remove(from);

        return true;
    }

    // 적이 목표 칸을 점유하거나 진입하려 하면 게임 오버를 알립니다.
    private void CheckObjectiveEntry(Vector2Int position, GameObject occupant)
    {
        if (!IsObjectiveCell(position))
            return;

        UnitStats unitStats = occupant.GetComponent<UnitStats>();
        if (unitStats == null || unitStats.team != Team.Enemy)
            return;

        if (TurnManager.Instance == null)
        {
            Debug.LogError("An enemy reached the objective, but no TurnManager is available to end the game.", this);
            return;
        }

        TurnManager.Instance.TriggerGameOver();
    }

    public void ReleaseCell(Vector2Int position, GameObject occupant)
    {
        if (occupiedCells.TryGetValue(position, out GameObject currentOccupant) && currentOccupant == occupant)
            occupiedCells.Remove(position);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.75f, 0.1f, 0.45f);
        Gizmos.DrawCube(GetWorldPosition(objectivePosition), new Vector3(cellSize, cellSize, 0.01f));

        Gizmos.color = Color.gray;

        for (int x = 0; x <= width; x++)
        {
            Vector3 start = new Vector3(
                x * cellSize - cellSize / 2,
                -cellSize / 2,
                0
            );

            Vector3 end = new Vector3(
                x * cellSize - cellSize / 2,
                height * cellSize - cellSize / 2,
                0
            );

            Gizmos.DrawLine(start, end);
        }

        for (int y = 0; y <= height; y++)
        {
            Vector3 start = new Vector3(
                -cellSize / 2,
                y * cellSize - cellSize / 2,
                0
            );

            Vector3 end = new Vector3(
                width * cellSize - cellSize / 2,
                y * cellSize - cellSize / 2,
                0
            );

            Gizmos.DrawLine(start, end);
        }
    }
}
