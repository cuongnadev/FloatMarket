using System.Collections;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Core;
using GheGame.Game.Gameplay;
using UnityEngine;

namespace GheGame.Game.Tutorial
{
  public enum TutorialState
  {
    Idle = 0,
    Running = 1,
    Done = 2
  }

  /// <summary>
  /// State machine (Idle -> Running(chain, step) -> Done) orchestrating extensible data-driven tutorials:
  /// - Tag-triggered chains loaded from Resources/Tutorials/tutorial_config.json.
  /// - Supports both INFO ("Tiếp") spotlights and direct Show &amp; Do PRACTICE/PLAY steps.
  /// - Shares TutorialTargetResolver between TutorialOverlay and DemoPlayer.
  /// - Enforces B5/B7 locking, 20s demo replay, 40s Hint bulb unlock, per-chain Skip, save/resume, and telemetry.
  /// </summary>
  [DefaultExecutionOrder(-5)]
  public sealed class TutorialManager : MonoBehaviour
  {
    private const float SecondHintUnlockSec = 40f;

    private static TutorialManager _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _instance = null;
    }

    public static bool IsActive => _instance != null && _instance.State == TutorialState.Running;
    public static bool BlocksBoardInput => InputGate.IsActionLocked(TutorialAction.BoardDraw);
    public static bool BlocksCameraInput => InputGate.BlocksCameraInput;

    public static bool BlocksShortcut(KeyCode key)
    {
      return InputGate.Current != null && InputGate.Current.BlocksShortcut(key);
    }

    [Header("Gameplay System References (wired by GameplaySceneInstaller)")]
    [SerializeField] private MonoBehaviour board;
    [SerializeField] private MonoBehaviour pathDrawer;
    [SerializeField] private MonoBehaviour runner;
    [SerializeField] private MonoBehaviour hud;
    [SerializeField] private MonoBehaviour hintController;
    [SerializeField] private MonoBehaviour cameraController;

    [Header("Overlay Rendering")]
    [SerializeField] private Canvas hudCanvas;
    [SerializeField] private Shader spotlightShader;
    [SerializeField] private Sprite handSprite;

    public TutorialState State { get; private set; } = TutorialState.Idle;
    public IInputLockService InputLock => _inputGate;
    public ITutorialProgressService ProgressService => _progressStore;

    private ITutorialBoardAdapter _boardAdapter;
    private ITutorialGameplayAdapter _gameplayAdapter;
    private ITutorialHudAdapter _hudAdapter;
    private IAudioService _audio;
    private ILocalizationService _loc;
    private ISceneNavigator _sceneNavigator;
    private ITutorialConfigProvider _configProvider;
    private bool _eventsSubscribed;

    private TutorialConfigDto _config;
    private TutorialProgressStore _progressStore;
    private TutorialAnalyticsLogger _analytics;
    private InputGate _inputGate;
    private StepEvaluator _evaluator;
    private TutorialTargetResolver _targetResolver;
    private TutorialOverlay _overlay;
    private DemoPlayer _demoPlayer;
    private bool _referencesResolved;

    private TutorialChainDto _activeChain;
    private TutorialStepDto _activeStep;
    private int _activeStepIndex;
    private float _stepElapsedSec;
    private bool _hint20Triggered;
    private bool _hint40Triggered;
    private bool _retractedDuringStroke;
    private bool _resumedColdPlay;
    private bool _exitRecordedForCurrentStep;
    private Coroutine _startChainRoutine;

    public void InitializeServices(
      ITutorialBoardAdapter boardAdapter,
      ITutorialGameplayAdapter gameplayAdapter,
      ITutorialHudAdapter hudAdapter,
      IAudioService audio,
      ILocalizationService localization,
      ISceneNavigator sceneNavigator,
      ITutorialConfigProvider configProvider)
    {
      UnsubscribeEvents();

      _boardAdapter = boardAdapter;
      _gameplayAdapter = gameplayAdapter;
      _hudAdapter = hudAdapter;
      _audio = audio;
      _loc = localization;
      _sceneNavigator = sceneNavigator;
      _configProvider = configProvider;

      _configProvider ??= new ResourcesTutorialConfigProvider();
      string configJson = _configProvider.LoadTutorialConfigJson();
      _config = !string.IsNullOrEmpty(configJson)
        ? TutorialConfigLoader.ParseJson(configJson)
        : new TutorialConfigDto();

      _targetResolver = new TutorialTargetResolver(hudCanvas, _boardAdapter, _gameplayAdapter, _hudAdapter);
      if (_overlay != null)
      {
        Destroy(_overlay.gameObject);
        _overlay = null;
      }

      var overlayGo = new GameObject("TutorialOverlay_Runtime");
      overlayGo.transform.SetParent(transform, false);
      _overlay = overlayGo.AddComponent<TutorialOverlay>();
      _overlay.Initialize(hudCanvas, _boardAdapter, _gameplayAdapter, _hudAdapter, _targetResolver, spotlightShader, _inputGate, _loc, _configProvider?.LoadGameFont());

      _demoPlayer = new DemoPlayer();
      _demoPlayer.Initialize(_overlay.DemoLayerParent, handSprite, _overlay.GameFont, _boardAdapter, _targetResolver);

      if (isActiveAndEnabled) SubscribeEvents();
      ScheduleChainEvaluation();
    }

    private void Awake()
    {
      _instance = this;
      ResolveMissingReferences();

      _progressStore = new TutorialProgressStore();
      _analytics = TutorialAnalyticsLogger.CreateDefault();
      _inputGate = new InputGate();
      _inputGate.AttachAsCurrent();
      _evaluator = new StepEvaluator();
    }

    private void OnDestroy()
    {
      RecordMidStepExitIfActive("scene_unload");
      _inputGate?.DetachIfCurrent();
      if (_instance == this) _instance = null;
    }

    private void OnApplicationPause(bool pauseStatus)
    {
      if (pauseStatus)
      {
        if (State == TutorialState.Running && _activeChain != null)
        {
          _progressStore?.SetActiveStep(_activeChain.id, _activeStepIndex);
        }
        RecordMidStepExitIfActive("app_pause");
      }
    }

    private void OnApplicationQuit()
    {
      if (State == TutorialState.Running && _activeChain != null)
      {
        _progressStore?.SetActiveStep(_activeChain.id, _activeStepIndex);
      }
      RecordMidStepExitIfActive("app_quit");
    }

    private void SubscribeEvents()
    {
      if (_eventsSubscribed) return;
      _eventsSubscribed = true;

      if (_gameplayAdapter != null)
      {
        _gameplayAdapter.OnLevelLoaded += HandleLevelLoaded;
        _gameplayAdapter.OnRunStateChanged += HandleRunStateChanged;
        _gameplayAdapter.OnBoardEditedDetailed += HandleBoardEdited;
        _gameplayAdapter.OnStrokeEnded += HandleStrokeEnded;
        _gameplayAdapter.OnModeChanged += HandleModeChanged;
      }
      if (_hudAdapter != null)
      {
        _hudAdapter.OnHintButtonUsed += HandleHintBulbUsed;
      }
      if (_overlay != null)
      {
        _overlay.OnNextClicked += HandleNextClicked;
        _overlay.OnSkipConfirmed += HandleSkipConfirmed;
      }
      if (_demoPlayer != null)
      {
        _demoPlayer.OnFirstLoopCompleted += HandleDemoFirstLoopCompleted;
      }
      if (_inputGate != null)
      {
        _inputGate.OnLockedTap += HandleLockedTap;
      }
      if (_loc != null)
      {
        _loc.OnLanguageChanged += HandleLanguageChanged;
      }
    }

    private void UnsubscribeEvents()
    {
      if (!_eventsSubscribed) return;
      _eventsSubscribed = false;

      if (_gameplayAdapter != null)
      {
        _gameplayAdapter.OnLevelLoaded -= HandleLevelLoaded;
        _gameplayAdapter.OnRunStateChanged -= HandleRunStateChanged;
        _gameplayAdapter.OnBoardEditedDetailed -= HandleBoardEdited;
        _gameplayAdapter.OnStrokeEnded -= HandleStrokeEnded;
        _gameplayAdapter.OnModeChanged -= HandleModeChanged;
      }
      if (_hudAdapter != null)
      {
        _hudAdapter.OnHintButtonUsed -= HandleHintBulbUsed;
      }
      if (_overlay != null)
      {
        _overlay.OnNextClicked -= HandleNextClicked;
        _overlay.OnSkipConfirmed -= HandleSkipConfirmed;
      }
      if (_demoPlayer != null)
      {
        _demoPlayer.OnFirstLoopCompleted -= HandleDemoFirstLoopCompleted;
      }
      if (_inputGate != null)
      {
        _inputGate.OnLockedTap -= HandleLockedTap;
      }
      if (_loc != null)
      {
        _loc.OnLanguageChanged -= HandleLanguageChanged;
      }
    }

    private void OnEnable() => SubscribeEvents();
    private void OnDisable() => UnsubscribeEvents();

    private void Start()
    {
      ScheduleChainEvaluation();
    }

    private void Update()
    {
      if (State != TutorialState.Running || _activeStep == null) return;

      float dt = Time.unscaledDeltaTime;
      _stepElapsedSec += dt;

      if (_activeStep.StepKind == TutorialStepKind.Practice && _demoPlayer != null)
      {
        if (Input.GetMouseButtonDown(0) && (_overlay == null || !_overlay.IsScreenPointOverOverlayControls(Input.mousePosition, null)))
        {
          _demoPlayer.NotifyBoardTouchDown();
        }
        else if (Input.GetMouseButtonUp(0))
        {
          _demoPlayer.NotifyBoardTouchUp();
        }
      }

      _demoPlayer?.Tick(dt);

      if (_activeStep.StepKind == TutorialStepKind.Practice || _activeStep.StepKind == TutorialStepKind.Play)
      {
        float hint20 = _activeStep.hint_after_seconds > 0f ? _activeStep.hint_after_seconds : 20f;
        if (!_hint20Triggered && _stepElapsedSec >= hint20)
        {
          _hint20Triggered = true;
          _overlay?.SetGentlePulse(true);
          _demoPlayer?.ReplayNow();
          _analytics.RecordHintReplay20s(_activeChain.id, _activeStep.id, CurrentLevelId(), _stepElapsedSec);
        }

        if (_activeStep.StepKind == TutorialStepKind.Practice && !_hint40Triggered && _stepElapsedSec >= SecondHintUnlockSec)
        {
          _hint40Triggered = true;
          _inputGate.UnlockHintBulbForCurrentStep();
          _hudAdapter?.SetHintButtonHighlight(true);
          _analytics.RecordHintBulb40s(_activeChain.id, _activeStep.id, CurrentLevelId(), _stepElapsedSec);
        }
      }
    }

    private void HandleLevelLoaded()
    {
      RecordMidStepExitIfActive("level_changed");
      DeactivateTutorialVisuals(TutorialState.Idle);
      ScheduleChainEvaluation();
    }

    private void ScheduleChainEvaluation()
    {
      if (_startChainRoutine != null) StopCoroutine(_startChainRoutine);
      _startChainRoutine = StartCoroutine(EvaluateLevelTutorialRoutine());
    }

    private IEnumerator EvaluateLevelTutorialRoutine()
    {
      while (_boardAdapter == null || _boardAdapter.CurrentLevel == null || (_sceneNavigator != null && _sceneNavigator.IsTransitioning))
      {
        yield return null;
      }

      float delay = 0.18f;
      while (delay > 0f)
      {
        delay -= Time.unscaledDeltaTime;
        yield return null;
      }

      if ((_sceneNavigator != null && _sceneNavigator.IsTransitioning) || (_gameplayAdapter != null && _gameplayAdapter.IsRunning))
      {
        _startChainRoutine = null;
        yield break;
      }

      _progressStore.Load();
      TutorialChainDto chain = TutorialMechanicDetector.SelectActiveChain(
        _config,
        _boardAdapter.CurrentLevel,
        _progressStore,
        skipDesignScaffolds: true);

      if (chain != null)
      {
        StartOrResumeChain(chain);
      }
      else
      {
        State = TutorialState.Idle;
      }

      _startChainRoutine = null;
    }

    private void StartOrResumeChain(TutorialChainDto chain)
    {
      if (chain == null || chain.steps == null || chain.steps.Count == 0) return;

      _activeChain = chain;
      int resumeIdx = _progressStore.GetResumeStepIndex(chain.id, chain.steps.Count);
      if (resumeIdx >= chain.steps.Count)
      {
        _activeChain = null;
        State = TutorialState.Done;
        return;
      }

      _resumedColdPlay = resumeIdx > 0 && chain.steps[resumeIdx].StepKind == TutorialStepKind.Play &&
                         (_gameplayAdapter == null || _gameplayAdapter.TotalUsed == 0);
      State = TutorialState.Running;
      _analytics.RecordChainStarted(chain.id, CurrentLevelId(), resumeIdx);
      EnterStep(resumeIdx);
    }

    private void EnterStep(int stepIndex)
    {
      if (_activeChain == null || _activeChain.steps == null || stepIndex >= _activeChain.steps.Count)
      {
        FinishActiveChain();
        return;
      }

      _activeStepIndex = stepIndex;
      _activeStep = _activeChain.steps[stepIndex];
      _stepElapsedSec = 0f;
      _hint20Triggered = false;
      _hint40Triggered = false;
      _retractedDuringStroke = false;
      _exitRecordedForCurrentStep = false;

      _progressStore.SetActiveStep(_activeChain.id, stepIndex);
      _analytics.RecordStepEnter(_activeChain.id, _activeStep.id, CurrentLevelId());

      if (_boardAdapter != null)
      {
        _boardAdapter.SetPanMode(false);
        _boardAdapter.ResetCameraToOverview(instant: false);
      }

      bool isBoardEmpty = _gameplayAdapter == null || _gameplayAdapter.TotalUsed == 0;
      _inputGate.ConfigureStep(_activeStep, _resumedColdPlay && isBoardEmpty);
      _resumedColdPlay = false;

      if (_hudAdapter != null)
      {
        bool shouldPulsePlay = _activeStep.StepKind == TutorialStepKind.Play ||
                               (_activeStep.target != null &&
                                string.Equals(_activeStep.target.kind, "play_button", System.StringComparison.OrdinalIgnoreCase) &&
                                _activeStep.target.pulse);
        _hudAdapter.SetPlayButtonPulse(shouldPulsePlay);
        _hudAdapter.SetHintButtonHighlight(false);
      }

      _overlay?.ShowStep(_activeStep, _activeStepIndex, _activeChain.steps.Count);
      _demoPlayer?.StartDemo(_activeStep);
    }

    private void CompleteCurrentStep()
    {
      if (State != TutorialState.Running || _activeStep == null) return;

      _analytics.RecordStepComplete(_activeChain.id, _activeStep.id, CurrentLevelId(), _stepElapsedSec);
      _audio?.PlayDock();
      HapticFeedback.LightTap();

      int nextIdx = _activeStepIndex + 1;
      if (nextIdx < _activeChain.steps.Count)
      {
        EnterStep(nextIdx);
      }
      else
      {
        FinishActiveChain();
      }
    }

    private void FinishActiveChain()
    {
      if (_activeChain != null)
      {
        _progressStore.MarkChainCompleted(_activeChain.id);
        _analytics.RecordChainCompleted(_activeChain.id, CurrentLevelId());
      }
      DeactivateTutorialVisuals(TutorialState.Done);
    }

    private void DeactivateTutorialVisuals(TutorialState nextState)
    {
      State = nextState;
      _activeChain = null;
      _activeStep = null;
      _activeStepIndex = 0;
      _stepElapsedSec = 0f;
      _hint20Triggered = false;
      _hint40Triggered = false;
      _retractedDuringStroke = false;
      _inputGate?.Clear();
      _demoPlayer?.Stop();
      _overlay?.HideImmediate();
      if (_hudAdapter != null)
      {
        _hudAdapter.SetPlayButtonPulse(false);
        _hudAdapter.SetHintButtonHighlight(false);
      }
    }

    private void HandleNextClicked()
    {
      if (State != TutorialState.Running || _activeStep == null) return;
      if (!_inputGate.CanPerform(TutorialAction.Next)) return;

      _audio?.PlayButtonClick();
      _analytics.RecordNextPressed(_activeChain.id, _activeStep.id, CurrentLevelId(), _stepElapsedSec);
      CompleteCurrentStep();
    }

    private void HandleSkipConfirmed()
    {
      if (State != TutorialState.Running || _activeChain == null || _activeStep == null) return;

      _audio?.PlayButtonClick();
      HapticFeedback.LightTap();
      _progressStore.MarkChainSkipped(_activeChain.id);
      _analytics.RecordSkip(_activeChain.id, _activeStep.id, CurrentLevelId(), _stepElapsedSec);
      _exitRecordedForCurrentStep = true;
      DeactivateTutorialVisuals(TutorialState.Done);
    }

    private void HandleDemoFirstLoopCompleted()
    {
      if (State == TutorialState.Running)
      {
        _overlay?.MarkDemoFirstLoopDone();
      }
    }

    private void HandleLockedTap(string targetName)
    {
      if (State != TutorialState.Running || _activeStep == null) return;
      HapticFeedback.LightTap();
      _overlay?.TriggerLockedShake();
      _analytics.RecordLockedTap(_activeChain.id, _activeStep.id, CurrentLevelId(), targetName);
    }

    private void HandleBoardEdited(PathEditDiff diff)
    {
      if (State != TutorialState.Running || _activeStep == null || diff == null) return;

      if (_gameplayAdapter != null)
      {
        _inputGate.RefreshPlayRecoveryState(_gameplayAdapter);
        if (!_gameplayAdapter.LastEditWasClearAll &&
            !_gameplayAdapter.LastEditWasUndoRedo &&
            diff.RemovedPieces != null &&
            diff.RemovedPieces.Count > 0)
        {
          _retractedDuringStroke = true;
        }
      }
    }

    private void HandleStrokeEnded()
    {
      if (State != TutorialState.Running || _activeStep == null || _boardAdapter == null || _gameplayAdapter == null)
      {
        _retractedDuringStroke = false;
        return;
      }

      _inputGate.RefreshPlayRecoveryState(_gameplayAdapter);

      var ctx = new StepEvalContext(
        StepEvalTrigger.StrokeEnded,
        _boardAdapter.CurrentLevel,
        _gameplayAdapter,
        _retractedDuringStroke,
        _gameplayAdapter.CurrentMode);
      bool completed = _evaluator.Evaluate(_activeStep, in ctx);
      _retractedDuringStroke = false;

      if (completed)
      {
        CompleteCurrentStep();
      }
    }

    private void HandleModeChanged(EditToolMode mode)
    {
      if (State != TutorialState.Running || _activeStep == null || _boardAdapter == null || _gameplayAdapter == null) return;

      var ctx = new StepEvalContext(
        StepEvalTrigger.ModeChanged,
        _boardAdapter.CurrentLevel,
        _gameplayAdapter,
        false,
        mode);
      if (_evaluator.Evaluate(_activeStep, in ctx))
      {
        CompleteCurrentStep();
      }
    }

    private void HandleRunStateChanged(bool isRunning)
    {
      if (!isRunning || State != TutorialState.Running || _activeStep == null || _boardAdapter == null || _gameplayAdapter == null)
        return;

      var ctx = new StepEvalContext(
        StepEvalTrigger.PlayPressed,
        _boardAdapter.CurrentLevel,
        _gameplayAdapter,
        false,
        _gameplayAdapter.CurrentMode);
      if (_evaluator.Evaluate(_activeStep, in ctx))
      {
        CompleteCurrentStep();
      }
    }

    private void HandleHintBulbUsed()
    {
      if (State != TutorialState.Running || _activeStep == null) return;
      _analytics.RecordHintBulbUsed(_activeChain.id, _activeStep.id, CurrentLevelId());
    }

    private void HandleLanguageChanged()
    {
      _overlay?.RefreshLocalizedCopy();
    }

    private void RecordMidStepExitIfActive(string reason)
    {
      if (!_exitRecordedForCurrentStep && State == TutorialState.Running && _activeChain != null && _activeStep != null)
      {
        _exitRecordedForCurrentStep = true;
        _analytics?.RecordAppExitMidStep(_activeChain.id, _activeStep.id, CurrentLevelId(), _stepElapsedSec, reason);
      }
    }

    private string CurrentLevelId()
    {
      return _boardAdapter != null && _boardAdapter.CurrentLevel != null ? _boardAdapter.CurrentLevel.Id : string.Empty;
    }

    private void ResolveMissingReferences()
    {
      if (_referencesResolved) return;
      _referencesResolved = true;

      if (hudCanvas == null)
      {
        hudCanvas = GetComponent<Canvas>();
        if (hudCanvas == null) GameLog.Warn("[TutorialManager] Missing hudCanvas reference.");
      }
    }
  }
}
