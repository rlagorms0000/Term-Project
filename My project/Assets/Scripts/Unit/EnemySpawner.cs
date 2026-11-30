using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    public GridManager gridManager;
    public GameObject enemyPrefab;
    [Min(1)] public int initialEnemiesPerWave = 1;
    [Min(1)] public int wavesPerAdditionalEnemy = 3;
    [Min(1)] public int wavesPerStatIncrease = 3;
    [Min(0)] public int healthIncreasePerTier = 10;
    [Min(0)] public int attackIncreasePerTier = 2;
    [Min(0)] public int defenseIncreasePerTier = 1;

    private int nextSpawnSide;

    private void Awake()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (gridManager == null)
            Debug.LogError("EnemySpawner requires a GridManager.", this);
        if (enemyPrefab == null)
            Debug.LogError("EnemySpawner requires an enemy prefab.", this);
    }

    // 웨이브 번호에 따라 적 수와 능력치 단계를 정해 적을 생성합니다.
    public void SpawnWave(int waveNumber)
    {
        if (gridManager == null || enemyPrefab == null || waveNumber < 1)
            return;

        // 설정된 웨이브 간격마다 생성 수와 능력치 단계를 각각 한 단계 올립니다.
        int enemiesToSpawn = initialEnemiesPerWave + (waveNumber - 1) / Mathf.Max(1, wavesPerAdditionalEnemy);
        int statTier = (waveNumber - 1) / Mathf.Max(1, wavesPerStatIncrease);
        int spawnedCount = 0;

        for (int i = 0; i < enemiesToSpawn; i++)
        {
            if (!TrySpawnFromNextAvailableEdge(statTier))
                break;

            spawnedCount++;
        }

        Debug.Log($"Wave {waveNumber}: spawned {spawnedCount}/{enemiesToSpawn} enemies.", this);
    }

    // 변을 순서대로 살펴 빈 칸을 찾고, 생성 후 격자 점유를 등록합니다.
    private bool TrySpawnFromNextAvailableEdge(int statTier)
    {
        for (int sideOffset = 0; sideOffset < 4; sideOffset++)
        {
            int side = (nextSpawnSide + sideOffset) % 4;
            if (!TryGetFreeEdgeCell(side, out Vector2Int spawnPosition))
                continue;

            nextSpawnSide = (side + 1) % 4;
            GameObject enemy = Instantiate(enemyPrefab, gridManager.GetWorldPosition(spawnPosition), Quaternion.identity);
            UnitStats stats = enemy.GetComponent<UnitStats>();
            if (stats == null)
            {
                Destroy(enemy);
                Debug.LogError("Enemy prefab must have a UnitStats component.", this);
                return false;
            }

            stats.team = Team.Enemy;
            stats.health += statTier * healthIncreasePerTier;
            stats.currentHealth = stats.health;
            stats.attackPower += statTier * attackIncreasePerTier;
            stats.defense += statTier * defenseIncreasePerTier;

            if (!gridManager.TryOccupyCell(spawnPosition, enemy))
            {
                Destroy(enemy);
                Debug.LogWarning($"Enemy spawn cell {spawnPosition} became occupied before placement.", this);
                return false;
            }

            return true;
        }

        Debug.LogWarning("No free edge cell is available for an enemy spawn.", this);
        return false;
    }

    // 지정된 맵 변에서 시작 위치를 무작위로 정하고 빈 칸을 순회합니다.
    private bool TryGetFreeEdgeCell(int side, out Vector2Int spawnPosition)
    {
        int edgeLength = side < 2 ? gridManager.height : gridManager.width;
        int startIndex = Random.Range(0, edgeLength);

        for (int offset = 0; offset < edgeLength; offset++)
        {
            int index = (startIndex + offset) % edgeLength;
            switch (side)
            {
                case 0:
                    spawnPosition = new Vector2Int(0, index);
                    break;
                case 1:
                    spawnPosition = new Vector2Int(gridManager.width - 1, index);
                    break;
                case 2:
                    spawnPosition = new Vector2Int(index, 0);
                    break;
                default:
                    spawnPosition = new Vector2Int(index, gridManager.height - 1);
                    break;
            }

            if (!gridManager.IsObjectiveCell(spawnPosition) && !gridManager.IsCellOccupied(spawnPosition))
                return true;
        }

        spawnPosition = default;
        return false;
    }
}
