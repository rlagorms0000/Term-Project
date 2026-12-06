using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum PlayerActionMode
{
    None,
    Move,
    Attack
}

[RequireComponent(typeof(UnitStats), typeof(UnitManagementUI))]
public class PlayerController : MonoBehaviour
{
    public GridManager gridManager;
    public TurnManager TurnManager;
    public bool useTransformAsStartPosition;

    private Vector2Int currentPosition;
    private bool isSelected = false;
    private bool showAllEnemyRanges;
    private EnemyUnitController selectedEnemy;
    private UnitStats selectedEnemyStats;
    private PlayerActionMode actionMode;

    public bool IsSelected => isSelected;
    public bool HasMoved => unitStats != null && unitStats.hasMove;
    public bool HasActed => unitStats != null && unitStats.hasActed;
    public PlayerActionMode ActionMode => actionMode;
    public UnitStats SelectedEnemyStats => selectedEnemyStats != null ? selectedEnemyStats : selectedEnemy != null ? selectedEnemy.GetComponent<UnitStats>() : null;
    private UnitStats unitStats;
    private UnitManagementUI unitManagementUI;
    private GridOverlay gridOverlay;
    private readonly HashSet<Vector2Int> reachablePositions = new HashSet<Vector2Int>();
    private readonly Vector2Int[] directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    private void Awake()
    {
        unitStats = GetComponent<UnitStats>();
        unitManagementUI = GetComponent<UnitManagementUI>();

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (TurnManager == null)
            TurnManager = FindFirstObjectByType<global::TurnManager>();

        if (TurnManager == null)
        {
            Debug.LogError("PlayerController requires a TurnManager.", this);
            enabled = false;
            return;
        }

        if (gridManager == null)
        {
            Debug.LogError("PlayerController requires a GridManager.", this);
            enabled = false;
            return;
        }

        // 고용 유닛은 지정된 생성 좌표를 쓰고, 처음 배치된 플레이어는 거점 주변에서 시작합니다.
        if (useTransformAsStartPosition)
        {
            currentPosition = new Vector2Int(
                Mathf.RoundToInt(transform.position.x / gridManager.cellSize),
                Mathf.RoundToInt(transform.position.y / gridManager.cellSize));
        }
        else if (!TryFindStartingPosition(out currentPosition))
        {
            Debug.LogError("플레이어 시작 위치를 찾지 못했습니다. 목표 주변 3x3 영역이 맵 안에 있고 비어 있는지 확인하세요.", this);
            enabled = false;
            return;
        }

        gridOverlay = gridManager.GetComponent<GridOverlay>();
        if (gridOverlay == null)
            Debug.LogWarning("PlayerController could not find a GridOverlay; range highlights will be hidden.", this);

        if (!gridManager.TryOccupyCell(currentPosition, gameObject))
        {
            Debug.LogError($"Player cannot occupy grid cell {currentPosition} because it is outside the grid or already occupied.", this);
            enabled = false;
        }
    }

    // 목표 중심의 3x3 영역 중 맵 내부에 있는 빈 칸 하나를 무작위로 고릅니다.
    private bool TryFindStartingPosition(out Vector2Int startingPosition)
    {
        List<Vector2Int> availablePositions = new List<Vector2Int>();
        Vector2Int objective = gridManager.objectivePosition;

        for (int x = objective.x - 1; x <= objective.x + 1; x++)
        {
            for (int y = objective.y - 1; y <= objective.y + 1; y++)
            {
                Vector2Int candidate = new Vector2Int(x, y);
                if (gridManager.IsInsideGrid(candidate) && !gridManager.IsCellOccupied(candidate))
                    availablePositions.Add(candidate);
            }
        }

        if (availablePositions.Count == 0)
        {
            startingPosition = default;
            return false;
        }

        startingPosition = availablePositions[Random.Range(0, availablePositions.Count)];
        return true;
    }

    private void Start()
    {
        if (gridManager != null && enabled)
            transform.position = gridManager.GetWorldPosition(currentPosition);
    }

    private void OnDestroy()
    {
        if (gridManager != null)
            gridManager.ReleaseCell(currentPosition, gameObject);
    }

    private void Update()
    {
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame &&
            !unitManagementUI.IsPointerOverWindow())
        {
            CancelSelection();
            return;
        }

        // Tab으로 전체 적 범위 표시를 켜고 끄며, 개별 선택 상태는 해제합니다.
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            showAllEnemyRanges = !showAllEnemyRanges;
            isSelected = false;
            selectedEnemy = null;
            selectedEnemyStats = null;
            actionMode = PlayerActionMode.None;
            UpdateRangeDisplay();
        }

        if (TurnManager == null || !TurnManager.PlayerTurn)
            return;

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
            !unitManagementUI.IsPointerOverWindow())
            HandleMouseClick();
    }

    private void HandleMouseClick()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("PlayerController requires a Main Camera.", this);
            return;
        }

        Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mousePosition.z = 0;

        Vector2Int clickedPosition = new Vector2Int(
            Mathf.RoundToInt(mousePosition.x / gridManager.cellSize),
            Mathf.RoundToInt(mousePosition.y / gridManager.cellSize)
        );

        // 점유된 칸을 먼저 확인해 적 클릭은 공격 또는 적 범위 선택으로 처리합니다.
        if (gridManager.TryGetOccupant(clickedPosition, out GameObject occupant))
        {
            EnemyUnitController enemy = occupant.GetComponentInParent<EnemyUnitController>();
            if (enemy == null)
                enemy = occupant.GetComponentInChildren<EnemyUnitController>();
            UnitStats targetStats = occupant.GetComponentInParent<UnitStats>();
            if (targetStats == null)
                targetStats = occupant.GetComponentInChildren<UnitStats>();
            if (targetStats != null && targetStats.team == Team.Enemy)
            {
                if (isSelected && actionMode == PlayerActionMode.Attack)
                {
                    TryAttack(targetStats, clickedPosition);
                    return;
                }

                isSelected = false;
                actionMode = PlayerActionMode.None;
                reachablePositions.Clear();
                showAllEnemyRanges = false;
                selectedEnemy = enemy;
                selectedEnemyStats = targetStats;
                UpdateRangeDisplay();
                return;
            }

            if (clickedPosition == currentPosition)
            {
                isSelected = !isSelected;
                showAllEnemyRanges = false;
                ClearEnemySelections();
                actionMode = PlayerActionMode.None;
                if (isSelected)
                    CalculateMoveRange();
                else
                    UpdateRangeDisplay();
                return;
            }

            if (!isSelected)
            {
                UpdateRangeDisplay();
                return;
            }

            if (targetStats != null && targetStats.team == Team.Enemy && actionMode == PlayerActionMode.Attack)
                TryAttack(targetStats, clickedPosition);
            else
                Debug.Log(actionMode == PlayerActionMode.Attack ? "해당 칸은 이미 점유되어 있습니다." : "공격 버튼을 누른 뒤 공격할 적을 선택하세요.");
            return;
        }

        if (clickedPosition == currentPosition)
        {
            isSelected = !isSelected;
            showAllEnemyRanges = false;
            ClearEnemySelections();
            actionMode = PlayerActionMode.None;
            if (isSelected)
                CalculateMoveRange();
            else
                UpdateRangeDisplay();
            Debug.Log(isSelected ? "플레이어 선택!" : "플레이어 선택 해제");
            return;
        }

        if (!isSelected)
        {
            showAllEnemyRanges = false;
            selectedEnemy = null;
            selectedEnemyStats = null;
            UpdateRangeDisplay();
            return;
        }

        if (actionMode != PlayerActionMode.Move)
        {
            Debug.Log("이동 버튼을 누른 뒤 이동할 칸을 선택하세요.");
            return;
        }

        if (unitStats.hasMove)
        {
            Debug.Log("이번 턴에는 이미 이동했습니다.");
            return;
        }

        if (!reachablePositions.Contains(clickedPosition))
        {
            Debug.Log("이동할 수 없는 위치입니다.");
            return;
        }

        if (!gridManager.TryMoveOccupant(currentPosition, clickedPosition, gameObject))
        {
            Debug.Log("해당 칸은 이미 점유되어 있습니다.");
            return;
        }

        currentPosition = clickedPosition;
        transform.position = gridManager.GetWorldPosition(currentPosition);
        unitStats.hasMove = true;
        actionMode = PlayerActionMode.None;
        CalculateMoveRange();
    }

    private void TryAttack(UnitStats target, Vector2Int targetPosition)
    {
        if (actionMode != PlayerActionMode.Attack)
            return;

        if (unitStats.hasActed)
        {
            Debug.Log("이번 턴에는 이미 공격했습니다.");
            return;
        }

        int distance = Mathf.Abs(targetPosition.x - currentPosition.x) +
                       Mathf.Abs(targetPosition.y - currentPosition.y);
        if (distance == 0 || distance > unitStats.attackRange)
        {
            Debug.Log("적이 공격 범위 밖에 있습니다.");
            return;
        }

        if (CombetSystem.Instance == null)
        {
            Debug.LogError("PlayerController requires a CombetSystem.", this);
            return;
        }

        if (CombetSystem.Instance.ResolveCombat(unitStats, target))
        {
            unitStats.hasActed = true;
            actionMode = PlayerActionMode.None;
            CalculateMoveRange();
        }
    }

    public void SetActionMode(PlayerActionMode mode)
    {
        if (!isSelected || unitStats == null || TurnManager == null || !TurnManager.PlayerTurn)
            return;

        if ((mode == PlayerActionMode.Move && unitStats.hasMove) ||
            (mode == PlayerActionMode.Attack && unitStats.hasActed))
            return;

        actionMode = mode;
        CalculateMoveRange();
    }

    private void ClearEnemySelections()
    {
        foreach (PlayerController controller in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            controller.selectedEnemy = null;
            controller.selectedEnemyStats = null;
        }
    }

    private void CancelSelection()
    {
        if (!isSelected && selectedEnemy == null && selectedEnemyStats == null)
            return;

        isSelected = false;
        selectedEnemy = null;
        selectedEnemyStats = null;
        actionMode = PlayerActionMode.None;
        reachablePositions.Clear();
        UpdateRangeDisplay();
    }

    // BFS로 이동 가능한 칸을 계산하며, 아군이 점유한 칸은 통과 경로로만 허용합니다.
    private void CalculateMoveRange()
    {
        reachablePositions.Clear();

        if (unitStats.hasMove)
        {
            UpdateHighlights();
            return;
        }

        Queue<(Vector2Int position, int distance)> queue =
            new Queue<(Vector2Int, int)>();
        HashSet<Vector2Int> visitedPositions = new HashSet<Vector2Int> { currentPosition };

        queue.Enqueue((currentPosition, 0));

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current.distance >= unitStats.EffectiveMoveRange)
                continue;

            foreach (Vector2Int direction in directions)
            {
                Vector2Int nextPosition = current.position + direction;
                if (!gridManager.IsInsideGrid(nextPosition) || !visitedPositions.Add(nextPosition))
                    continue;

                bool canPassThrough = false;
                if (gridManager.TryGetOccupant(nextPosition, out GameObject occupant))
                {
                    UnitStats occupantStats = occupant.GetComponent<UnitStats>();
                    canPassThrough = occupant != gameObject && occupantStats != null &&
                                     occupantStats.team == Team.Player;
                    if (!canPassThrough)
                        continue;
                }
                else
                {
                    reachablePositions.Add(nextPosition);
                }

                queue.Enqueue((nextPosition, current.distance + 1));
            }
        }

        UpdateHighlights();
    }

    private void UpdateHighlights()
    {
        if (gridOverlay == null)
            return;

        if (!isSelected)
        {
            UpdateRangeDisplay();
            return;
        }

        HashSet<Vector2Int> moveRangeCells = actionMode == PlayerActionMode.Move
            ? new HashSet<Vector2Int>(reachablePositions)
            : new HashSet<Vector2Int>();
        HashSet<Vector2Int> attackRangeCells = new HashSet<Vector2Int>();
        if ((actionMode == PlayerActionMode.Attack || actionMode == PlayerActionMode.Move) && !unitStats.hasActed)
        {
            HashSet<Vector2Int> attackOrigins = new HashSet<Vector2Int> { currentPosition };
            // 이동 모드에서는 이동 가능한 각 칸에서 공격할 수 있는 범위도 함께 미리 보여줍니다.
            if (actionMode == PlayerActionMode.Move)
                attackOrigins.UnionWith(reachablePositions);

            foreach (Vector2Int attackOrigin in attackOrigins)
            {
                for (int x = attackOrigin.x - unitStats.attackRange;
                     x <= attackOrigin.x + unitStats.attackRange;
                     x++)
                {
                    for (int y = attackOrigin.y - unitStats.attackRange;
                         y <= attackOrigin.y + unitStats.attackRange;
                         y++)
                    {
                        Vector2Int cell = new Vector2Int(x, y);
                        int distance = Mathf.Abs(x - attackOrigin.x) + Mathf.Abs(y - attackOrigin.y);
                        bool overlapsMoveRange = actionMode == PlayerActionMode.Move && reachablePositions.Contains(cell);
                        if (distance == 0 || distance > unitStats.attackRange ||
                            !gridManager.IsInsideGrid(cell) || overlapsMoveRange)
                            continue;

                        if (gridManager.TryGetOccupant(cell, out GameObject occupant))
                        {
                            UnitStats target = occupant.GetComponent<UnitStats>();
                            if (target == null || target.team == unitStats.team || target.currentHealth <= 0)
                                continue;
                        }

                        attackRangeCells.Add(cell);
                    }
                }
            }
        }

        gridOverlay.SetHighlights(moveRangeCells, attackRangeCells);
    }

    // 플레이어 선택, 개별 적 선택, Tab 전체 표시 중 현재 상태에 맞춰 범위를 그립니다.
    private void UpdateRangeDisplay()
    {
        if (gridOverlay == null)
            return;

        if (isSelected)
        {
            UpdateHighlights();
            return;
        }

        if (selectedEnemy != null)
        {
            selectedEnemy.GetReachableRanges(out HashSet<Vector2Int> enemyMoveCells, out HashSet<Vector2Int> enemyAttackCells);
            gridOverlay.SetHighlights(enemyMoveCells, enemyAttackCells);
            return;
        }

        if (showAllEnemyRanges)
        {
            HashSet<Vector2Int> allMoveCells = new HashSet<Vector2Int>();
            HashSet<Vector2Int> allAttackCells = new HashSet<Vector2Int>();
            EnemyUnitController[] enemies = FindObjectsByType<EnemyUnitController>(FindObjectsSortMode.None);
            foreach (EnemyUnitController enemy in enemies)
            {
                enemy.GetReachableRanges(out HashSet<Vector2Int> enemyMoveCells, out HashSet<Vector2Int> enemyAttackCells);
                allMoveCells.UnionWith(enemyMoveCells);
                allAttackCells.UnionWith(enemyAttackCells);
            }

            gridOverlay.SetHighlights(allMoveCells, allAttackCells);
            return;
        }

        gridOverlay.SetHighlights(new HashSet<Vector2Int>(), new HashSet<Vector2Int>());
    }

}
