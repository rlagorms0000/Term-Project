using UnityEngine;

[RequireComponent(typeof(UnitStats))]
public class UnitManagementUI : MonoBehaviour
{
    // UI 입력은 장면 전체의 Canvas/EventSystem이 판정합니다.
    public bool IsPointerOverWindow()
    {
        return GameUIManager.IsPointerOverUI();
    }
}
