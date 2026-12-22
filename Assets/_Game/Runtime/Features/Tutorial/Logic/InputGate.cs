using System;
using System.Collections.Generic;
using GheGame.Contracts.Tutorial;
using GheGame.Core;
using UnityEngine;

namespace GheGame.Game.Tutorial
{
  public enum TutorialAction
  {
    BoardDraw = 0,
    UndoReset = 1,
    Play = 2,
    Hint = 3,
    SystemNav = 4,
    Next = 5,
    Skip = 6
  }

  /// <summary>
  /// Centralized B5 interaction lock filter for gameplay, HUD, camera, and keyboard shortcuts.
  /// Any blocked interaction leaves board/UI untouched and invokes OnLockedTap (0.3s highlight shake + telemetry).
  /// </summary>
  public sealed class InputGate : IInputLockService
  {
    public static InputGate Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      Current = null;
    }

    public static bool IsActive => Current != null && Current._active;
    public static bool BlocksCameraInput => IsActive;

    bool IInputLockService.IsActive => _active;
    bool IInputLockService.BlocksBoardInput => _active && !CanPerform(TutorialAction.BoardDraw);
    bool IInputLockService.BlocksCameraInput => _active;

    public bool IsActionNameLocked(string actionName)
    {
      if (!_active || string.IsNullOrEmpty(actionName)) return false;
      return Enum.TryParse(actionName, true, out TutorialAction parsed) && !CanPerform(parsed);
    }

    public bool BlocksKeyName(string keyName)
    {
      if (!_active || string.IsNullOrEmpty(keyName)) return false;
      return Enum.TryParse(keyName, true, out KeyCode key) && BlocksShortcut(key);
    }

    void IInputLockService.NotifyLockedTap(string targetKey) => RaiseLockedTap(targetKey);

    public event Action OnLockStateChanged;

    public static bool IsActionLocked(TutorialAction action)
    {
      return IsActive && !Current.CanPerform(action);
    }

    public static void NotifyLockedTap(string targetName)
    {
      Current?.RaiseLockedTap(targetName);
    }

    public event Action<string> OnLockedTap;
    public event Action OnStateChanged;

    private readonly List<string> _allowed = new List<string>(8);
    private bool _active;
    private TutorialStepKind _stepKind;
    private bool _hasNextButton;
    private bool _hintUnlockedForStep;
    private bool _allowDrawRecoveryOnPlay;

    public bool HintBulbUnlockedForStep => _hintUnlockedForStep;
    public bool Active => _active;
    public TutorialStepKind StepKind => _stepKind;
    public IReadOnlyList<string> AllowedTokens => _allowed;

    public bool IsUiTargetAllowed(string uiId)
    {
      if (!_active || string.IsNullOrWhiteSpace(uiId)) return true;

      string clean = uiId.Trim();
      if (string.Equals(clean, "btn_play", StringComparison.OrdinalIgnoreCase) ||
          string.Equals(clean, "play_button", StringComparison.OrdinalIgnoreCase))
      {
        return CanPerform(TutorialAction.Play);
      }

      if (string.Equals(clean, "btn_hint", StringComparison.OrdinalIgnoreCase))
      {
        return CanPerform(TutorialAction.Hint);
      }

      if (string.Equals(clean, "btn_undo", StringComparison.OrdinalIgnoreCase) ||
          string.Equals(clean, "btn_redo", StringComparison.OrdinalIgnoreCase) ||
          string.Equals(clean, "btn_reset", StringComparison.OrdinalIgnoreCase))
      {
        return CanPerform(TutorialAction.UndoReset);
      }

      return _stepKind == TutorialStepKind.Practice && HasAllowedToken(clean);
    }

    public void AttachAsCurrent()
    {
      Current = this;
    }

    public void DetachIfCurrent()
    {
      if (ReferenceEquals(Current, this))
      {
        Current = null;
      }
    }

    public void ConfigureStep(TutorialStepDto step, bool resumedPlayOnEmptyBoard)
    {
      _allowed.Clear();
      _hintUnlockedForStep = false;

      if (step == null)
      {
        _active = false;
        _allowDrawRecoveryOnPlay = false;
        OnStateChanged?.Invoke();
        return;
      }

      _active = true;
      _stepKind = step.StepKind;
      _hasNextButton = _stepKind == TutorialStepKind.Info && step.next_button;
      _allowDrawRecoveryOnPlay = _stepKind == TutorialStepKind.Play && resumedPlayOnEmptyBoard;

      if (step.allowed != null)
      {
        for (int i = 0; i < step.allowed.Count; i++)
        {
          string tok = step.allowed[i];
          if (!string.IsNullOrWhiteSpace(tok))
          {
            _allowed.Add(tok.Trim());
          }
        }
      }

      OnStateChanged?.Invoke();
      OnLockStateChanged?.Invoke();
    }

    public void RefreshPlayRecoveryState(ITutorialGameplayAdapter pathDrawer)
    {
      if (!_active || _stepKind != TutorialStepKind.Play)
      {
        _allowDrawRecoveryOnPlay = false;
        return;
      }
      if (pathDrawer != null && pathDrawer.TotalUsed > 0)
      {
        _allowDrawRecoveryOnPlay = false;
      }
    }

    public void UnlockHintBulbForCurrentStep()
    {
      if (!_active || _stepKind != TutorialStepKind.Practice || _hintUnlockedForStep) return;
      _hintUnlockedForStep = true;
      OnStateChanged?.Invoke();
      OnLockStateChanged?.Invoke();
    }

    public void Clear()
    {
      if (!_active && _allowed.Count == 0) return;
      _active = false;
      _allowed.Clear();
      _hasNextButton = false;
      _hintUnlockedForStep = false;
      _allowDrawRecoveryOnPlay = false;
      OnStateChanged?.Invoke();
      OnLockStateChanged?.Invoke();
    }

    public bool CanPerform(TutorialAction action)
    {
      if (!_active) return true;

      switch (action)
      {
        case TutorialAction.Skip:
          return true;

        case TutorialAction.Next:
          return _stepKind == TutorialStepKind.Info && _hasNextButton;

        case TutorialAction.BoardDraw:
          return _stepKind == TutorialStepKind.Practice
              || (_stepKind == TutorialStepKind.Play && _allowDrawRecoveryOnPlay);

        case TutorialAction.UndoReset:
          return _stepKind == TutorialStepKind.Practice;

        case TutorialAction.Play:
          return _stepKind == TutorialStepKind.Play;

        case TutorialAction.Hint:
          return _stepKind == TutorialStepKind.Practice && _hintUnlockedForStep;

        case TutorialAction.SystemNav:
        default:
          return false;
      }
    }

    public bool BlocksShortcut(KeyCode key)
    {
      if (!_active) return false;

      if (key == KeyCode.Space)
      {
        if (CanPerform(TutorialAction.Play)) return false;
        RaiseLockedTap("shortcut_play");
        return true;
      }

      if (key == KeyCode.Z || key == KeyCode.Y || key == KeyCode.R)
      {
        if (CanPerform(TutorialAction.UndoReset)) return false;
        RaiseLockedTap("shortcut_undo_reset");
        return true;
      }

      return true;
    }

    public bool IsBoardCellStartAllowed(Cell cell, Level level, ITutorialGameplayAdapter pathDrawer)
    {
      if (!_active) return true;
      if (level == null || !level.InBounds(cell)) return false;

      if (_stepKind == TutorialStepKind.Play)
      {
        RefreshPlayRecoveryState(pathDrawer);
        return _allowDrawRecoveryOnPlay;
      }

      if (_stepKind != TutorialStepKind.Practice) return false;
      if (_allowed.Count == 0) return false;

      if (HasAllowedToken("any_board"))
      {
        TileKind k = level.Grid[cell.X, cell.Y].Kind;
        return k != TileKind.Bank && k != TileKind.Mother;
      }

      // Anchor drop step: permit straight cells eligible for anchor, or any boat on empty cold resume
      if (HasAllowedToken("anchor_cell") && pathDrawer != null)
      {
        if (pathDrawer.CanPlaceAnchorAt(cell)) return true;
        if (pathDrawer.TotalUsed == 0 && level.Boats != null)
        {
          for (int i = 0; i < level.Boats.Count; i++)
          {
            if (IsCellOwnedByBoatStartOrNeighbor(cell, level, level.Boats[i].N)) return true;
          }
        }
      }

      // Retract step: allow touching any placed waterway tile, or Boat 1 start if resumed empty
      if (HasAllowedToken("last_segment"))
      {
        if (pathDrawer != null)
        {
          if (pathDrawer.TryGetPlacedPiece(cell, out _)) return true;
          if (pathDrawer.HasLastDrawnPiece && cell == pathDrawer.LastDrawnPieceCell) return true;
          if (pathDrawer.TotalUsed == 0 && IsCellOwnedByBoatStartOrNeighbor(cell, level, 1)) return true;
        }
      }

      // Specific boats (boat_1, boat_2, boat_3)
      for (int i = 0; i < _allowed.Count; i++)
      {
        if (TutorialConfigLoader.TryParseBoatIndex(_allowed[i], out int boatN))
        {
          if (IsCellAllowedForBoat(cell, level, pathDrawer, boatN))
          {
            return true;
          }
        }
      }

      // Goal target allows starting on or extending from placed tips near the dock
      if (HasAllowedToken("goal"))
      {
        if (pathDrawer != null && pathDrawer.TryGetPlacedPiece(cell, out _)) return true;
        if (IsNearDockSlot(cell, level)) return true;
      }

      return false;
    }

    public void RaiseLockedTap(string targetName)
    {
      if (!_active) return;
      OnLockedTap?.Invoke(string.IsNullOrEmpty(targetName) ? "locked_area" : targetName);
    }

    private bool HasAllowedToken(string token)
    {
      for (int i = 0; i < _allowed.Count; i++)
      {
        if (string.Equals(_allowed[i], token, StringComparison.OrdinalIgnoreCase))
          return true;
      }
      return false;
    }

    private static bool IsCellAllowedForBoat(Cell cell, Level level, ITutorialGameplayAdapter pathDrawer, int boatN)
    {
      if (IsCellOwnedByBoatStartOrNeighbor(cell, level, boatN)) return true;
      if (pathDrawer != null && pathDrawer.IsCellInBoatComponent(cell, boatN)) return true;
      return false;
    }

    private static bool IsCellOwnedByBoatStartOrNeighbor(Cell cell, Level level, int boatN)
    {
      if (level.Boats == null) return false;
      for (int i = 0; i < level.Boats.Count; i++)
      {
        BoatDef b = level.Boats[i];
        if (b.N != boatN) continue;
        if (cell == b.Start) return true;

        int dist = Math.Abs(cell.X - b.Start.X) + Math.Abs(cell.Y - b.Start.Y);
        if (dist == 1)
        {
          TileKind k = level.Grid[cell.X, cell.Y].Kind;
          return k != TileKind.Bank && k != TileKind.Mother;
        }
        return false;
      }
      return false;
    }

    private static bool IsNearDockSlot(Cell cell, Level level)
    {
      if (level.Slots == null) return false;
      for (int i = 0; i < level.Slots.Count; i++)
      {
        Cell s = level.Slots[i].Pos;
        int dist = Math.Abs(cell.X - s.X) + Math.Abs(cell.Y - s.Y);
        if (dist <= 2)
        {
          TileKind k = level.Grid[cell.X, cell.Y].Kind;
          if (k != TileKind.Bank && k != TileKind.Mother) return true;
        }
      }
      return false;
    }
  }
}
