using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    public GridManager gridManager;
    public float moveSpeed = 5f;
    public float fastMoveMultiplier = 2f;
    public float minZoom = 2f;
    public float maxZoom = 15f;
    public float zoomSpeed = 0.01f;

    private Camera cameraComponent;

    private void Awake()
    {
        cameraComponent = GetComponent<Camera>();

        if (gridManager == null)
            Debug.LogError("CameraController에 GridManager를 연결해야 합니다.", this);
    }

    // 방향키/WASD로 이동하고, Ctrl+휠로 줌을 조절하며 Shift를 누르면 더 빠르게 이동합니다.
    private void Update()
    {
        if (Keyboard.current == null)
            return;

        HandleZoom();
        if (gridManager == null)
            return;

        float x = 0f;
        float y = 0f;
        Keyboard keyboard = Keyboard.current;

        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x--;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x++;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y--;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y++;

        // Shift를 누르는 동안 이동 속도에 배수를 적용합니다.
        float currentMoveSpeed = moveSpeed * (keyboard.shiftKey.isPressed ? fastMoveMultiplier : 1f);
        Vector3 movement = new Vector3(x, y, 0f).normalized * currentMoveSpeed * Time.deltaTime;
        transform.position += movement;

        KeepCameraInsideGrid();
    }

    // Ctrl을 누른 상태에서만 휠 입력을 카메라의 orthographic size에 반영합니다.
    private void HandleZoom()
    {
        if (cameraComponent == null || !cameraComponent.orthographic || Mouse.current == null ||
            !Keyboard.current.ctrlKey.isPressed)
            return;

        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Approximately(scroll, 0f))
            return;

        // 휠을 위로 올리면 size를 줄여 확대하고, 아래로 내리면 size를 키워 축소합니다.
        cameraComponent.orthographicSize = Mathf.Clamp(
            cameraComponent.orthographicSize - scroll * zoomSpeed,
            minZoom,
            maxZoom);
    }

    // 카메라 중심이 격자 영역을 벗어나지 않게 좌표를 보정합니다.
    private void KeepCameraInsideGrid()
    {
        float cellSize = gridManager.cellSize;
        float minX = -cellSize / 2f;
        float maxX = (gridManager.width - 0.5f) * cellSize;
        float minY = -cellSize / 2f;
        float maxY = (gridManager.height - 0.5f) * cellSize;

        Vector3 position = transform.position;
        position.x = Mathf.Clamp(position.x, minX, maxX);
        position.y = Mathf.Clamp(position.y, minY, maxY);
        transform.position = position;
    }
}