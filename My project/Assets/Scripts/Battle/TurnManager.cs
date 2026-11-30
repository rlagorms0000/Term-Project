using System.Collections;
using UnityEngine;

public class TurnManager : MonoBehaviour
{
    public bool PlayerTurn = true;
    public bool EnemyTurn = false;
    public float enemyTurnDuration = 0.5f;
    public bool GameOver { get; private set; }
    public int CurrentWave { get; private set; }
    public EnemySpawner enemySpawner;

    public static TurnManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        if (enemySpawner == null)
            enemySpawner = FindFirstObjectByType<EnemySpawner>();
        SetTurn(Team.Player);
    }

    // 첫 웨이브는 플레이어의 첫 턴이 시작될 때 준비합니다.
    private void Start()
    {
        if (enemySpawner == null)
            enemySpawner = FindFirstObjectByType<EnemySpawner>();

        if (enemySpawner == null)
        {
            Debug.LogError("TurnManager requires an EnemySpawner to start enemy waves.", this);
            return;
        }

        CurrentWave = 1;
        enemySpawner.SpawnWave(CurrentWave);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // 플레이어 턴을 끝내고 적 웨이브 진행 코루틴을 시작합니다.
    public void EndPlayerTurn()
    {
        if (!PlayerTurn || GameOver)
            return;

        SetTurn(Team.Enemy);
        ResetTeamActions(Team.Enemy);
        StartCoroutine(ResolveEnemyTurn());
    }

    // 잠깐 대기한 뒤 적 생성과 이동을 처리하고 플레이어 턴으로 넘깁니다.
    private IEnumerator ResolveEnemyTurn()
    {
        yield return new WaitForSeconds(enemyTurnDuration);
        if (GameOver)
            yield break;

        CurrentWave++;
        if (enemySpawner == null)
            enemySpawner = FindFirstObjectByType<EnemySpawner>();

        if (enemySpawner == null)
            Debug.LogError("TurnManager requires an EnemySpawner to run enemy waves.", this);
        else
            enemySpawner.SpawnWave(CurrentWave);

        EnemyUnitController[] enemies = FindObjectsByType<EnemyUnitController>(FindObjectsSortMode.None);
        foreach (EnemyUnitController enemy in enemies)
        {
            if (GameOver)
                yield break;

            enemy.MoveTowardObjective();
        }

        if (!GameOver)
            BeginPlayerTurn();
    }

    private void BeginPlayerTurn()
    {
        if (GameOver)
            return;

        ResetTeamActions(Team.Player);
        SetTurn(Team.Player);
    }

    public void TriggerGameOver()
    {
        if (GameOver)
            return;

        GameOver = true;
        PlayerTurn = false;
        EnemyTurn = false;
        Debug.Log("게임 오버: 적 유닛이 방어 목표 칸에 진입했습니다.");
    }

    private void OnGUI()
    {
        if (!GameOver)
            return;

        GUI.Box(new Rect(0, 0, Screen.width, Screen.height), GUIContent.none);
        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 36,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "게임 오버\n방어 목표가 점령되었습니다.", style);
    }

    // 지정한 팀의 유닛 행동 상태를 초기화해 새 턴을 준비합니다.
    private void ResetTeamActions(Team team)
    {
        UnitStats[] units = FindObjectsByType<UnitStats>(FindObjectsSortMode.None);
        foreach (UnitStats unit in units)
        {
            if (unit.team != team)
                continue;

            unit.hasMove = false;
            unit.hasActed = false;
        }
    }

    private void SetTurn(Team team)
    {
        PlayerTurn = team == Team.Player;
        EnemyTurn = team == Team.Enemy;
        Debug.Log(PlayerTurn ? "플레이어 턴" : "적 턴");
    }
}
