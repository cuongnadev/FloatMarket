using System;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Game.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Portrait camera controller (Phase 7):
  /// - 2-finger pinch + pan on mobile or cursor-centered scroll zoom on PC.
  /// - Multi-mode smooth panning while zoomed in: dedicated Pan toggle button (1-finger / left-drag anywhere),
  ///   auto-pan when touching off-river sand/palms, 2-finger drag, middle-mouse / Alt+Left-drag, and WASD/Arrow keys.
  /// - Smoothly tracks active boats during simulation while respecting Top/Bottom HUD safe bounds.
  /// - Supports ResetToOverview button; zero GC allocations in LateUpdate.
  /// </summary>
  public sealed class PortraitCameraController : MonoBehaviour
  {
    [Header("System References")]
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private GameplayRunner runner;
    [SerializeField] private PathDrawerInput pathDrawer;

    [Header("Zoom & Focus Tuning")]
    [SerializeField] private float zoomSmoothTime = 0.14f;
    [SerializeField] private float panSmoothTime = 0.14f;
    [SerializeField] private float minZoomFactor = 0.36f;
    [SerializeField] private float simFocusMinFactor = 0.68f;
    [SerializeField] private float pcZoomStep = 0.75f;
    [SerializeField] private float pcKeyPanSpeed = 8.5f;

    public bool IsGestureActive { get; private set; }
    public bool IsModifiedFromOverview { get; private set; }
    public bool IsZoomedIn => _hasBaseFit && _targetOrtho < _baseOrtho - 0.12f;
    public bool IsPanModeActive { get; private set; }

    public event Action<bool> OnCameraViewModified;
    public event Action<bool> OnPanModeChanged;

    private Camera _cam;
    private Vector3 _baseFocus;
    private float _baseOrtho;
    private Bounds _worldBounds;
    private float _viewportCenterXNorm;
    private float _viewportCenterYNorm;
    private Vector3 _camRight;
    private Vector3 _camUp;
    private float _det;
    private bool _hasBaseFit;

    private Vector3 _targetFocus;
    private Vector3 _currentFocus;
    private float _targetOrtho;
    private float _currentOrtho;
    private Vector3 _focusVel;
    private float _orthoVel;

    private bool _pinching;
    private bool _waitAllFingersUp;
    private float _prevPinchDist;
    private Vector2 _prevPinchMid;

    private bool _mousePanning;
    private Vector3 _prevMousePos;

    private bool _singleTouchSimPanning;
    private Vector2 _prevSingleTouchPos;
    private bool _leftMousePanning;
    private Vector3 _prevLeftMousePos;
    private bool _manualOverrideDuringSim;
    private bool _lastZoomedInState;

    private readonly Plane _boardGroundPlane = new Plane(Vector3.up, new Vector3(0f, -0.044f, 0f));

    private IInputLockService _inputLock;
    private ISceneNavigator _sceneNavigator;
    private IModalStateRegistry _modalStates;
    private bool _runnerSubscribed;

    public void InitializeServices(
      GameplayRunner runnerRef,
      PathDrawerInput pathDrawerRef,
      IInputLockService inputLock,
      ISceneNavigator sceneNavigator,
      IModalStateRegistry modalStates)
    {
      if (_runnerSubscribed && runner != null)
      {
        runner.OnRunStateChanged -= HandleRunStateChanged;
        runner.OnLevelLoaded -= HandleLevelLoaded;
        _runnerSubscribed = false;
      }

      if (runner == null) runner = runnerRef;
      if (pathDrawer == null) pathDrawer = pathDrawerRef;
      _inputLock = inputLock;
      _sceneNavigator = sceneNavigator;
      _modalStates = modalStates;

      if (isActiveAndEnabled && runner != null)
      {
        runner.OnRunStateChanged += HandleRunStateChanged;
        runner.OnLevelLoaded += HandleLevelLoaded;
        _runnerSubscribed = true;
      }
    }

    private void Awake()
    {
      if (board == null) board = GetComponent<BoardBuilder3D>();
    }

    private void OnEnable()
    {
      if (runner != null && !_runnerSubscribed)
      {
        runner.OnRunStateChanged += HandleRunStateChanged;
        runner.OnLevelLoaded += HandleLevelLoaded;
        _runnerSubscribed = true;
      }
    }

    private void OnDisable()
    {
      if (runner != null && _runnerSubscribed)
      {
        runner.OnRunStateChanged -= HandleRunStateChanged;
        runner.OnLevelLoaded -= HandleLevelLoaded;
        _runnerSubscribed = false;
      }
      IsGestureActive = false;
      _pinching = false;
      _waitAllFingersUp = false;
      _mousePanning = false;
      _singleTouchSimPanning = false;
      _leftMousePanning = false;
      SetPanMode(false);
    }

    public void SetPanMode(bool active)
    {
      if (IsPanModeActive == active) return;
      IsPanModeActive = active;
      _singleTouchSimPanning = false;
      _leftMousePanning = false;
      if (active)
      {
        pathDrawer?.CancelActiveStroke();
      }
      OnPanModeChanged?.Invoke(IsPanModeActive);
    }

    public void TogglePanMode()
    {
      SetPanMode(!IsPanModeActive);
    }

    public void SetBaseFit(
      Camera cam,
      Vector3 baseFocus,
      float baseOrtho,
      Bounds worldBounds,
      float viewportCenterXNorm,
      float viewportCenterYNorm)
    {
      _cam = cam;
      _baseFocus = baseFocus;
      _baseOrtho = Mathf.Max(0.5f, baseOrtho);
      _worldBounds = worldBounds;
      _viewportCenterXNorm = viewportCenterXNorm;
      _viewportCenterYNorm = viewportCenterYNorm;

      if (_cam != null)
      {
        _camRight = _cam.transform.right;
        _camUp = _cam.transform.up;
        _det = _camRight.x * _camUp.z - _camRight.z * _camUp.x;
      }

      bool isRunning = runner != null && runner.IsRunning;
      if (!_hasBaseFit || (!IsModifiedFromOverview && !isRunning))
      {
        _targetFocus = _baseFocus;
        _currentFocus = _baseFocus;
        _targetOrtho = _baseOrtho;
        _currentOrtho = _baseOrtho;
        _focusVel = Vector3.zero;
        _orthoVel = 0f;
        ApplyCameraTransformImmediate();
      }
      else
      {
        float minO = _baseOrtho * minZoomFactor;
        float maxO = _baseOrtho * 1.02f;
        _targetOrtho = Mathf.Clamp(_targetOrtho, minO, maxO);
        _currentOrtho = Mathf.Clamp(_currentOrtho, minO, maxO);
        ClampFocusToBounds(ref _targetFocus, expandExitNorth: runner != null && runner.IsDeparting);
        ClampFocusToBounds(ref _currentFocus, expandExitNorth: runner != null && runner.IsDeparting);
      }

      _hasBaseFit = true;
      UpdateModifiedState();
    }

    public void ResetToOverview(bool instant = false)
    {
      if (!_hasBaseFit) return;

      SetPanMode(false);
      _targetFocus = _baseFocus;
      _targetOrtho = _baseOrtho;
      _manualOverrideDuringSim = runner != null && runner.IsRunning;

      if (instant)
      {
        _currentFocus = _baseFocus;
        _currentOrtho = _baseOrtho;
        _focusVel = Vector3.zero;
        _orthoVel = 0f;
        ApplyCameraTransformImmediate();
      }

      UpdateModifiedState();
    }

    private void HandleRunStateChanged(bool isRunning)
    {
      SetPanMode(false);
      _manualOverrideDuringSim = false;
      _singleTouchSimPanning = false;
      _leftMousePanning = false;
      if (!isRunning)
      {
        ResetToOverview(instant: false);
      }
    }

    private void HandleLevelLoaded()
    {
      SetPanMode(false);
      _manualOverrideDuringSim = false;
      _pinching = false;
      _waitAllFingersUp = false;
      _mousePanning = false;
      _singleTouchSimPanning = false;
      _leftMousePanning = false;
      IsGestureActive = false;
      ResetToOverview(instant: true);
    }

    private void LateUpdate()
    {
      if (!_hasBaseFit || _cam == null) return;
      if (GameplayVFX.IsShakingCamera) return;

      bool blockedByUiModal = (_sceneNavigator != null && _sceneNavigator.IsTransitioning)
        || (_inputLock != null && _inputLock.BlocksCameraInput)
        || (_modalStates != null && _modalStates.IsModalOpen("radio_wheel"));
      bool isRunning = runner != null && runner.IsRunning;
      bool isDeparting = isRunning && runner.IsDeparting;

      if (blockedByUiModal)
      {
        _pinching = false;
        _waitAllFingersUp = false;
        _mousePanning = false;
        _singleTouchSimPanning = false;
        _leftMousePanning = false;
        IsGestureActive = false;
      }
      else
      {
        bool gestured = ProcessTouchAndMouseGestures(isRunning);
        if (gestured && isRunning)
        {
          _manualOverrideDuringSim = true;
        }
      }

      if (isRunning && !_manualOverrideDuringSim && !_pinching && !_mousePanning && !_singleTouchSimPanning && !_leftMousePanning)
      {
        ComputeSimulationFocusTarget(isDeparting);
      }

      ClampFocusToBounds(ref _targetFocus, isDeparting);

      bool nowZoomedIn = IsZoomedIn;
      if (nowZoomedIn != _lastZoomedInState)
      {
        _lastZoomedInState = nowZoomedIn;
        if (!nowZoomedIn && IsPanModeActive)
        {
          SetPanMode(false);
        }
        else
        {
          OnPanModeChanged?.Invoke(IsPanModeActive);
        }
      }

      float dt = Time.unscaledDeltaTime;
      if (dt > 0f)
      {
        float smoothPan = Mathf.Max(0.02f, panSmoothTime);
        float smoothZoom = Mathf.Max(0.02f, zoomSmoothTime);
        _currentFocus = Vector3.SmoothDamp(_currentFocus, _targetFocus, ref _focusVel, smoothPan, Mathf.Infinity, dt);
        _currentOrtho = Mathf.SmoothDamp(_currentOrtho, _targetOrtho, ref _orthoVel, smoothZoom, Mathf.Infinity, dt);
      }

      ApplyCameraTransformImmediate();
      UpdateModifiedState();
    }

    private bool ProcessTouchAndMouseGestures(bool isRunning)
    {
      bool modifiedThisFrame = false;
      float minOrtho = _baseOrtho * minZoomFactor;
      float maxOrtho = _baseOrtho * 1.02f;

      int touchCount = Input.touchCount;
      if (touchCount >= 2)
      {
        Touch t0 = Input.GetTouch(0);
        Touch t1 = Input.GetTouch(1);
        float dist = Vector2.Distance(t0.position, t1.position);
        Vector2 mid = (t0.position + t1.position) * 0.5f;

        if (!_pinching)
        {
          _pinching = true;
          _waitAllFingersUp = true;
          _singleTouchSimPanning = false;
          _prevPinchDist = Mathf.Max(1f, dist);
          _prevPinchMid = mid;
          pathDrawer?.CancelActiveStroke();
        }
        else
        {
          if (_prevPinchDist > 5f && dist > 5f)
          {
            float ratio = _prevPinchDist / dist;
            float newOrtho = Mathf.Clamp(_targetOrtho * ratio, minOrtho, maxOrtho);
            ZoomTowardScreenPoint(newOrtho, mid);
          }

          Vector2 midDelta = mid - _prevPinchMid;
          if (midDelta.sqrMagnitude > 0.0001f)
          {
            PanTargetByScreenDelta(midDelta);
          }

          _prevPinchDist = Mathf.Max(1f, dist);
          _prevPinchMid = mid;
        }

        IsGestureActive = true;
        return true;
      }

      if (_pinching)
      {
        _pinching = false;
      }

      if (_waitAllFingersUp)
      {
        if (touchCount == 0)
        {
          _waitAllFingersUp = false;
          IsGestureActive = false;
        }
        else
        {
          IsGestureActive = true;
          return false;
        }
      }

      bool zoomedIn = IsZoomedIn;
      bool canFullSingleDrag = IsPanModeActive || isRunning;

      // Mobile (single finger): pan anywhere during simulation or active PanMode; drag from outer bank when zoomed in
      if (touchCount == 1)
      {
        Touch t = Input.GetTouch(0);
        if (t.phase == TouchPhase.Began)
        {
          if (!IsTouchOverUI(t.fingerId) && (canFullSingleDrag || (zoomedIn && IsScreenPosOutsideWalkableWater(t.position))))
          {
            _singleTouchSimPanning = true;
            _prevSingleTouchPos = t.position;
          }
        }
        else if (_singleTouchSimPanning && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary))
        {
          Vector2 delta = t.position - _prevSingleTouchPos;
          if (delta.sqrMagnitude > 0.01f)
          {
            PanTargetByScreenDelta(delta);
            modifiedThisFrame = true;
          }
          _prevSingleTouchPos = t.position;
        }
        else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
        {
          _singleTouchSimPanning = false;
        }
      }
      else
      {
        _singleTouchSimPanning = false;
      }

      // PC mouse wheel: zoom toward pointer position
      float scroll = Input.mouseScrollDelta.y;
      if (Mathf.Abs(scroll) > 0.001f && !IsMouseOverUI())
      {
        float newOrtho = Mathf.Clamp(_targetOrtho - scroll * pcZoomStep, minOrtho, maxOrtho);
        ZoomTowardScreenPoint(newOrtho, Input.mousePosition);
        modifiedThisFrame = true;
      }

      // Middle mouse or Alt + Left-drag pans anytime
      bool middleDown = Input.GetMouseButtonDown(2) || (Input.GetKey(KeyCode.LeftAlt) && Input.GetMouseButtonDown(0));
      bool middleHeld = Input.GetMouseButton(2) || (Input.GetKey(KeyCode.LeftAlt) && Input.GetMouseButton(0));

      if (middleDown && !IsMouseOverUI())
      {
        _mousePanning = true;
        _prevMousePos = Input.mousePosition;
        pathDrawer?.CancelActiveStroke();
      }
      else if (_mousePanning && middleHeld)
      {
        Vector3 curMouse = Input.mousePosition;
        Vector2 delta = new Vector2(curMouse.x - _prevMousePos.x, curMouse.y - _prevMousePos.y);
        if (delta.sqrMagnitude > 0.0001f)
        {
          PanTargetByScreenDelta(delta);
          modifiedThisFrame = true;
        }
        _prevMousePos = curMouse;
      }
      else if (_mousePanning && !middleHeld)
      {
        _mousePanning = false;
      }

      // Left mouse (PC without touch): full-board pan in PanMode/running, or drag from off-river sand when zoomed in
      if (touchCount == 0 && !middleHeld)
      {
        if (Input.GetMouseButtonDown(0))
        {
          if (!IsMouseOverUI() && (canFullSingleDrag || (zoomedIn && IsScreenPosOutsideWalkableWater(Input.mousePosition))))
          {
            _leftMousePanning = true;
            _prevLeftMousePos = Input.mousePosition;
          }
        }
        else if (_leftMousePanning && Input.GetMouseButton(0))
        {
          Vector3 curMouse = Input.mousePosition;
          Vector2 delta = new Vector2(curMouse.x - _prevLeftMousePos.x, curMouse.y - _prevLeftMousePos.y);
          if (delta.sqrMagnitude > 0.0001f)
          {
            PanTargetByScreenDelta(delta);
            modifiedThisFrame = true;
          }
          _prevLeftMousePos = curMouse;
        }
        else if (_leftMousePanning && !Input.GetMouseButton(0))
        {
          _leftMousePanning = false;
        }
      }
      else if (!Input.GetMouseButton(0))
      {
        _leftMousePanning = false;
      }

      // WASD / Arrow keys pan camera smoothly while zoomed in
      if (zoomedIn || IsPanModeActive)
      {
        float moveX = 0f;
        float moveY = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveX -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveX += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) moveY -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) moveY += 1f;

        if (moveX != 0f || moveY != 0f)
        {
          float step = pcKeyPanSpeed * Time.unscaledDeltaTime * (_currentOrtho / Mathf.Max(1f, _baseOrtho));
          MoveTargetFocusByBasisDelta(moveX * step, moveY * step);
          modifiedThisFrame = true;
        }
      }

      IsGestureActive = _pinching || _waitAllFingersUp || _mousePanning || _singleTouchSimPanning || _leftMousePanning;
      return modifiedThisFrame || IsGestureActive;
    }

    private void ZoomTowardScreenPoint(float newOrtho, Vector2 screenPoint)
    {
      float oldOrtho = _targetOrtho;
      float deltaOrtho = oldOrtho - newOrtho;
      _targetOrtho = newOrtho;

      if (Mathf.Abs(deltaOrtho) <= 0.0001f || Screen.width <= 0 || Screen.height <= 0) return;

      float aspect = _cam != null ? Mathf.Max(0.25f, _cam.aspect) : 0.5625f;
      float ndcX = (screenPoint.x / Screen.width) * 2f - 1f;
      float ndcY = (screenPoint.y / Screen.height) * 2f - 1f;

      MoveTargetFocusByBasisDelta(ndcX * deltaOrtho * aspect, ndcY * deltaOrtho);
    }

    private void PanTargetByScreenDelta(Vector2 screenDeltaPx)
    {
      if (Screen.height <= 0) return;
      float worldUnitsPerPx = (2f * _currentOrtho) / Screen.height;
      MoveTargetFocusByBasisDelta(-screenDeltaPx.x * worldUnitsPerPx, -screenDeltaPx.y * worldUnitsPerPx);
    }

    private void MoveTargetFocusByBasisDelta(float deltaR, float deltaU)
    {
      if (Mathf.Abs(_det) <= 0.0001f) return;
      float dx = (deltaR * _camUp.z - _camRight.z * deltaU) / _det;
      float dz = (_camRight.x * deltaU - deltaR * _camUp.x) / _det;
      _targetFocus.x += dx;
      _targetFocus.z += dz;
      _targetFocus.y = 0f;
    }

    private bool IsScreenPosOutsideWalkableWater(Vector2 screenPos)
    {
      if (_cam == null || board == null || board.CurrentLevel == null) return false;
      Ray ray = _cam.ScreenPointToRay(screenPos);
      if (!_boardGroundPlane.Raycast(ray, out float enter)) return true;

      Vector3 hitWorld = ray.GetPoint(enter);
      GheGame.Core.Cell cell = GridCoords.WorldToCell(hitWorld);
      GheGame.Core.Level level = board.CurrentLevel;
      if (!level.InBounds(cell)) return true;

      GheGame.Core.Tile tile = level.Grid[cell.X, cell.Y];
      return tile == null || tile.Kind == GheGame.Core.TileKind.Bank;
    }

    private void ComputeSimulationFocusTarget(bool isDeparting)
    {
      if (board == null || Mathf.Abs(_det) <= 0.0001f) return;

      float minR = float.MaxValue;
      float maxR = float.MinValue;
      float minU = float.MaxValue;
      float maxU = float.MinValue;
      int boatCount = 0;

      foreach (var kv in board.BoatTransforms)
      {
        Transform tr = kv.Value;
        if (tr == null) continue;
        boatCount++;
        Vector3 p = tr.position;
        IncludePoint(p.x, 0f, p.z, ref minR, ref maxR, ref minU, ref maxU);
        IncludePoint(p.x, 0.95f, p.z, ref minR, ref maxR, ref minU, ref maxU);
      }

      if (isDeparting && board.MotherTransform != null)
      {
        Transform m = board.MotherTransform;
        boatCount++;
        Vector3 mp = m.position;
        IncludePoint(mp.x, 0f, mp.z, ref minR, ref maxR, ref minU, ref maxU);
        IncludePoint(mp.x, 1.25f, mp.z, ref minR, ref maxR, ref minU, ref maxU);
      }

      if (boatCount == 0) return;

      float padR = 1.45f;
      float padU = 1.35f;
      float halfW = (maxR - minR) * 0.5f + padR;
      float halfH = (maxU - minU) * 0.5f + padU;
      float aspect = Mathf.Max(0.25f, _cam.aspect);

      float approxUsableH = Mathf.Clamp(1f - Mathf.Abs(_viewportCenterYNorm) - 0.16f, 0.35f, 0.78f);
      float neededOrtho = Mathf.Max(halfH / approxUsableH, halfW / (aspect * 0.88f));
      float minSimOrtho = _baseOrtho * simFocusMinFactor;
      _targetOrtho = Mathf.Clamp(neededOrtho, minSimOrtho, _baseOrtho);

      float centerR = (minR + maxR) * 0.5f;
      float centerU = (minU + maxU) * 0.5f;
      float targetR = centerR - _viewportCenterXNorm * _targetOrtho * aspect;
      float targetU = centerU - _viewportCenterYNorm * _targetOrtho;

      float fx = (targetR * _camUp.z - _camRight.z * targetU) / _det;
      float fz = (_camRight.x * targetU - targetR * _camUp.x) / _det;
      _targetFocus = new Vector3(fx, 0f, fz);
    }

    private void IncludePoint(float x, float y, float z, ref float minR, ref float maxR, ref float minU, ref float maxU)
    {
      float r = x * _camRight.x + y * _camRight.y + z * _camRight.z;
      float u = x * _camUp.x + y * _camUp.y + z * _camUp.z;
      if (r < minR) minR = r;
      if (r > maxR) maxR = r;
      if (u < minU) minU = u;
      if (u > maxU) maxU = u;
    }

    private void ClampFocusToBounds(ref Vector3 focus, bool expandExitNorth)
    {
      float padX = 2.6f;
      float padZBottom = 2.6f;
      float padZTop = expandExitNorth ? 11f : 3.2f;

      focus.x = Mathf.Clamp(focus.x, _worldBounds.min.x - padX, _worldBounds.max.x + padX);
      focus.z = Mathf.Clamp(focus.z, _worldBounds.min.z - padZBottom, _worldBounds.max.z + padZTop);
      focus.y = 0f;
    }

    private void ApplyCameraTransformImmediate()
    {
      if (_cam == null) return;
      _cam.orthographicSize = _currentOrtho;
      _cam.transform.position = _currentFocus - _cam.transform.forward * 20f;
    }

    private void UpdateModifiedState()
    {
      float focusDistSqr = (_targetFocus - _baseFocus).sqrMagnitude;
      float orthoDiff = Mathf.Abs(_targetOrtho - _baseOrtho);
      bool modified = focusDistSqr > 0.04f || orthoDiff > 0.06f;
      if (modified != IsModifiedFromOverview)
      {
        IsModifiedFromOverview = modified;
        OnCameraViewModified?.Invoke(modified);
      }
    }

    private static bool IsTouchOverUI(int fingerId)
    {
      return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
    }

    private static bool IsMouseOverUI()
    {
      return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
  }
}
