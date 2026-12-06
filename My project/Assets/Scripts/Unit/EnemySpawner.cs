using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    public GridManager gridManager;
    public GameObject enemyPrefab;
    public Sprite infantrySprite;
    public Sprite missileSprite;
    public Sprite cavalrySprite;
    public Sprite medicSprite;
    public Sprite officerSprite;
    [Min(1)] public int initialEnemiesPerWave = 3;
    [Min(1)] public int wavesPerAdditionalEnemy = 3;
    [Min(1)] public int enemyIncreaseChangeWave = 15;
    [Min(1)] public int enemiesPerIncreaseBeforeChange = 3;
    [Min(1)] public int enemiesPerIncreaseAfterChange = 5;
    [Min(16)] public int officerStartWave = 16;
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

        int increaseSteps = (waveNumber - 1) / Mathf.Max(1, wavesPerAdditionalEnemy);
        int stepsBeforeChange = (enemyIncreaseChangeWave - 1) / Mathf.Max(1, wavesPerAdditionalEnemy);
        int earlyIncreases = Mathf.Min(increaseSteps, stepsBeforeChange) * enemiesPerIncreaseBeforeChange;
        int lateIncreases = Mathf.Max(0, increaseSteps - stepsBeforeChange) * enemiesPerIncreaseAfterChange;
        int enemiesToSpawn = initialEnemiesPerWave + earlyIncreases + lateIncreases;
        int statTier = (waveNumber - 1) / Mathf.Max(1, wavesPerStatIncrease);
        List<UnitType> waveComposition = CreateWaveComposition(waveNumber, enemiesToSpawn);
        int spawnedCount = 0;

        for (int i = 0; i < waveComposition.Count; i++)
        {
            if (!TrySpawnFromNextAvailableEdge(statTier, waveComposition[i]))
                break;

            spawnedCount++;
        }

        Debug.Log($"Wave {waveNumber}: spawned {spawnedCount}/{enemiesToSpawn} enemies ({string.Join(", ", waveComposition)}).", this);
    }

    private List<UnitType> CreateWaveComposition(int waveNumber, int enemiesToSpawn)
    {
        List<UnitType> regularClasses = new List<UnitType>
        {
            UnitType.Infantry,
            UnitType.Missile,
            UnitType.Cavalry,
            UnitType.Medic
        };
        List<UnitType> composition = new List<UnitType>(enemiesToSpawn);
        int officerCount = waveNumber >= officerStartWave ? enemiesToSpawn / 4 : 0;
        int regularCount = enemiesToSpawn - officerCount;

        while (composition.Count < regularCount)
        {
            Shuffle(regularClasses);
            for (int i = 0; i < regularClasses.Count && composition.Count < regularCount; i++)
                composition.Add(regularClasses[i]);
        }

        for (int i = 0; i < officerCount; i++)
            composition.Add(UnitType.Officer);

        Shuffle(composition);
        return composition;
    }

    private static void Shuffle<T>(IList<T> values)
    {
        for (int i = values.Count - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            T value = values[i];
            values[i] = values[swapIndex];
            values[swapIndex] = value;
        }
    }

    private void ApplyClassSprite(GameObject enemy, UnitType unitType)
    {
        Sprite sprite;
        switch (unitType)
        {
            case UnitType.Infantry: sprite = infantrySprite; break;
            case UnitType.Missile: sprite = missileSprite; break;
            case UnitType.Cavalry: sprite = cavalrySprite; break;
            case UnitType.Medic: sprite = medicSprite; break;
            case UnitType.Officer: sprite = officerSprite; break;
            default: sprite = null; break;
        }

        if (sprite == null)
        {
            Debug.LogWarning($"No enemy sprite is configured for unit type {unitType}.", this);
            return;
        }

        foreach (SpriteRenderer spriteRenderer in enemy.GetComponentsInChildren<SpriteRenderer>(true))
        {
            spriteRenderer.sprite = sprite;
            spriteRenderer.color = Color.white;
            spriteRenderer.enabled = true;
            spriteRenderer.sortingOrder = Mathf.Max(spriteRenderer.sortingOrder, 1);
        }
    }

    // 변을 순서대로 살펴 빈 칸을 찾고, 병과별 능력치와 스프라이트를 적용해 생성합니다.
    private bool TrySpawnFromNextAvailableEdge(int statTier, UnitType unitType)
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

            stats.ConfigureForClass(unitType);
            stats.team = Team.Enemy;
            stats.health += statTier * healthIncreasePerTier;
            stats.currentHealth = stats.health;
            stats.attackPower += statTier * attackIncreasePerTier;
            stats.defense += statTier * defenseIncreasePerTier;
            ApplyClassSprite(enemy, stats.unitType);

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
