using System.Collections;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Interactive visual tutorial hand (M5) using tutorial_hand.png for onboarding levels:
  /// - w1-01: Demonstrates straight swipe (1,1 -> 4,1), then points at the Play button!
  /// - w1-02: Demonstrates an S-curve swipe around palm islands.
  /// - w1-03: Demonstrates merging Boat 2's lane up into Boat 1 at (3,1).
  /// - w1-08: Points to Anchor mode button -> then taps (2,2) to drop the Anchor!
  /// Automatically hides whenever the player touches the screen, boats sail, or clouds transition; never blocks touch input.
  /// </summary>
  public class TutorialHandController : MonoBehaviour
  {
    private enum TutorialStepKind
    {
      None,
      DragCells,
      TapButton,
      TapCell
    }

    [Header("Gameplay System References")]
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private PathDrawerInput pathDrawer;
    [SerializeField] private GameplayRunner runner;

    [Header("UI Canvas & Target Buttons")]
    [SerializeField] private Canvas hudCanvas;
    [SerializeField] private RectTransform btnPlayStopRect;
    [SerializeField] private RectTransform btnModeAnchorRect;

    [Header("Hand Sprite (assign tutorial_hand from Art/Sprites/UI/Sliced)")]
    [SerializeField] private Sprite handSprite;
    [SerializeField] private float handSize = 118f;
    [SerializeField] private float idleDelayBeforeShow = 0.85f;

    private RectTransform _handRect;
    private Image _handImg;
    private CanvasGroup _handGroup;
    private RectTransform _ringRect;
    private Image _ringImg;

    private static Sprite _ringSprite;

    private Camera _mainCam;
    private Coroutine _animRoutine;
    private TutorialStepKind _activeKind = TutorialStepKind.None;
    private string _activeSignature = "";
    private float _idleTimer;

    private void Awake()
    {
      BuildHandUI();
    }

    private void OnEnable()
    {
      if (runner != null)
      {
        runner.OnLevelLoaded += ResetTutorialTimer;
        runner.OnRunStateChanged += HandleRunStateChanged;
      }
      if (pathDrawer != null)
      {
        pathDrawer.OnBoardEdited += HandleBoardOrModeChanged;
        pathDrawer.OnModeChanged += HandleModeChanged;
      }
    }

    private void OnDisable()
    {
      if (runner != null)
      {
        runner.OnLevelLoaded -= ResetTutorialTimer;
        runner.OnRunStateChanged -= HandleRunStateChanged;
      }
      if (pathDrawer != null)
      {
        pathDrawer.OnBoardEdited -= HandleBoardOrModeChanged;
        pathDrawer.OnModeChanged -= HandleModeChanged;
      }
      StopHandImmediate();
    }

    private void Update()
    {
      if (_handRect == null || handSprite == null || board == null || board.CurrentLevel == null || pathDrawer == null)
      {
        StopHandImmediate();
        return;
      }

      // Hide immediately during simulation, cloud transition, or active touch/drag
      bool userTouching = Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.touchCount > 0;
      if ((runner != null && runner.IsRunning) || CloudTransition.IsTransitioning || GameGuideController.IsOpen || RadioWheelUI.IsModalOpen || userTouching)
      {
        _idleTimer = 0f;
        StopHandImmediate();
        return;
      }

      _idleTimer += Time.unscaledDeltaTime;
      if (_idleTimer < idleDelayBeforeShow)
      {
        return;
      }

      ResolveTutorialStep(out TutorialStepKind kind, out Cell[] pathCells, out RectTransform targetUi, out string sig);
      if (kind == TutorialStepKind.None)
      {
        StopHandImmediate();
        return;
      }

      if (sig != _activeSignature || _animRoutine == null)
      {
        StopHandImmediate();
        _activeKind = kind;
        _activeSignature = sig;
        _animRoutine = StartCoroutine(RunStepLoop(kind, pathCells, targetUi));
      }
    }

    private void ResetTutorialTimer()
    {
      _idleTimer = 0f;
      StopHandImmediate();
    }

    private void HandleRunStateChanged(bool isRunning)
    {
      if (isRunning)
      {
        _idleTimer = 0f;
        StopHandImmediate();
      }
    }

    private void HandleBoardOrModeChanged()
    {
      // Wait briefly right after the player finishes drawing before pointing to the next step (e.g. Play on 1-1)
      _idleTimer = 0.25f;
      StopHandImmediate();
    }

    private void HandleModeChanged(EditToolMode _)
    {
      _idleTimer = 0.35f;
      StopHandImmediate();
    }

    /// <summary>Selects the appropriate tutorial hand gesture sequence for onboarding levels.</summary>
    private void ResolveTutorialStep(
      out TutorialStepKind kind,
      out Cell[] cells,
      out RectTransform targetUi,
      out string signature)
    {
      kind = TutorialStepKind.None;
      cells = null;
      targetUi = null;
      signature = "";

      string id = board.CurrentLevel.Id;

      if (id == "w1-01")
      {
        // Step 1: Drag 4 straight tiles -> Step 2: Tap Play button
        if (pathDrawer.TotalUsed < 4)
        {
          kind = TutorialStepKind.DragCells;
          cells = new[] { new Cell(1, 1), new Cell(2, 1), new Cell(3, 1), new Cell(4, 1) };
          signature = "w1-01_drag";
        }
        else if (btnPlayStopRect != null)
        {
          kind = TutorialStepKind.TapButton;
          targetUi = btnPlayStopRect;
          signature = "w1-01_play";
        }
        return;
      }

      if (id == "w1-02")
      {
        // Show one S-curve drag demo when the board is empty (hides as soon as player starts drawing)
        if (pathDrawer.TotalUsed == 0)
        {
          kind = TutorialStepKind.DragCells;
          cells = new[]
          {
            new Cell(1, 1), new Cell(2, 1), new Cell(2, 2), new Cell(2, 3),
            new Cell(3, 3), new Cell(4, 3), new Cell(4, 2), new Cell(4, 1), new Cell(5, 1)
          };
          signature = "w1-02_curve";
        }
        return;
      }

      if (id == "w1-03")
      {
        // Demo dragging Boat 2's branch up to merge into Boat 1 at (3,1) when board is empty
        if (pathDrawer.TotalUsed == 0)
        {
          kind = TutorialStepKind.DragCells;
          cells = new[]
          {
            new Cell(1, 4), new Cell(2, 4), new Cell(3, 4), new Cell(3, 3), new Cell(3, 2), new Cell(3, 1)
          };
          signature = "w1-03_merge";
        }
        return;
      }

      if (id == "w1-08")
      {
        // Anchor tutorial: drag first 2 straight tiles -> select Anchor mode -> tap (2,2)
        if (pathDrawer.TotalUsed < 2)
        {
          kind = TutorialStepKind.DragCells;
          cells = new[] { new Cell(1, 2), new Cell(2, 2) };
          signature = "w1-08_drag";
        }
        else if (pathDrawer.AnchorsUsed == 0)
        {
          if (pathDrawer.CurrentMode != EditToolMode.Anchor && btnModeAnchorRect != null)
          {
            kind = TutorialStepKind.TapButton;
            targetUi = btnModeAnchorRect;
            signature = "w1-08_select_anchor";
          }
          else
          {
            kind = TutorialStepKind.TapCell;
            cells = new[] { new Cell(2, 2) };
            signature = "w1-08_drop_anchor";
          }
        }
      }
    }

    // ==================== TUTORIAL HAND ANIMATION LOOP ====================

    private IEnumerator RunStepLoop(TutorialStepKind kind, Cell[] cells, RectTransform targetUi)
    {
      _handRect.gameObject.SetActive(true);
      _handRect.SetAsLastSibling();

      while (true)
      {
        if (kind == TutorialStepKind.DragCells && cells != null && cells.Length >= 2)
        {
          yield return PlayDragAnimation(cells);
          yield return new WaitForSecondsRealtime(0.55f);
        }
        else if (kind == TutorialStepKind.TapButton && targetUi != null)
        {
          yield return PlayTapAnimation(() => targetUi.position);
          yield return new WaitForSecondsRealtime(0.45f);
        }
        else if (kind == TutorialStepKind.TapCell && cells != null && cells.Length > 0)
        {
          Cell targetCell = cells[0];
          yield return PlayTapAnimation(() => CellToScreen(targetCell));
          yield return new WaitForSecondsRealtime(0.50f);
        }
        else
        {
          yield break;
        }
      }
    }

    private IEnumerator PlayDragAnimation(Cell[] cells)
    {
      Vector3 startScreen = CellToScreen(cells[0]);
      _handRect.position = startScreen + new Vector3(16f, 24f, 0f);
      _handRect.localScale = Vector3.one * 1.06f;
      _handRect.localRotation = Quaternion.Euler(0f, 0f, 8f);

      // 1. Fade in and lower fingertip onto the starting tile
      float fadeIn = 0.22f;
      float t = 0f;
      while (t < fadeIn)
      {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / fadeIn);
        _handGroup.alpha = k;
        _handRect.position = Vector3.Lerp(startScreen + new Vector3(14f, 22f, 0f), startScreen, k);
        _handRect.localScale = Vector3.one * Mathf.Lerp(1.06f, 0.88f, k);
        _handRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(8f, -10f, k));
        yield return null;
      }

      // Emit touch ripple at drag start cell
      StartCoroutine(PulseTouchRingRoutine(startScreen));
      yield return new WaitForSecondsRealtime(0.14f);

      // 2. Glide smoothly across each cell along the guided path
      float secPerSegment = cells.Length <= 4 ? 0.34f : 0.24f;
      for (int i = 0; i < cells.Length - 1; i++)
      {
        float segT = 0f;
        while (segT < secPerSegment)
        {
          segT += Time.unscaledDeltaTime;
          float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(segT / secPerSegment));
          Vector3 a = CellToScreen(cells[i]);
          Vector3 b = CellToScreen(cells[i + 1]);
          _handRect.position = Vector3.Lerp(a, b, k);
          yield return null;
        }
      }

      // 3. Pause briefly at the endpoint, lift finger, and fade out
      Vector3 endScreen = CellToScreen(cells[cells.Length - 1]);
      _handRect.position = endScreen;
      yield return new WaitForSecondsRealtime(0.18f);

      float fadeOut = 0.24f;
      t = 0f;
      while (t < fadeOut)
      {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / fadeOut);
        _handGroup.alpha = 1f - k;
        _handRect.position = Vector3.Lerp(endScreen, endScreen + new Vector3(14f, 24f, 0f), k);
        _handRect.localScale = Vector3.one * Mathf.Lerp(0.88f, 1.06f, k);
        _handRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-10f, 8f, k));
        yield return null;
      }
      _handGroup.alpha = 0f;
    }

    private IEnumerator PlayTapAnimation(System.Func<Vector3> getScreenPos)
    {
      Vector3 p = getScreenPos();
      _handRect.position = p + new Vector3(12f, 20f, 0f);
      _handRect.localScale = Vector3.one * 1.05f;
      _handRect.localRotation = Quaternion.Euler(0f, 0f, 8f);

      // Fade hand in
      float fadeIn = 0.18f;
      float t = 0f;
      while (t < fadeIn)
      {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / fadeIn);
        _handGroup.alpha = k;
        _handRect.position = getScreenPos() + new Vector3(12f, 20f, 0f);
        yield return null;
      }

      // Double pulse (Tap - Tap)
      for (int tap = 0; tap < 2; tap++)
      {
        float pressDur = 0.16f;
        t = 0f;
        while (t < pressDur)
        {
          t += Time.unscaledDeltaTime;
          float k = Mathf.Clamp01(t / pressDur);
          Vector3 cur = getScreenPos();
          _handRect.position = Vector3.Lerp(cur + new Vector3(12f, 20f, 0f), cur, k);
          _handRect.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.85f, k);
          _handRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(8f, -12f, k));
          yield return null;
        }

        StartCoroutine(PulseTouchRingRoutine(getScreenPos()));
        yield return new WaitForSecondsRealtime(0.08f);

        float upDur = 0.18f;
        t = 0f;
        while (t < upDur)
        {
          t += Time.unscaledDeltaTime;
          float k = Mathf.Clamp01(t / upDur);
          Vector3 cur = getScreenPos();
          _handRect.position = Vector3.Lerp(cur, cur + new Vector3(12f, 20f, 0f), k);
          _handRect.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.05f, k);
          _handRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, 8f, k));
          yield return null;
        }
      }

      // Fade out and rest briefly
      float fadeOut = 0.20f;
      t = 0f;
      while (t < fadeOut)
      {
        t += Time.unscaledDeltaTime;
        _handGroup.alpha = 1f - Mathf.Clamp01(t / fadeOut);
        yield return null;
      }
      _handGroup.alpha = 0f;
    }

    private IEnumerator PulseTouchRingRoutine(Vector3 screenPos)
    {
      if (_ringRect == null || _ringImg == null) yield break;

      _ringRect.gameObject.SetActive(true);
      _ringRect.position = screenPos;
      _ringRect.SetAsLastSibling();
      if (_handRect != null) _handRect.SetAsLastSibling();

      float dur = 0.36f;
      float t = 0f;
      while (t < dur)
      {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / dur);
        float ease = 1f - Mathf.Pow(1f - k, 2.5f);
        float s = Mathf.Lerp(0.35f, 1.45f, ease);
        _ringRect.localScale = Vector3.one * s;
        _ringImg.color = new Color(1.00f, 0.90f, 0.36f, (1f - k) * 0.92f);
        yield return null;
      }

      _ringRect.gameObject.SetActive(false);
    }

    private Vector3 CellToScreen(Cell cell)
    {
      if (_mainCam == null) _mainCam = Camera.main;
      if (_mainCam == null) return Vector3.zero;
      Vector3 wp = GridCoords.CellToWorld(cell, -0.040f);
      Vector3 sp = _mainCam.WorldToScreenPoint(wp);
      return new Vector3(sp.x, sp.y, 0f);
    }

    private void StopHandImmediate()
    {
      if (_animRoutine != null)
      {
        StopCoroutine(_animRoutine);
        _animRoutine = null;
      }
      _activeKind = TutorialStepKind.None;
      _activeSignature = "";
      if (_handRect != null) _handRect.gameObject.SetActive(false);
      if (_ringRect != null) _ringRect.gameObject.SetActive(false);
    }

    private void BuildHandUI()
    {
      Transform parent = hudCanvas != null ? hudCanvas.transform : transform;

      // 1. Golden ripple spawned on finger touchdown
      if (_ringSprite == null) _ringSprite = CreateRingUiSprite(96);
      var ringGo = new GameObject("Tutorial_TouchRing");
      ringGo.transform.SetParent(parent, false);
      _ringImg = ringGo.AddComponent<Image>();
      _ringImg.sprite = _ringSprite;
      _ringImg.raycastTarget = false;
      _ringRect = _ringImg.rectTransform;
      _ringRect.sizeDelta = new Vector2(72f, 72f);
      ringGo.SetActive(false);

      // 2. Hand pointer graphic (pivot aligned cleanly to index fingertip (0.35, 0.93) on tutorial_hand.png)
      var handGo = new GameObject("Tutorial_HandPointer");
      handGo.transform.SetParent(parent, false);
      _handImg = handGo.AddComponent<Image>();
      _handImg.sprite = handSprite;
      _handImg.preserveAspect = true;
      _handImg.raycastTarget = false;

      _handGroup = handGo.AddComponent<CanvasGroup>();
      _handGroup.blocksRaycasts = false;
      _handGroup.interactable = false;

      _handRect = _handImg.rectTransform;
      _handRect.pivot = new Vector2(0.35f, 0.93f);
      _handRect.sizeDelta = new Vector2(handSize, handSize);
      handGo.SetActive(false);
    }

    private static Sprite CreateRingUiSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float r = Mathf.Sqrt(nx * nx + ny * ny);
          float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.80f) / 0.14f);
          pixels[y * size + x] = new Color(1f, 1f, 1f, ring * ring);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
  }
}