using System;
using System.Collections.Generic;
using UnityEngine;

public enum UnitUpgradeType
{
    Health,
    AttackPower,
    Defense,
    MoveRange,
    AttackRange,
    CriticalChance
}

[Serializable]
public class UnitProgressionRecord
{
    public string timestamp;
    public string description;
}

public class UnitStats : MonoBehaviour
{
    public UnitType unitType = UnitType.Infantry;
    public int level = 1;
    public int experience;
    public int health = 100;
    public int currentHealth = 100;
    public Team team = Team.Player;
    public int attackPower = 10;
    public int defense = 5;
    public int moveRange = 3;
    public int attackRange = 1;
    public int supportRange = 1;
    public float criticalChance = 0.1f;
    public float criticalMultiplier = 2.0f;
    public int attackPerTurn = 1;
    public bool hasMove = false;
    public bool hasActed = false;

    [SerializeField] private List<UnitProgressionRecord> progressionHistory = new List<UnitProgressionRecord>();

    public IReadOnlyList<UnitProgressionRecord> ProgressionHistory => progressionHistory;
    public int ExperienceToNextLevel => 100 * level * level;
    public int SupportHealthValue => health;
    public int SupportAttackValue => attackPower;
    public int SupportDefenseValue => defense;
    public int EffectiveHealth => health + GetSupportHealthBonus();
    public int EffectiveAttackPower => attackPower + GetSupportAttackBonus();
    public int EffectiveDefense => defense + GetSupportDefenseBonus();
    public int EffectiveMoveRange => Mathf.Max(0, moveRange);
    public int EffectiveSupportRange => unitType == UnitType.Officer
        ? 1
        : supportRange + (IsInOfficerAura(this) ? 1 : 0);
    public string SupportRangeDescription => unitType == UnitType.Officer
        ? "3x3"
        : $"{EffectiveSupportRange}칸";
    public string SupportStatusDescription => GetSupportStatusDescription();

    private static GridManager supportGridManager;

    private int GetSupportHealthBonus()
    {
        CalculateSupportBonuses(this, out int healthBonus, out _, out _);
        return healthBonus;
    }

    private int GetSupportAttackBonus()
    {
        CalculateSupportBonuses(this, out _, out int attackBonus, out _);
        return attackBonus;
    }

    private int GetSupportDefenseBonus()
    {
        CalculateSupportBonuses(this, out _, out _, out int defenseBonus);
        return defenseBonus;
    }

    private string GetSupportStatusDescription()
    {
        if (currentHealth <= 0)
            return "지원 없음";

        int statSupportCount = 0;
        int medicSupportCount = 0;
        int healthBonus = 0;
        int attackBonus = 0;
        int defenseBonus = 0;
        foreach (UnitStats supporter in FindObjectsByType<UnitStats>(FindObjectsSortMode.None))
        {
            if (supporter == null || supporter == this || supporter.team != team || supporter.currentHealth <= 0 ||
                !IsWithinSupportRange(supporter, this))
                continue;

            if (supporter.unitType == UnitType.Medic)
            {
                medicSupportCount++;
                continue;
            }

            statSupportCount++;
            healthBonus += Mathf.CeilToInt(supporter.SupportHealthValue * 0.05f);
            attackBonus += Mathf.CeilToInt(supporter.SupportAttackValue * 0.05f);
            defenseBonus += Mathf.CeilToInt(supporter.SupportDefenseValue * 0.05f);
        }

        bool officerRangeBonus = unitType != UnitType.Officer && IsInOfficerAura(this);
        if (statSupportCount == 0 && medicSupportCount == 0 && !officerRangeBonus)
            return "지원 없음";

        List<string> effects = new List<string>();
        if (statSupportCount > 0)
            effects.Add($"능력치 지원 {statSupportCount}명 (+체력 {healthBonus}, 공격력 {attackBonus}, 방어력 {defenseBonus})");
        if (medicSupportCount > 0)
            effects.Add($"치유 범위 내 의무병 {medicSupportCount}명");
        if (officerRangeBonus)
            effects.Add("장교 지휘 범위 +1");
        return $"지원받는 중 · {string.Join(" · ", effects)}";
    }

    // 주변의 각 아군 지원 효과를 합산해 체력, 공격력, 방어력에 적용합니다.
    private static void CalculateSupportBonuses(UnitStats recipient, out int healthBonus, out int attackBonus, out int defenseBonus)
    {
        healthBonus = 0;
        attackBonus = 0;
        defenseBonus = 0;
        if (recipient == null || recipient.currentHealth <= 0)
            return;

        foreach (UnitStats supporter in FindObjectsByType<UnitStats>(FindObjectsSortMode.None))
        {
            if (supporter == null || supporter == recipient || supporter.team != recipient.team ||
                supporter.currentHealth <= 0 || supporter.unitType == UnitType.Medic ||
                !IsWithinSupportRange(supporter, recipient))
                continue;

            // 이 값은 기본 스탯에 영구 성장(강화·레벨업)만 반영하며, 지원 보너스는 포함하지 않습니다.
            healthBonus += Mathf.CeilToInt(supporter.SupportHealthValue * 0.05f);
            attackBonus += Mathf.CeilToInt(supporter.SupportAttackValue * 0.05f);
            defenseBonus += Mathf.CeilToInt(supporter.SupportDefenseValue * 0.05f);
        }
    }

    // 각 팀 턴이 시작될 때 소속 유닛의 체력을 의무병 지원으로 회복합니다.
    public static void ApplyTurnStartSupport(Team team)
    {
        UnitStats[] units = FindObjectsByType<UnitStats>(FindObjectsSortMode.None);
        foreach (UnitStats unit in units)
        {
            if (unit != null && unit.team == team && unit.currentHealth > unit.EffectiveHealth)
                unit.currentHealth = unit.EffectiveHealth;
        }

        foreach (UnitStats medic in units)
        {
            if (medic == null || medic.team != team || medic.unitType != UnitType.Medic || medic.currentHealth <= 0)
                continue;

            int healAmount = Mathf.Max(1, Mathf.CeilToInt(medic.health * 0.05f));
            foreach (UnitStats ally in units)
            {
                if (ally == null || ally == medic || ally.team != team || ally.currentHealth <= 0 ||
                    !IsWithinSupportRange(medic, ally))
                    continue;

                ally.currentHealth = Mathf.Min(ally.currentHealth + healAmount, ally.EffectiveHealth);
            }
        }
    }

    private static bool IsWithinSupportRange(UnitStats supporter, UnitStats recipient)
    {
        GridManager grid = GetSupportGridManager();
        Vector2Int sourcePosition = GetGridPosition(supporter, grid);
        Vector2Int targetPosition = GetGridPosition(recipient, grid);
        int distanceX = Mathf.Abs(sourcePosition.x - targetPosition.x);
        int distanceY = Mathf.Abs(sourcePosition.y - targetPosition.y);

        if (supporter.unitType == UnitType.Officer)
            return distanceX <= 1 && distanceY <= 1;

        int range = Mathf.Max(0, supporter.supportRange + (IsInOfficerAura(supporter) ? 1 : 0));
        return distanceX + distanceY <= range;
    }

    private static bool IsInOfficerAura(UnitStats unit)
    {
        if (unit == null)
            return false;

        GridManager grid = GetSupportGridManager();
        Vector2Int position = GetGridPosition(unit, grid);
        foreach (UnitStats officer in FindObjectsByType<UnitStats>(FindObjectsSortMode.None))
        {
            if (officer == null || officer.team != unit.team || officer.unitType != UnitType.Officer ||
                officer.currentHealth <= 0)
                continue;

            Vector2Int officerPosition = GetGridPosition(officer, grid);
            if (Mathf.Abs(position.x - officerPosition.x) <= 1 && Mathf.Abs(position.y - officerPosition.y) <= 1)
                return true;
        }

        return false;
    }

    private static GridManager GetSupportGridManager()
    {
        if (supportGridManager == null)
            supportGridManager = FindFirstObjectByType<GridManager>();
        return supportGridManager;
    }

    private static Vector2Int GetGridPosition(UnitStats unit, GridManager grid)
    {
        float cellSize = grid != null ? grid.cellSize : 1f;
        return new Vector2Int(
            Mathf.RoundToInt(unit.transform.position.x / cellSize),
            Mathf.RoundToInt(unit.transform.position.y / cellSize));
    }

    private void Awake()
    {
        // 저장된 현재 체력이 최대 체력 범위를 벗어나지 않게 보정합니다.
        currentHealth = Mathf.Clamp(currentHealth, 0, health);

        if (progressionHistory == null)
            progressionHistory = new List<UnitProgressionRecord>();
    }

    // 구매한 병과의 기본 능력치를 지정하고 새 유닛의 성장을 초기화합니다.
    public void ConfigureForClass(UnitType type)
    {
        unitType = type;
        level = 1;
        experience = 0;
        team = Team.Player;
        hasMove = false;
        hasActed = false;
        criticalChance = 0.1f;
        criticalMultiplier = 2f;
        attackPerTurn = 1;

        switch (type)
        {
            case UnitType.Infantry:
                health = 120; attackPower = 12; defense = 6; moveRange = 3; attackRange = 1; supportRange = 1;
                break;
            case UnitType.Missile:
                health = 80; attackPower = 16; defense = 3; moveRange = 3; attackRange = 3; supportRange = 1;
                break;
            case UnitType.Medic:
                health = 90; attackPower = 7; defense = 4; moveRange = 3; attackRange = 1; supportRange = 2;
                break;
            case UnitType.Cavalry:
                health = 140; attackPower = 15; defense = 5; moveRange = 5; attackRange = 1; supportRange = 1;
                break;
            case UnitType.Officer:
                health = 100; attackPower = 10; defense = 5; moveRange = 3; attackRange = 1; supportRange = 1;
                break;
            default:
                Debug.LogWarning($"Unsupported unit class: {type}", this);
                return;
        }

        currentHealth = health;
    }

    // 처치 경험치를 쌓고, 레벨 요구량을 넘을 때마다 병과에 맞는 성장을 적용합니다.
    public void GainExperience(int amount)
    {
        if (team != Team.Player || amount <= 0)
            return;

        experience += amount;
        while (experience >= ExperienceToNextLevel)
        {
            experience -= ExperienceToNextLevel;
            level++;
            ApplyLevelUpGrowth();
        }
    }

    private void ApplyLevelUpGrowth()
    {
        int healthGain;
        int attackGain;
        int defenseGain;
        switch (unitType)
        {
            case UnitType.Infantry:
                healthGain = 15; attackGain = 2; defenseGain = 1;
                break;
            case UnitType.Missile:
                healthGain = 8; attackGain = 3; defenseGain = 0;
                break;
            case UnitType.Medic:
                healthGain = 10; attackGain = 1; defenseGain = 1;
                break;
            case UnitType.Cavalry:
                healthGain = 15; attackGain = 3; defenseGain = 1;
                break;
            case UnitType.Officer:
                healthGain = 10; attackGain = 2; defenseGain = 1;
                break;
            default:
                Debug.LogWarning($"Unsupported unit class during level-up: {unitType}", this);
                return;
        }

        health += healthGain;
        currentHealth += healthGain;
        attackPower += attackGain;
        defense += defenseGain;
        AddHistory($"레벨 {level}: 체력 +{healthGain}, 공격력 +{attackGain}, 방어력 +{defenseGain}");
    }

    // 능력치를 강화하고, 변경 내용을 이력에 남깁니다.
    public bool Upgrade(UnitUpgradeType upgradeType)
    {
        string description;
        switch (upgradeType)
        {
            case UnitUpgradeType.Health:
                health += 10;
                currentHealth += 10;
                description = "체력 +10";
                break;
            case UnitUpgradeType.AttackPower:
                attackPower++;
                description = "공격력 +1";
                break;
            case UnitUpgradeType.Defense:
                defense++;
                description = "방어력 +1";
                break;
            case UnitUpgradeType.MoveRange:
                moveRange++;
                description = "이동 거리 +1";
                break;
            case UnitUpgradeType.AttackRange:
                attackRange++;
                description = "공격 거리 +1";
                break;
            case UnitUpgradeType.CriticalChance:
                if (criticalChance >= 1f)
                    return false;
                criticalChance = Mathf.Min(criticalChance + 0.05f, 1f);
                description = "치명타 확률 +5%";
                break;
            default:
                Debug.LogWarning($"Unsupported unit upgrade: {upgradeType}", this);
                return false;
        }

        AddHistory($"강화: {description}");
        return true;
    }

    private void AddHistory(string description)
    {
        progressionHistory.Add(new UnitProgressionRecord
        {
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            description = description
        });
    }

    public float EDPS
    {
        get
        {
            float averageDamage = EffectiveAttackPower * (1 + criticalChance * (criticalMultiplier - 1));
            return averageDamage * attackPerTurn;
        }
    }

    public float EHP
    {
        get
        {
            return EffectiveHealth * (1 + EffectiveDefense / 100f);
        }
    }

    public float GetCombetPower()
    {
        return EDPS * EHP;
    }

    // 방어력을 피해에서 빼고, 체력이 0이 되면 유닛을 제거합니다.
    public void TakeDamage(int damage)
    {
        int actualDamage = Mathf.Max(damage - EffectiveDefense, 0) * 4;
        currentHealth = Mathf.Max(currentHealth - actualDamage, 0);
        Debug.Log($"{gameObject.name} took {actualDamage} damage. Remaining health: {currentHealth}");
        if (currentHealth <= 0)
            Die();
    }

    private void Die()
    {
        Debug.Log($"{gameObject.name} has died.");
        Destroy(gameObject);
    }
}
