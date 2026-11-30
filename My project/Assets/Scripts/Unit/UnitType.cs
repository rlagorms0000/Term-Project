// 유닛의 소속 팀입니다. 전투에서 아군과 적군을 구분할 때 사용합니다.
public enum Team
{
    Player,
    Enemy
}

// 지원 유닛이 제공할 수 있는 지원 효과 종류입니다.
public enum SupportType
{
    Heal,
    additionalAttack,
    buff,
    debuff
}

// 유닛의 병과를 구분합니다.
public enum UnitType
{
    Infantry,
    Missile,
    Cavalry,
    Medic,
    Officer
}