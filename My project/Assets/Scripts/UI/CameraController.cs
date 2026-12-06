using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    public GridManager gridManager;
    public float moveSpeed = 10f;
    public float fastMoveMultiplier = 2f;
    public float minZoom = 2f;
    public float maxZoom = 15f;
    public float zoomSpeed = 0.5f;

    private Camera cameraComponent;
    private Vector2 lastPanMousePosition;

    private void Awake()
    {
        cameraComponent = GetComponent<Camera>();

        if (gridManager == null)
            Debug.LogError("CameraController에 GridManager를 연결해야 합니다.", this);
    }

    // 방향키/WASD, Ctrl+휠, 휠 클릭 드래그 입력을 처리합니다.
    private void Update()
    {
        HandleZoom();
        HandleMousePan();

        if (gridManager == null || Keyboard.current == null)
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

    // Ctrl을 누른 상태에서 휠을 굴릴 때, 입력 장치의 스크롤 단위와 관계없이 줌합니다.
    private void HandleZoom()
    {
        if (cameraComponent == null || !cameraComponent.orthographic || Mouse.current == null ||
            Keyboard.current == null || !Keyboard.current.ctrlKey.isPressed)
            return;

        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Approximately(scroll, 0f))
            return;

        // 휠 한 칸마다 설정된 줌 속도만큼 크기를 바꿉니다. 크기가 작아질수록 화면이 확대됩니다.
        cameraComponent.orthographicSize = Mathf.Clamp(
            cameraComponent.orthographicSize - Mathf.Sign(scroll) * zoomSpeed,
            minZoom,
            maxZoom);
    }

    // 휠 버튼을 누른 채 오른쪽으로 드래그하면 카메라를 왼쪽으로 이동시킵니다.
    private void HandleMousePan()
    {
        if (Mouse.current == null || cameraComponent == null || !cameraComponent.orthographic)
            return;

        if (Mouse.current.middleButton.wasPressedThisFrame)
        {
            lastPanMousePosition = Mouse.current.position.ReadValue();
            return;
        }

        if (!Mouse.current.middleButton.isPressed)
            return;

        Vector2 currentMousePosition = Mouse.current.position.ReadValue();
        Vector2 mouseDelta = currentMousePosition - lastPanMousePosition;
        lastPanMousePosition = currentMousePosition;

        // 픽셀 이동량을 월드 좌표로 변환하고 반대 방향으로 카메라를 움직입니다.
        float worldUnitsPerPixel = cameraComponent.orthographicSize * 2f / Screen.height;
        transform.position -= new Vector3(mouseDelta.x, mouseDelta.y, 0f) * worldUnitsPerPixel;

        if (gridManager != null)
            KeepCameraInsideGrid();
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