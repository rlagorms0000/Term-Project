using UnityEngine;

public class CombetSystem : MonoBehaviour
{
    public static CombetSystem Instance { get; private set; }
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // 유효한 적대 대상인지 확인한 뒤 공격력으로 피해를 적용합니다.
    public bool ResolveCombat(UnitStats attacker, UnitStats defender)
    {
        if (attacker == null || defender == null || attacker.team == defender.team || defender.currentHealth <= 0)
        {
            Debug.LogWarning("Combat requires living units from opposing teams.", this);
            return false;
        }

        int previousHealth = defender.currentHealth;
        defender.TakeDamage(attacker.EffectiveAttackPower);
        int damage = previousHealth - defender.currentHealth;
        Debug.Log($"{attacker.name} attacked {defender.name} for {damage} damage. {defender.name} now has {defender.currentHealth} health.");

        // 적을 처치한 플레이어 유닛에게만 보상금과 경험치를 지급합니다.
        if (previousHealth > 0 && defender.currentHealth <= 0 &&
            attacker.team == Team.Player && defender.team == Team.Enemy)
        {
            if (GameEconomy.Instance == null)
                Debug.LogError("GameEconomy is required to reward enemy kills.", this);
            else
                GameEconomy.Instance.RewardEnemyKill(attacker);
        }

        return true;
    }
}